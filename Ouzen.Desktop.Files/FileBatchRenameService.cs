using System.Globalization;

namespace Ouzen.Files;

internal static partial class LocalFileManager
{
    // One local directory, regular files only. Conservative limits guarantee that
    // every renamed file can be content-fingerprinted for guarded rollback and undo.
    internal const int BatchRenameLimit = 64;
    internal const long BatchRenameBytes = 128L * 1024 * 1024;
    internal const long BatchRenameFileBytes = UndoHashLimit;
    static readonly StringComparer BatchNameComparer = StringComparer.OrdinalIgnoreCase;

    internal sealed record BatchRule(string Find="",string Replace="",string Prefix="",string Suffix="",
        bool Number=false,int Start=1);
    internal sealed record BatchRenameItem(string From,string To,FileStamp Stamp);
    internal sealed class BatchRenamePlan
    {
        internal string Directory {get;}
        internal IReadOnlyList<BatchRenameItem> Items {get;}
        internal BatchRenamePlan(string directory,IEnumerable<BatchRenameItem> items)
        {
            Directory=directory;Items=Array.AsReadOnly(items.ToArray());
        }
    }

    // Never follow a reparse point (including a dangling symlink), nor treat a
    // permission failure as an availability check. A destination occupied by
    // any object, even another batch source, is refused instead of staged away.
    static void RequireFreeBatchPath(string path)
    {
        try{_ = File.GetAttributes(path);}
        catch(FileNotFoundException){return;}
        catch(DirectoryNotFoundException){return;}
        throw new IOException("An item already exists at: "+path+". Nothing is overwritten.");
    }

    static string BatchDestination(string directory,string name)
    {
        ValidateName(name);
        if(name.Length>255)throw new IOException("A new file name exceeds 255 characters.");
        var path=Canonical(System.IO.Path.Combine(directory,name));
        if(!SamePath(System.IO.Path.GetDirectoryName(path)!,directory))
            throw new IOException("A batch destination is outside the selected folder.");
        return path;
    }

    static async Task<FileStamp> RequireBatchStamp(string path,CancellationToken ct)
    {
        RequirePath(path,false);
        return await StampForUndo(path,ct).ConfigureAwait(false) ??
            throw new IOException("The file cannot be safely fingerprinted (64 MiB maximum per file): "+path);
    }

    internal static Task<BatchRenamePlan> PreviewBatchRenameAsync(string directory,
        IReadOnlyList<Entry> selection,BatchRule rule,CancellationToken ct)
    {
        // Snapshot the request before dispatch, so UI edits can never mutate
        // a plan that was already previewed.
        var entries=selection.ToArray();
        return Task.Run(async ()=>{
            ct.ThrowIfCancellationRequested();
            directory=RequirePath(directory,true);
            if(entries.Length is <1 or >BatchRenameLimit)
                throw new IOException("Select 1–64 files.");
            if(new[]{rule.Find,rule.Replace,rule.Prefix,rule.Suffix}.Any(s=>s.Length>255)||
                rule.Number&&(rule.Start<1||rule.Start>999999))
                throw new IOException("Invalid rename rule.");
            if(rule.Find.Length==0&&rule.Replace.Length>0)
                throw new IOException("Enter the text to find before replacing.");
            var sources=new HashSet<string>(BatchNameComparer);
            var destinations=new HashSet<string>(BatchNameComparer);
            var proposed=new List<(string From,string To,Entry Entry)>();
            long bytes=0;
            // Deterministic input order (ordinal, with case insensitive primary sort).
            foreach(var entry in entries.OrderBy(e=>e.Name,BatchNameComparer).ThenBy(e=>e.Name,StringComparer.Ordinal))
            {
                ct.ThrowIfCancellationRequested();
                if(entry.Directory||entry.Link||entry.Bytes is not long size||size<0||size>BatchRenameFileBytes||
                    !SamePath(System.IO.Path.GetDirectoryName(entry.Path)!,directory))
                    throw new IOException("Batch rename supports only regular files in this folder, up to 64 MiB each.");
                if(!sources.Add(RequireSelection(entry)))throw new IOException("Duplicate selection.");
                bytes=checked(bytes+size);
                if(bytes>BatchRenameBytes)throw new IOException("Total selected size exceeds 128 MiB.");
                // Rules change stems only; an existing extension (including a
                // leading-dot name with no stem) is preserved literally.
                var name=System.IO.Path.GetFileName(entry.Path);
                string ext=System.IO.Path.GetExtension(name),stem=name[..(name.Length-ext.Length)];
                if(rule.Find.Length>0)stem=stem.Replace(rule.Find,rule.Replace,StringComparison.Ordinal);
                string suffix=rule.Number?"-"+(rule.Start+proposed.Count).ToString("D3",CultureInfo.InvariantCulture):"";
                string newStem=rule.Prefix+stem+rule.Suffix+suffix;
                if(newStem.Length==0)throw new IOException("The new base name is empty.");
                string dest=BatchDestination(directory,newStem+ext);
                if(string.Equals(entry.Path,dest,StringComparison.Ordinal))continue;
                // Case-only renames are rejected even on a case-sensitive
                // filesystem to make preview safe for Windows directories.
                if(BatchNameComparer.Equals(entry.Path,dest))throw new IOException("Case-only renames are not supported in batch mode.");
                if(!destinations.Add(dest))throw new IOException("Two files would receive the same name: "+newStem+ext);
                RequireFreeBatchPath(dest);
                proposed.Add((entry.Path,dest,entry));
            }
            if(proposed.Count==0)throw new IOException("The rule does not change any selected names.");
            var items=new List<BatchRenameItem>();
            foreach(var pair in proposed){
                var source=RequireSelection(pair.Entry);
                var stamp=await RequireBatchStamp(source,ct).ConfigureAwait(false);
                if(stamp.Bytes!=pair.Entry.Bytes||stamp.WriteTicks!=pair.Entry.LastWriteUtc.Ticks)
                    throw new IOException("A file changed during preview. Refresh the folder.");
                items.Add(new(source,pair.To,stamp));
            }
            return new BatchRenamePlan(directory,items);
        },ct);
    }

