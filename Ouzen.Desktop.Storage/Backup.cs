using System.Text.Json.Nodes;
using System.Text.Json;
namespace Ouzen;

internal static class Backup
{
    static string S(JsonObject o, string key) => o[key]?.GetValue<string>() ?? "";
    static void Require(bool valid)
    {
        if (!valid)
            throw new InvalidDataException("Invalid settings backup / نسخة غير صالحة");
    }
    static bool ValidPath(string p) => p.Length is > 3 and < 32000 && char.IsAsciiLetter(p[0]) && p[1] == ':' && p[2] == '\\' && p.IndexOf(':', 2) < 0 && !p.Any(char.IsControl);
    static void Media(string s) => Require(ValidPath(s) && Wall.Kind(s) != "");
    static void AdaptiveRules(JsonNode? node)
    {
        var rules=node as JsonArray ?? throw new InvalidDataException("Invalid adaptive-dock rules");
        Require(rules.Count<=12);
        var apps=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var entry in rules)
        {
            var rule=entry as JsonObject ?? throw new InvalidDataException("Invalid adaptive-dock rule");
            var app=S(rule,"app");
            Require(ValidPath(app)&&Path.GetExtension(app).Equals(".exe",StringComparison.OrdinalIgnoreCase)&&apps.Add(app));
            foreach(var (key,value) in rule)
            {
                Require(value is JsonValue && (key is "app" or "enabled" or "side" or "icon" or "opacity"));
                if(key=="enabled")Require(value is JsonValue enabled&&enabled.TryGetValue<bool>(out _));
                if(key=="side")Require(S(rule,key) is "bottom" or "top" or "left" or "right");
                if(key=="icon")Require(value is JsonValue icon&&icon.TryGetValue<int>(out int dimension)&&dimension is >=16 and <=128);
                if(key=="opacity")Require(value is JsonValue opacity&&opacity.TryGetValue<int>(out int alpha)&&alpha is >=12 and <=100);
            }
        }
    }
    public static JsonObject Parse(byte[] bytes)
    {
        Require(bytes.Length <= 4 * 1024 * 1024);
        var o = JsonNode.Parse(bytes, documentOptions: new JsonDocumentOptions { MaxDepth = 14 })!.AsObject();
        Require(o["schema"]?.GetValue<int>() == 1);
        foreach (var (key, v) in o)
        {
            if (key is "widgets" or "groups" or "docks" or "rules" or "custom" or "playlist")
            {
                var array = v!.AsArray();
                Require(array.Count <= 4096);
                foreach (var entry in array)
                {
                    if (key == "playlist")
                    {
                        Media(entry!.GetValue<string>());
                        continue;
                    }
                    var panel = entry!.AsObject();
                    if(key=="docks")panel.Remove("replaceBar"); // require local opt-in
                    if (panel.ContainsKey("items"))
                        foreach (var link in panel["items"]!.AsArray())
                        {
                            string item = link!.GetValue<string>();
                            Require(ValidPath(item) || (Uri.TryCreate(item, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https") || (item.StartsWith(@"shell:AppsFolder\") && !item.Contains("..") && !item.Contains('"')));
                        }
                    if (panel.ContainsKey("wall"))
                        Media(S(panel, "wall"));
                    if (panel.ContainsKey("file"))
                    {
                        string f = S(panel, "file");
                        Require(ValidPath(f));
                        if (S(panel, "type") == "photo")
                            Require(Wall.Kind(f) == "image");
                        if (S(panel, "type") == "music")
                            Require(Path.GetExtension(f).ToLowerInvariant() is ".mp3" or ".wav");
                    }
                    if (S(panel, "type") == "clipboard")
                        panel["enabled"] = false;
                    foreach (var (name, value) in panel)
                        if(key=="docks"&&name=="adaptiveRules")AdaptiveRules(value);
                        else if (name != "items")
                            Require(value is JsonValue);
                }
            }
            else if (key == "walls")
            {
                foreach (var pair in v!.AsObject())
                {
                    var w = pair.Value!.AsObject();
                    Media(S(w, "path"));
                    if (w.ContainsKey("source"))
                        Media(S(w, "source"));
                    Require(w.All(x => x.Value is JsonValue));
                }
            }
            else
                Require(v is JsonValue);
        }
        if (S(o, "cursor") != "")
            Require(ValidPath(S(o, "cursor")) && Path.GetExtension(S(o, "cursor")).ToLowerInvariant() is ".cur" or ".ani");
        o["startup"] = false;
        o["githubUpdates"] = false;
        o["autoUpdates"] = false;
        o.Remove("feed");
        return o;
    }
}
