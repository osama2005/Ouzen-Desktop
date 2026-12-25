using System.ComponentModel;
using FileAttributes = System.IO.FileAttributes;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Ouzen.Files;

/// <summary>Only local paths. No automatic indexing, network shares, external services or shell takeover.</summary>
internal static partial class LocalFileManager
{
    internal const int ScanLimit = 30_000, ResultLimit = 4_000, CopyTreeLimit = 30_000;
    internal const long TextPreviewLimit = 256 * 1024, ImagePreviewLimit = 16 * 1024 * 1024;
    static readonly SemaphoreSlim ScanSlots = new(2, 2);
    static readonly StringComparison PathComparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
    internal sealed record Entry(string Path, string Name, bool Directory, bool Link, long? Bytes, DateTime LastWriteUtc);
    internal sealed record Listing(string Path, Entry[] Entries, bool Limited, int Scanned, int Skipped);
    internal enum ItemType { All, Files, Folders, Images, Audio, Video, Documents, Archives, Other }
    internal sealed record AdvancedFilter(ItemType Type=ItemType.All,long? MinBytes=null,long? MaxBytes=null,
        DateTime? ModifiedFromUtc=null,DateTime? ModifiedThroughUtc=null)
    {
        internal bool Active => Type!=ItemType.All||MinBytes!=null||MaxBytes!=null||ModifiedFromUtc!=null||ModifiedThroughUtc!=null;
        internal void Validate()
        {
            if(!Enum.IsDefined(Type)||MinBytes<0||MaxBytes<0||MinBytes>MaxBytes||ModifiedFromUtc>ModifiedThroughUtc)
                throw new ArgumentException("Invalid filter range.");
        }
    }
    static readonly HashSet<string> ImageTypes=new(StringComparer.OrdinalIgnoreCase){".png",".jpg",".jpeg",".bmp",".gif",".webp",".heic",".svg",".tiff",".ico"};
    static readonly HashSet<string> AudioTypes=new(StringComparer.OrdinalIgnoreCase){".mp3",".wav",".flac",".ogg",".m4a",".aac",".wma",".opus"};
    static readonly HashSet<string> VideoTypes=new(StringComparer.OrdinalIgnoreCase){".mp4",".mkv",".mov",".avi",".wmv",".webm",".m4v",".mpeg"};
    static readonly HashSet<string> DocumentTypes=new(StringComparer.OrdinalIgnoreCase){".txt",".md",".pdf",".doc",".docx",".xls",".xlsx",".csv",".ppt",".pptx",".rtf",".odt",".ods"};
    static readonly HashSet<string> ArchiveTypes=new(StringComparer.OrdinalIgnoreCase){".zip",".rar",".7z",".tar",".gz",".bz2",".xz"};
    static ItemType Classify(Entry e)
    {
        if(e.Directory)return ItemType.Folders;
        string ext=System.IO.Path.GetExtension(e.Name);
        if(ImageTypes.Contains(ext))return ItemType.Images;
        if(AudioTypes.Contains(ext))return ItemType.Audio;
        if(VideoTypes.Contains(ext))return ItemType.Video;
        if(DocumentTypes.Contains(ext))return ItemType.Documents;
        if(ArchiveTypes.Contains(ext))return ItemType.Archives;
        return ItemType.Other;
    }
    internal static bool Matches(Entry entry,AdvancedFilter f)
    {
        if(f.Type!=ItemType.All&&(f.Type==ItemType.Files?entry.Directory:Classify(entry)!=f.Type))return false;
        if(f.MinBytes!=null||f.MaxBytes!=null)
            if(entry.Bytes is not long bytes||bytes<f.MinBytes||bytes>f.MaxBytes)return false;
        if(f.ModifiedFromUtc!=null||f.ModifiedThroughUtc!=null)
            if(entry.Link||entry.LastWriteUtc==DateTime.MinValue||entry.LastWriteUtc<f.ModifiedFromUtc||entry.LastWriteUtc>f.ModifiedThroughUtc)return false;
        return true;
    }

    internal sealed record FileStamp(string Hash,long Bytes,long WriteTicks,string Identity);
    internal sealed record MoveUndo(string From, string To, FileStamp Stamp);
    internal sealed record TransferResult(string Destination, MoveUndo? Undo);
    internal sealed record TransferProgress(string Phase,string Name,long Bytes,long? CurrentTotal,int Files);

