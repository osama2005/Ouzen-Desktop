namespace Ouzen;
internal static class ThumbnailCachePolicy
{
    internal const long MaxBytes=64L*1024*1024;
    internal const int MaxFiles=256;
    internal const long MaxItemBytes=2L*1024*1024;
    internal static bool GeneratedName(string name)=>Path.GetExtension(name).Equals(".jpg",StringComparison.OrdinalIgnoreCase)
        &&Guid.TryParseExact(Path.GetFileNameWithoutExtension(name),"N",out _);
    internal static bool SafeDirectory(string directory)
    {
        try{
            for(DirectoryInfo? current=new(directory);current!=null;current=current.Parent)
                if(!current.Exists||(current.Attributes&System.IO.FileAttributes.ReparsePoint)!=0)return false;
            return true;
        }catch{return false;}
    }
    internal static IEnumerable<FileInfo> Evictions(IEnumerable<FileInfo> candidates)
    {
        var files=candidates.Where(f=>GeneratedName(f.Name)&&(f.Attributes&(System.IO.FileAttributes.ReparsePoint|System.IO.FileAttributes.Directory))==0)
            .OrderBy(f=>f.LastWriteTimeUtc).ThenBy(f=>f.Name,StringComparer.Ordinal).ToList();
        long size=files.Sum(f=>f.Length);int count=files.Count;
        foreach(var f in files){
            if(count<=MaxFiles&&size<=MaxBytes&&f.Length<=MaxItemBytes)continue;
            size-=f.Length;count--;yield return f;
        }
    }
}
