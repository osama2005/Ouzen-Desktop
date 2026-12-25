using System.Text.Json;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Ouzen.Files;

internal static partial class LocalFileManager
{
    internal const int DuplicateFileLimit=256;
    internal const long DuplicateByteLimit=256L*1024*1024;
    internal sealed record DuplicateMember(Entry Entry,FileStamp Stamp);
    internal sealed record DuplicateGroup(long Bytes,DuplicateMember[] Members);
    internal sealed record DuplicateReview(DuplicateGroup[] Groups,int Considered,int Skipped,bool Limited);
    // A matching named primary stream is not proof of duplicate content if
    // NTFS alternate streams differ. Fail closed when stream enumeration fails.
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct DuplicateStreamInfo
    {
        public long Length;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=296)] public string Name;
    }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern nint FindFirstStreamW(string path,int level,out DuplicateStreamInfo info,uint reserved);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    [return:MarshalAs(UnmanagedType.Bool)]
    static extern bool FindNextStreamW(nint handle,out DuplicateStreamInfo info);
    [DllImport("kernel32.dll",SetLastError=true)]
    [return:MarshalAs(UnmanagedType.Bool)]
    static extern bool FindClose(nint handle);
    internal static bool DuplicateStreamsSafe(string path)
    {
        if(!OperatingSystem.IsWindows())return true;
        nint handle=FindFirstStreamW(path,0,out var info,0);
        if(handle==new nint(-1))return false;
        try{
            if(!string.Equals(info.Name,"::$DATA",StringComparison.OrdinalIgnoreCase))return false;
            if(FindNextStreamW(handle,out _))return false;
            return Marshal.GetLastWin32Error()==38; // ERROR_HANDLE_EOF
        }finally{FindClose(handle);}
    }
    internal static Task<DuplicateReview> FindDuplicatesAsync(string directory,IReadOnlyList<Entry> visible,CancellationToken ct)
    {
        var selections=visible.ToArray();
        return Task.Run(async ()=>{
            directory=RequirePath(directory,true);
            var candidates=selections.Where(e=>!e.Directory&&!e.Link&&e.Bytes is >=0 and <=UndoHashLimit &&
                SamePath(System.IO.Path.GetDirectoryName(e.Path)!,directory))
                .GroupBy(e=>e.Bytes!.Value).Where(g=>g.Count()>1)
                .SelectMany(g=>g).OrderBy(e=>e.Name,StringComparer.OrdinalIgnoreCase).ToArray();
            int examined=0,skipped=0;long bytes=0;bool limited=false;
            var members=new List<DuplicateMember>();
            foreach(var e in candidates){
                ct.ThrowIfCancellationRequested();
                if(examined>=DuplicateFileLimit||bytes+e.Bytes!.Value>DuplicateByteLimit){limited=true;break;}
                examined++;bytes+=e.Bytes!.Value;
                try{
                    var path=RequireSelection(e);
                    if(!DuplicateStreamsSafe(path)){skipped++;continue;}
                    var stamp=await StampForUndo(path,ct).ConfigureAwait(false);
                    // Check metadata again after reading. Never offer a stale row.
                    RequireSelection(e);
                    if(!DuplicateStreamsSafe(path)){skipped++;continue;}
                    if(stamp is null||stamp.Bytes!=e.Bytes||stamp.WriteTicks!=e.LastWriteUtc.Ticks){skipped++;continue;}
                    members.Add(new(e,stamp));
                }catch(IOException){skipped++;}catch(UnauthorizedAccessException){skipped++;}
            }
            var groups=members.GroupBy(m=>(m.Stamp.Bytes,m.Stamp.Hash))
                .Select(g=>new DuplicateGroup(g.Key.Bytes,g.GroupBy(m=>string.IsNullOrEmpty(m.Stamp.Identity)?m.Entry.Path:m.Stamp.Identity,
                    StringComparer.OrdinalIgnoreCase).Select(x=>x.First()).ToArray()))
                .Where(g=>g.Members.Length>1).OrderByDescending(g=>g.Bytes).ToArray();
            return new DuplicateReview(groups,examined,skipped,limited);
        },ct);
    }
    internal static Task<string> VerifyDuplicateRecycleAsync(DuplicateMember keep,DuplicateMember remove,CancellationToken ct)=>Task.Run(async ()=>{
        if(SamePath(keep.Entry.Path,remove.Entry.Path)||keep.Stamp.Hash!=remove.Stamp.Hash||keep.Stamp.Bytes!=remove.Stamp.Bytes||
            (!string.IsNullOrEmpty(keep.Stamp.Identity)&&keep.Stamp.Identity==remove.Stamp.Identity))
            throw new IOException("Choose a separate verified copy to keep.");
        string a=RequireSelection(keep.Entry),b=RequireSelection(remove.Entry);
        if(!DuplicateStreamsSafe(a)||!DuplicateStreamsSafe(b))throw new IOException("Alternate or unavailable streams require manual review.");
        if(await StampForUndo(a,ct).ConfigureAwait(false)!=keep.Stamp||await StampForUndo(b,ct).ConfigureAwait(false)!=remove.Stamp)
            throw new IOException("A reviewed file changed. Nothing was recycled; review again.");
        ct.ThrowIfCancellationRequested();
        if(!DuplicateStreamsSafe(a)||!DuplicateStreamsSafe(b))throw new IOException("Alternate streams changed; review again.");
        RequireSelection(keep.Entry);return RequireSelection(remove.Entry);
    },ct);

    internal sealed record SavedTab(string Path,string Query,int Sort,bool Descending);
    internal sealed record SavedPane(SavedTab[] Tabs,int Index);
    internal sealed record FileSession(int Version,bool Dual,int Active,SavedPane[] Panes);
    internal sealed record FileLabel(string Path,string Color,bool Directory,long? Bytes,long WriteTicks);
    internal static readonly string[] LabelColors=["red","orange","yellow","green","blue","purple"];
    static T? ReadLocalJson<T>(string path,int limit)
    {
        try{
            if(!File.Exists(path)||new FileInfo(path).Length>limit)return default;
            using var fs=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
            if(fs.Length>limit)return default;
            return JsonSerializer.Deserialize<T>(fs);
        }catch(IOException){return default;}catch(UnauthorizedAccessException){return default;}catch(JsonException){return default;}
    }
    static void SaveLocalJson<T>(string path,T value)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var fs=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            { JsonSerializer.Serialize(fs,value);fs.Flush(true); }
            File.Move(temp,path,true);
        }finally{try{if(File.Exists(temp))File.Delete(temp);}catch(IOException){}}
    }
    internal static FileSession? LoadSession(string path)
    {
        var s=ReadLocalJson<FileSession>(path,128*1024);
        if(s is null||s.Version!=1||s.Panes is null||s.Panes.Length!=2||s.Active is <0 or >1)return null;
        var panes=new List<SavedPane>();
        foreach(var pane in s.Panes){
            if(pane is null||pane.Tabs is null||pane.Tabs.Length is <1 or >8||pane.Index<0||pane.Index>=pane.Tabs.Length)return null;
            var tabs=new List<SavedTab>();
            foreach(var t in pane.Tabs){
                if(t is null||t.Path is null||t.Query is null||t.Path.Length>1024||t.Query.Length>256||t.Sort is <0 or >2)return null;
                try{tabs.Add(t with{Path=Canonical(t.Path)});}
                catch(IOException){return null;}catch(ArgumentException){return null;}
            }
            panes.Add(new(tabs.ToArray(),pane.Index));
        }
        return s with{Active=s.Dual?s.Active:0,Panes=panes.ToArray()};
    }
    internal static void SaveSession(string path,FileSession session)=>SaveLocalJson(path,session);
    internal static FileLabel[] LoadLabels(string path)
    {
        var values=ReadLocalJson<FileLabel[]>(path,512*1024)??[];
        var output=new List<FileLabel>();
        foreach(var v in values.Take(512)){
            if(v is null||string.IsNullOrWhiteSpace(v.Path)||v.Path.Length>1024||!LabelColors.Contains(v.Color)||v.WriteTicks<0)continue;
            try{output.Add(v with{Path=Canonical(v.Path)});}catch(IOException){}catch(ArgumentException){}
        }
        return output.GroupBy(x=>x.Path,StringComparer.OrdinalIgnoreCase).Select(g=>g.First()).ToArray();
    }
    internal static FileLabel[] ChangeLabel(FileLabel[] previous,Entry selected,string? color)
    {
        string path=RequireSelection(selected);
        if(color!=null&&!LabelColors.Contains(color))throw new IOException("Invalid local color label.");
        var values=previous.Where(x=>!SamePath(x.Path,path)).ToList();
        if(color!=null){
            if(values.Count>=512)throw new IOException("Up to 512 local file labels.");
            values.Insert(0,new(path,color,selected.Directory,selected.Bytes,selected.LastWriteUtc.Ticks));
        }
        return values.ToArray();
    }
    static bool MatchesLabel(FileLabel label,Entry entry)=>label.Directory==entry.Directory&&label.Bytes==entry.Bytes&&label.WriteTicks==entry.LastWriteUtc.Ticks;
    internal static string? LabelFor(IEnumerable<FileLabel> labels,Entry entry)
    {
        return !entry.Link?labels.FirstOrDefault(x=>string.Equals(x.Path,entry.Path,PathComparison)&&MatchesLabel(x,entry))?.Color:null;
    }
    // Match the prior sequence semantics, including the first exact metadata
    // match in a duplicate path. Avoid repeatedly walking all labels per row.
    internal static IReadOnlyDictionary<string,FileLabel[]> IndexLabels(IEnumerable<FileLabel> labels)=>
        labels.GroupBy(x=>x.Path,OperatingSystem.IsWindows()?StringComparer.OrdinalIgnoreCase:StringComparer.Ordinal)
            .ToDictionary(g=>g.Key,g=>g.ToArray(),OperatingSystem.IsWindows()?StringComparer.OrdinalIgnoreCase:StringComparer.Ordinal);
    internal static string? LabelFor(IReadOnlyDictionary<string,FileLabel[]> labels,Entry entry)=>
        !entry.Link&&labels.TryGetValue(entry.Path,out var candidates)?candidates.FirstOrDefault(x=>MatchesLabel(x,entry))?.Color:null;
    internal static void SaveLabels(string path,FileLabel[] labels)=>SaveLocalJson(path,labels.Take(512).ToArray());
    internal static bool VideoPreviewSupported(string path)=>new[]{".mp4",".m4v",".mov",".wmv",".avi",".mkv",".webm"}.Contains(System.IO.Path.GetExtension(path),StringComparer.OrdinalIgnoreCase);
    internal sealed record PreviewCacheKey(string Path,string Hash,long Bytes,long WriteTicks,string Identity);
    internal static Task<PreviewCacheKey> PreviewKeyAsync(Entry selected,CancellationToken ct)=>Task.Run(async ()=>{
        string path=RequireSelection(selected);
        var s=await StampForUndo(path,ct).ConfigureAwait(false)??throw new IOException("Preview file cannot be safely identified.");
        RequireSelection(selected);
        return new PreviewCacheKey(path,s.Hash,s.Bytes,s.WriteTicks,s.Identity);
    },ct);
}