    internal static Task ApplyBatchRenameAsync(BatchRenamePlan plan,CancellationToken ct)=>
        Task.Run(()=>ExecuteBatchRenameAsync(plan,ct),ct);

    internal static Task UndoBatchRenameAsync(BatchRenamePlan plan,CancellationToken ct)=>
        Task.Run(()=>ExecuteBatchRenameAsync(new BatchRenamePlan(plan.Directory,
            plan.Items.Reverse().Select(i=>new BatchRenameItem(i.To,i.From,i.Stamp))),ct),ct);

    static async Task ExecuteBatchRenameAsync(BatchRenamePlan plan,CancellationToken ct)
    {
        string directory=RequirePath(plan.Directory,true);
        if(plan.Items.Count is <1 or >BatchRenameLimit)throw new IOException("Invalid batch rename plan.");
        var from=new HashSet<string>(BatchNameComparer);
        var to=new HashSet<string>(BatchNameComparer);
        long bytes=0;
        foreach(var item in plan.Items){
            ct.ThrowIfCancellationRequested();
            if(!from.Add(item.From)||!to.Add(item.To)||BatchNameComparer.Equals(item.From,item.To)||
                !SamePath(directory,System.IO.Path.GetDirectoryName(item.From)!)||
                !SamePath(directory,System.IO.Path.GetDirectoryName(item.To)!)||
                !SamePath(item.To,BatchDestination(directory,System.IO.Path.GetFileName(item.To))))
                throw new IOException("Invalid or duplicate batch path.");
            if(item.Stamp.Bytes<0||item.Stamp.Bytes>BatchRenameFileBytes||
                (bytes=checked(bytes+item.Stamp.Bytes))>BatchRenameBytes)
                throw new IOException("Batch rename exceeds the safe operation limit.");
            await ValidateBatchItem(item,ct).ConfigureAwait(false);
        }
        if(from.Overlaps(to))throw new IOException("Renaming over another batch source is not supported.");

        var moved=new List<BatchRenameItem>();
        try{
            foreach(var item in plan.Items){
                ct.ThrowIfCancellationRequested();
                // Preflight all entries, then check each again immediately
                // before its non-overwriting OS operation.
                RequirePath(directory,true);
                await ValidateBatchItem(item,ct).ConfigureAwait(false);
                ct.ThrowIfCancellationRequested();
                File.Move(item.From,item.To,false);
                moved.Add(item);
                if(await RequireBatchStamp(item.To,CancellationToken.None).ConfigureAwait(false)!=item.Stamp)
                    throw new IOException("A renamed file changed during the operation.");
            }
        }catch(Exception error){
            var unrecovered=new List<string>();
            foreach(var item in moved.AsEnumerable().Reverse()){
                try{
                    RequirePath(directory,true);
                    await ValidateBatchItem(new(item.To,item.From,item.Stamp),CancellationToken.None).ConfigureAwait(false);
                    File.Move(item.To,item.From,false);
                }catch(Exception rollbackError){
                    // Never remove a file or overwrite another occupant to force
                    // recovery. List exact names to inspect manually.
                    unrecovered.Add(item.To+" → "+item.From+" ("+rollbackError.Message+")");
                }
            }
            if(unrecovered.Count>0)throw new IOException("Batch interrupted; automatic rollback was incomplete. Inspect these files manually:\n"+
                string.Join("\n",unrecovered)+"\n"+error.Message,error);
            if(error is OperationCanceledException)throw;
            throw new IOException("Batch interrupted; all completed renames were rolled back. "+error.Message,error);
        }
    }

    static async Task ValidateBatchItem(BatchRenameItem item,CancellationToken ct)
    {
        if(await RequireBatchStamp(item.From,ct).ConfigureAwait(false)!=item.Stamp)
            throw new IOException("A selected file changed since preview (or since rename): "+item.From);
        RequireFreeBatchPath(item.To);
    }
}
