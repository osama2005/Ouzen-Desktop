using System.Text.Json.Nodes;
namespace Ouzen;
internal static class FavoriteWallpaperLogic
{
    internal const string Kind="wallpaper-favorites";
    internal const int MaxCollections=32,MaxPaths=256,MaxName=80;
    internal static bool ValidName(string name)=>name.Length is >0 and <=MaxName&&!name.Any(char.IsControl);
    internal static JsonObject Snapshot(IEnumerable<string> paths)
    {
        var distinct=paths.Distinct(StringComparer.OrdinalIgnoreCase).Take(MaxPaths+1).ToArray();
        if(distinct.Length is 0 or >MaxPaths || distinct.Any(x=>x.Length is 0 or >2048 || x.Any(char.IsControl)))
            throw new InvalidDataException("Wallpaper favorite collection size/path is invalid.");
        return new JsonObject {["schema"]=1,["paths"]=new JsonArray(distinct.Select(x=>(JsonNode?)JsonValue.Create(x)).ToArray())};
    }
    internal static string[] Read(JsonObject data)
    {
        if(data["schema"] is not JsonValue v||!v.TryGetValue<int>(out int schema)||schema!=1||
            data["paths"] is not JsonArray paths||paths.Count is 0 or >MaxPaths)return [];
        var result=new List<string>();
        foreach(var p in paths)
            if(p is JsonValue value&&value.TryGetValue<string>(out string? path)&&path!=null&&path.Length is >0 and <=2048&&!path.Any(char.IsControl))result.Add(path);
            else return [];
        return result.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }
    internal static string[] Matched(IEnumerable<string> saved,IEnumerable<string> available)
    {
        var paths=new HashSet<string>(available,StringComparer.OrdinalIgnoreCase);
        return saved.Where(paths.Contains).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }
}