    internal static string Canonical(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Any(char.IsControl) || !System.IO.Path.IsPathFullyQualified(value))
            throw new IOException("Choose a fully qualified local path.");
        if (OperatingSystem.IsWindows() && (value.Length < 3 || !char.IsAsciiLetter(value[0]) || value[1] != ':' ||
             (value[2] != '\\' && value[2] != '/') || value.AsSpan(2).Contains(':')))
            throw new IOException("Only fully qualified local drive paths are supported.");
        // Do not identify trailing-dot/space aliases or device names as separate destinations.
        string path = System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetFullPath(value));
        var root = System.IO.Path.GetPathRoot(path) ?? throw new IOException("Invalid root.");
        if (OperatingSystem.IsWindows())
            foreach (var piece in path[root.Length..].Split(System.IO.Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
                ValidateName(piece);
        return path;
    }
    internal static void ValidateName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name is "." or ".." || name.EndsWith(' ') || name.EndsWith('.') ||
            name.IndexOfAny(['<','>',':','"','/','\\','|','?','*','\0']) >= 0 || name.Any(char.IsControl))
            throw new IOException("Invalid file or folder name.");
        string baseName=name.Split('.')[0].TrimEnd().ToUpperInvariant();
        if (baseName is "CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$" ||
            baseName.Length==4 && (baseName.StartsWith("COM")||baseName.StartsWith("LPT")) &&
                "123456789¹²³".Contains(baseName[3]))
            throw new IOException("Reserved Windows file name.");
    }
    internal static bool SamePath(string first,string second) => string.Equals(Canonical(first),Canonical(second),PathComparison);
    static bool ChildOf(string parent,string child)
    {
        string prefix=Canonical(parent);
        if(!System.IO.Path.EndsInDirectorySeparator(prefix))prefix+=System.IO.Path.DirectorySeparatorChar;
        return Canonical(child).StartsWith(prefix,PathComparison);
    }
    internal static string RequirePath(string path,bool directory)
    {
        path=Canonical(path);
        string root=System.IO.Path.GetPathRoot(path)!;
        if(OperatingSystem.IsWindows()&&new DriveInfo(root).DriveType is DriveType.Network or DriveType.Unknown or DriveType.NoRootDirectory)
            throw new IOException("Network and unavailable drives aren't supported.");
        // Validate from the drive root downward. Refuse junctions, symlinks, cloud reparse
        // points and mounted volumes rather than silently following them.
        string curr=root;
        var parts=path[root.Length..].Split(System.IO.Path.DirectorySeparatorChar,StringSplitOptions.RemoveEmptyEntries);
        for(int i=0;i<parts.Length;i++){
            curr=System.IO.Path.Combine(curr,parts[i]);
            FileAttributes attr=File.GetAttributes(curr);
            if((attr & (FileAttributes.ReparsePoint|FileAttributes.Offline))!=0)throw new IOException("Linked or cloud-placeholder paths are not supported.");
            if(i<parts.Length-1 && (attr & FileAttributes.Directory)==0)throw new IOException("Invalid directory component.");
        }
        FileAttributes target=File.GetAttributes(path);
        if(((target&FileAttributes.Directory)!=0)!=directory)throw new IOException(directory?"Expected a directory.":"Expected a file.");
        return path;
    }
    static Entry Describe(string path)
    {
        FileAttributes attr=File.GetAttributes(path);
        bool dir=(attr&FileAttributes.Directory)!=0, link=(attr&(FileAttributes.ReparsePoint|FileAttributes.Offline))!=0;
        // Reading length/time through a reparse point can hydrate a cloud file or connect
        // to another device. The list shows the entry but never reaches its target.
        long? bytes=dir||link?null:new FileInfo(path).Length;
        DateTime modified=link?DateTime.MinValue:File.GetLastWriteTimeUtc(path);
        return new(path,System.IO.Path.GetFileName(path),dir,link,bytes,modified);
    }
    // Detect ordinary stale selections before an operation. No path-based API
    // can guarantee safety against another process deliberately replacing a
    // path between validation and the operating system call.
    internal static string RequireSelection(Entry selected)
    {
        if(selected.Link)throw new IOException("Linked and cloud-placeholder items are not supported.");
        string path=RequirePath(selected.Path,selected.Directory);
        var actual=Describe(path);
        if(actual.Directory!=selected.Directory||actual.Link||
            (!actual.Directory&&(actual.Bytes!=selected.Bytes||actual.LastWriteUtc!=selected.LastWriteUtc)))
            throw new IOException("The item changed since listing. Refresh before repeating the action.");
        return path;
    }
    static readonly CompareInfo Compare = CultureInfo.InvariantCulture.CompareInfo;
    static bool Match(string name,string text) => string.IsNullOrEmpty(text) ||
        Compare.IndexOf(name,text,CompareOptions.IgnoreCase|CompareOptions.IgnoreNonSpace)>=0;
    internal static async Task<Listing> ListAsync(string path,string filter,CancellationToken ct,AdvancedFilter? advanced=null)
    {
        await ScanSlots.WaitAsync(ct).ConfigureAwait(false);
        try{return await Task.Run(()=>List(path,filter,advanced??new(),ct),ct).ConfigureAwait(false);}
        finally{ScanSlots.Release();}
    }
    // FileSystemInfo from the native enumeration already carries directory
    // metadata. Keep reparse/offline exclusions before reading size or time.
    static Entry DescribeListed(FileSystemInfo item)
    {
        FileAttributes attr=item.Attributes;
        bool dir=(attr&FileAttributes.Directory)!=0,link=(attr&(FileAttributes.ReparsePoint|FileAttributes.Offline))!=0;
        long? bytes=dir||link?null:item is FileInfo file?file.Length:new FileInfo(item.FullName).Length;
        DateTime modified=link?DateTime.MinValue:item.LastWriteTimeUtc;
        return new(item.FullName,item.Name,dir,link,bytes,modified);
    }
    // The scan already returns directories-first/name-ascending. Reuse that
    // exact bounded array instead of sorting all rows again on the UI thread.
    internal static Entry[] OrderListing(Listing listing,int sort,bool descending)
    {
        if(sort==0&&!descending)return listing.Entries;
        IOrderedEnumerable<Entry> folders=listing.Entries.OrderBy(e=>!e.Directory);
        return (sort switch{
            1=>descending?folders.ThenByDescending(e=>e.LastWriteUtc):folders.ThenBy(e=>e.LastWriteUtc),
            2=>descending?folders.ThenByDescending(e=>e.Bytes??0):folders.ThenBy(e=>e.Bytes??0),
            _=>descending?folders.ThenByDescending(e=>e.Name,StringComparer.CurrentCultureIgnoreCase):folders.ThenBy(e=>e.Name,StringComparer.CurrentCultureIgnoreCase)
        }).ToArray();
    }
    static Listing List(string path,string filter,AdvancedFilter advanced,CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        path=RequirePath(path,true);
        filter=filter.Trim();advanced.Validate();
        var entries=new List<Entry>();int scanned=0,skipped=0;bool limited=false;
        using var it=new DirectoryInfo(path).EnumerateFileSystemInfos().GetEnumerator();
        while(true){
            ct.ThrowIfCancellationRequested();
            if(!it.MoveNext())break;
            ct.ThrowIfCancellationRequested();
            if(scanned>=ScanLimit||entries.Count>=ResultLimit){limited=true;break;}
            scanned++;
            if(!Match(it.Current.Name,filter))continue;
            try{var entry=DescribeListed(it.Current);if(Matches(entry,advanced))entries.Add(entry);}
            catch(IOException){skipped++;} catch(UnauthorizedAccessException){skipped++;}
        }
        ct.ThrowIfCancellationRequested();
        return new(path,entries.OrderBy(e=>!e.Directory).ThenBy(e=>e.Name,StringComparer.CurrentCultureIgnoreCase).ToArray(),limited,scanned,skipped);
    }
    static string Target(string parent,string name)
    {
        parent=RequirePath(parent,true);
        ValidateName(name);
        string dest=Canonical(System.IO.Path.Combine(parent,name));
        if(!ChildOf(parent,dest))throw new IOException("Invalid destination.");
        if(File.Exists(dest)||System.IO.Directory.Exists(dest))throw new IOException("An item already exists at the destination. Nothing was overwritten.");
        return dest;
    }
    internal static Task<string> NewFolderAsync(string parent,string name,CancellationToken ct) => Task.Run(()=>{
        ct.ThrowIfCancellationRequested();string dest=Target(parent,name);
        if(OperatingSystem.IsWindows()){
            if(!CreateDirectoryW(dest,IntPtr.Zero))throw new Win32Exception(Marshal.GetLastWin32Error());
        }else System.IO.Directory.CreateDirectory(dest);
        return dest;
    },ct);

    // A private stage in the destination directory is renamed into place only after
    // success; the existing destination cannot be overwritten. CopyFileEx preserves
    // normal Windows file attributes/streams. On non-Windows the test implementation
    // copies the file content and timestamps through a cancelable stream.
    delegate uint CopyProgress(long total,long transferred,long streamSize,long streamTransferred,uint streamNumber,uint reason,nint source,nint destination,nint data);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool CopyFileExW(string existing,string target,CopyProgress progress,IntPtr data,IntPtr cancel,uint flags);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool CreateDirectoryW(string path,IntPtr security);
    static async Task CopyOne(string source,string dest,CancellationToken ct,Action<long,long>? progressed=null)
    {
        RequirePath(source,false);ct.ThrowIfCancellationRequested();
        if(OperatingSystem.IsWindows()){
            CopyProgress progress=(_,_,_,_,_,_,_,_,_)=>ct.IsCancellationRequested?1u:0u;
            if(!CopyFileExW(source,dest,progress,IntPtr.Zero,IntPtr.Zero,1 /* COPY_FILE_FAIL_IF_EXISTS */)){
                if(ct.IsCancellationRequested)throw new OperationCanceledException(ct);
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }
            GC.KeepAlive(progress);
        }else{
            await using var read=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read,131072,true);
            await using var write=new FileStream(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None,131072,true);
            var buffer=new byte[131072];int got;long copied=0,last=0;
            while((got=await read.ReadAsync(buffer,ct).ConfigureAwait(false))!=0){
                await write.WriteAsync(buffer.AsMemory(0,got),ct).ConfigureAwait(false);copied+=got;
                long now=Environment.TickCount64;
                if(progressed!=null&&(now-last>=100||copied==read.Length)){last=now;progressed(copied,read.Length);}
            }
            await write.FlushAsync(ct).ConfigureAwait(false);
            File.SetLastWriteTimeUtc(dest,File.GetLastWriteTimeUtc(source));
        }
        ct.ThrowIfCancellationRequested();
    }
    static void MakeStageDirectory(string path)
    {
        if(OperatingSystem.IsWindows()){
            if(!CreateDirectoryW(path,0))throw new Win32Exception(Marshal.GetLastWin32Error());
        }else{
            if(System.IO.Directory.Exists(path)||File.Exists(path))throw new IOException("Temporary stage collision.");
            System.IO.Directory.CreateDirectory(path);
        }
    }
    internal static Task<TransferResult> CopyAsync(Entry source,string parent,CancellationToken ct,IProgress<TransferProgress>? progress=null)=>Task.Run(async ()=>{
        ct.ThrowIfCancellationRequested();
        string src=RequireSelection(source);
        string dest=Target(parent,source.Name);
        if(SamePath(src,dest)||source.Directory&&ChildOf(src,dest))
            throw new IOException("Cannot copy an item into itself.");
        string stage=System.IO.Path.Combine(RequirePath(parent,true),".ouzen-copy-"+Guid.NewGuid().ToString("N"));
        var owned=new List<(string Path,bool Directory)>();
        bool committed=false;long copied=0;int finished=0;
        async Task CopyMeasured(string file,string target)
        {
            long currentTotal=new FileInfo(file).Length;
            progress?.Report(new("copy",System.IO.Path.GetFileName(file),copied,source.Directory?null:currentTotal,finished));
            await CopyOne(file,target,ct,(done,total)=>progress?.Report(new("copy",System.IO.Path.GetFileName(file),copied+done,source.Directory?null:total,finished))).ConfigureAwait(false);
            copied+=currentTotal;finished++;
            progress?.Report(new("copy",System.IO.Path.GetFileName(file),copied,source.Directory?null:currentTotal,finished));
        }
        try{
            // Exclusive stage directory means no preexisting destination file can be
            // removed on cancellation. The cleanup below never recurses blindly.
            MakeStageDirectory(stage);owned.Add((stage,true));
            string payload=System.IO.Path.Combine(stage,"payload");
            if(!source.Directory){await CopyMeasured(src,payload).ConfigureAwait(false);owned.Add((payload,false));}
            else{
                MakeStageDirectory(payload);owned.Add((payload,true));
                var queue=new Stack<(string Source,string Dest)>();queue.Push((src,payload));
                int count=0;
                while(queue.Count>0){
                    var folder=queue.Pop();
                    RequirePath(folder.Source,true);
                    foreach(string item in System.IO.Directory.EnumerateFileSystemEntries(folder.Source)){
                        ct.ThrowIfCancellationRequested();
                        if(++count>CopyTreeLimit)throw new IOException("Folder copy exceeds the safe operation limit of 30,000 entries.");
                        var entry=Describe(item);
                        if(entry.Link)throw new IOException("A linked or cloud-placeholder item was found; copy cancelled.");
                        ValidateName(entry.Name);
                        string target=System.IO.Path.Combine(folder.Dest,entry.Name);
                        if(entry.Directory){MakeStageDirectory(target);owned.Add((target,true));queue.Push((entry.Path,target));}
                        else{await CopyMeasured(entry.Path,target).ConfigureAwait(false);owned.Add((target,false));}
                    }
                }
            }
            ct.ThrowIfCancellationRequested();
            progress?.Report(new("commit",source.Name,copied,null,finished));
            RequirePath(stage,true);RequirePath(parent,true);
            if(source.Directory)System.IO.Directory.Move(payload,dest);
            else File.Move(payload,dest,false);
            committed=true;
            return new TransferResult(dest,null);
        }finally{
            // Only delete paths created in our private stage, and never recurse through
            // another item or link. An unsuccessful individual copy can leave a partial
            // stage file; don't remove an unverified path. The source remains intact.
            foreach(var item in Enumerable.Reverse(owned)){
                if(committed&&item.Path!=stage)continue;
                try{
                    if(item.Path!=stage&&!ChildOf(stage,item.Path))continue;
                    if(item.Directory){if(System.IO.Directory.Exists(item.Path)){
                        RequirePath(item.Path,true);System.IO.Directory.Delete(item.Path,false);
                    }}else if(File.Exists(item.Path)){RequirePath(item.Path,false);File.Delete(item.Path);}
                }catch(IOException){}catch(UnauthorizedAccessException){}
            }
        }
    },ct);
    const long UndoHashLimit=64L*1024*1024;
    [StructLayout(LayoutKind.Sequential)]
    struct HandleFileInfo
    {
        public uint Attributes,CreatedLow,CreatedHigh,AccessLow,AccessHigh,WriteLow,WriteHigh,
            VolumeSerial,SizeHigh,SizeLow,Links,IndexHigh,IndexLow;
    }
    [DllImport("kernel32.dll",SetLastError=true)]
    [return:MarshalAs(UnmanagedType.Bool)]
    static extern bool GetFileInformationByHandle(Microsoft.Win32.SafeHandles.SafeFileHandle file,out HandleFileInfo info);
    static async Task<FileStamp?> StampForUndo(string path,CancellationToken ct)
    {
        if(new FileInfo(path).Length>UndoHashLimit)return null;
        await using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,131072,true);
        long bytes=stream.Length;
        long write=File.GetLastWriteTimeUtc(path).Ticks;
        string identity="";
        if(OperatingSystem.IsWindows()){
            // Volume and file index distinguish the actual file from a replacement
            // at the same pathname, even if both have identical main-stream bytes.
            if(!GetFileInformationByHandle(stream.SafeFileHandle,out var info))return null;
            identity=$"{info.VolumeSerial:X8}:{info.IndexHigh:X8}{info.IndexLow:X8}";
        }
        string hash=Convert.ToHexString(await SHA256.HashDataAsync(stream,ct).ConfigureAwait(false));
        return new(hash,bytes,write,identity);
    }
    // Never copy then delete across volumes. A same-volume move does not duplicate
    // content or overwrite existing objects. Only a small verified file move/rename
    // is offered for undo, and only while its bytes still match.
    internal static Task<TransferResult> MoveAsync(Entry source,string parent,string name,CancellationToken ct,IProgress<TransferProgress>? progress=null)=>Task.Run(async ()=>{
        ct.ThrowIfCancellationRequested();
        string src=RequireSelection(source);
        string dest=Target(parent,name);
        if(SamePath(src,dest)||source.Directory&&ChildOf(src,dest))throw new IOException("Cannot move an item into itself.");
        if(!string.Equals(System.IO.Path.GetPathRoot(src),System.IO.Path.GetPathRoot(dest),PathComparison))
            throw new IOException("Use Copy for different drives; the original is preserved.");
        progress?.Report(new("verify",source.Name,0,null,0));
        FileStamp? stamp=source.Directory?null:await StampForUndo(src,ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        RequirePath(src,source.Directory);RequirePath(parent,true);
        progress?.Report(new("commit",source.Name,0,null,0));
        if(source.Directory)System.IO.Directory.Move(src,dest);
        else File.Move(src,dest,false);
        // Do not report a failed move after it has committed. If the resulting
        // file cannot be re-identified, keep the move and omit the limited undo.
        if(stamp!=null){
            try{if(await StampForUndo(dest,CancellationToken.None).ConfigureAwait(false)!=stamp)stamp=null;}
            catch(IOException){stamp=null;}catch(UnauthorizedAccessException){stamp=null;}
        }
        return new TransferResult(dest,stamp is null?null:new(src,dest,stamp));
    },ct);
    internal static Task UndoAsync(MoveUndo move,CancellationToken ct)=>Task.Run(async ()=>{
        ct.ThrowIfCancellationRequested();
        var source=RequirePath(move.To,false);
        var target=Target(System.IO.Path.GetDirectoryName(move.From)!,System.IO.Path.GetFileName(move.From));
        if(!SamePath(target,move.From)||await StampForUndo(source,ct).ConfigureAwait(false)!=move.Stamp)
            throw new IOException("This file changed after the move. Undo was cancelled.");
        ct.ThrowIfCancellationRequested();
        File.Move(source,target,false);
    },ct);

    internal static bool IsPotentialProgram(string path) => System.IO.Path.GetExtension(path).ToLowerInvariant() is
        ".exe" or ".com" or ".bat" or ".cmd" or ".ps1" or ".vbs" or ".js" or ".jse" or ".wsf" or ".wsh" or ".scr" or ".msi" or ".lnk" or ".url" or ".reg" or ".hta";

    static readonly HashSet<string> TextExtensions=new(StringComparer.OrdinalIgnoreCase){".txt",".md",".log",".json",".xml",".csv",".tsv",".ini",".yaml",".yml",".cs",".rs",".cpp",".h",".hpp",".py",".js",".ts",".css",".html",".sql"};
    internal static bool TextSupported(string path)=>TextExtensions.Contains(System.IO.Path.GetExtension(path));
    internal static bool ImageSupported(string path)=>new[]{".jpg",".jpeg",".png",".bmp",".gif",".webp"}.Contains(System.IO.Path.GetExtension(path),StringComparer.OrdinalIgnoreCase);
    internal static bool PdfSupported(string path)=>System.IO.Path.GetExtension(path).Equals(".pdf",StringComparison.OrdinalIgnoreCase);
    internal static Task<string> TextPreviewAsync(string path,CancellationToken ct)=>Task.Run(async ()=>{
        path=RequirePath(path,false);
        if(!TextSupported(path))throw new IOException("This text type is not supported.");
        await using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,65536,true);
        if(stream.Length>TextPreviewLimit)throw new IOException("Text preview is limited to 256 KiB.");
        var data=new byte[(int)stream.Length];
        await stream.ReadExactlyAsync(data,ct).ConfigureAwait(false);
        string text=new UTF8Encoding(false,true).GetString(data);
        if(text.Length>0&&text[0]=='\uFEFF')text=text[1..];
        if(text.Contains('\0'))throw new IOException("Binary content cannot be previewed as text.");
        return text;
    },ct);
    internal static Task<string> ValidatePreviewAsync(string path,long maxBytes,CancellationToken ct)=>Task.Run(()=>{
        path=RequirePath(path,false);ct.ThrowIfCancellationRequested();
        if(new FileInfo(path).Length>maxBytes)throw new IOException("The file exceeds the preview size limit.");
        return path;
    },ct);

    internal static string[] LocalDriveRoots(){
        if(!OperatingSystem.IsWindows())return [System.IO.Path.GetPathRoot(Environment.CurrentDirectory)!];
        return System.IO.Directory.GetLogicalDrives().Where(path=>{
            try{return new DriveInfo(path).DriveType is DriveType.Fixed or DriveType.Removable or DriveType.CDRom or DriveType.Ram;}
            catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
        }).Take(26).ToArray();
    }

    // Local-only pin names/path values are explicitly managed by the user.
    internal static string[] LoadPins(string path){
        try{
            if(!File.Exists(path)||new FileInfo(path).Length>64*1024)return [];
            return (JsonSerializer.Deserialize<string[]>(File.ReadAllText(path))??[])
                .Where(s=>!string.IsNullOrWhiteSpace(s)&&s.Length<1024)
                .Distinct(OperatingSystem.IsWindows()?StringComparer.OrdinalIgnoreCase:StringComparer.Ordinal).Take(32).ToArray();
        }catch(IOException){return [];}catch(UnauthorizedAccessException){return [];}catch(JsonException){return [];}
    }
    internal static void SavePins(string path,IEnumerable<string> values){
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                JsonSerializer.Serialize(stream,values.Take(32).ToArray());
            File.Move(temp,path,true);
        }finally{try{if(File.Exists(temp))File.Delete(temp);}catch(IOException){}}
    }
}
