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
    static void DockFolders(JsonObject dock, JsonNode? node)
    {
        var folders=node as JsonArray ?? throw new InvalidDataException("Invalid dock folders");
        Require(folders.Count<=12);
        var ids=new HashSet<string>(StringComparer.Ordinal);
        var used=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pins=(dock["items"] as JsonArray ?? new JsonArray()).Select(x=>x?.GetValue<string>()??"").ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach(var entry in folders)
        {
            var group=entry as JsonObject ?? throw new InvalidDataException("Invalid dock folder");
            Require(group.Count==3&&group.All(x=>x.Key is "id" or "name" or "items"));
            var id=S(group,"id");var name=S(group,"name");
            Require(id.Length is >0 and <=100&&id.All(c=>char.IsAsciiLetterOrDigit(c)||c is '-' or '_')&&ids.Add(id));
            Require(System.Text.Encoding.UTF8.GetByteCount(name) is >0 and <=160&&!name.Any(char.IsControl));
            var items=group["items"] as JsonArray ?? throw new InvalidDataException("Invalid dock folder items");
            Require(items.Count is >=2 and <=20);
            foreach(var item in items)
            {
                var path=item!.GetValue<string>();
                Require((ValidPath(path)||path.StartsWith(@"shell:AppsFolder\",StringComparison.Ordinal)&&
                    !path.Contains("..")&&!path.Contains('"')&&!path.Any(char.IsControl))&&pins.Contains(path)&&used.Add(path));
            }
        }
    }
    static void ShortcutMap(JsonNode? node)
    {
        Require(node is JsonObject shortcuts&&shortcuts.Count<=32);
        foreach(var pair in (JsonObject)node!)
            Require(pair.Key.Length<=64&&!pair.Key.Any(char.IsControl)&&pair.Value is JsonValue value&&
                value.TryGetValue<string>(out var chord)&&chord!=null&&chord.Length<=32&&!chord.Any(char.IsControl));
        // Use the same runtime allow-list and duplicate rejection as the actual editor.
        var sample=new JsonObject{[AppShortcutLogic.Key]=node!.DeepClone()};
        _=AppShortcutLogic.Load(sample,out bool rejected);
        Require(!rejected);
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
                    if(key=="widgets")
                    {
                        if(panel.ContainsKey("adaptiveWidget"))Require(S(panel,"adaptiveWidget") is "off" or "time" or "ac");
                        if(panel.ContainsKey("adaptiveGlass"))Require(panel["adaptiveGlass"] is JsonValue glass&&glass.TryGetValue<bool>(out _));
                        if(S(panel,"type")=="launchergroup")
                        {
                            var targets=panel["items"] as JsonArray;Require(targets==null||targets.Count<=8);
                            if(targets!=null)foreach(var targetNode in targets){
                                var target=targetNode!.GetValue<string>();
                                Require(ValidPath(target)&&(Path.GetExtension(target).ToLowerInvariant() is ".exe" or ".lnk")&&!target.Contains('"'));
                            }
                        }
                        if(S(panel,"type")=="appointments"&&panel.ContainsKey("appointments"))
                            Require(AdvancedWidgetLogic.Appointments(S(panel,"appointments"))==S(panel,"appointments"));
                        if(S(panel,"type")=="worldcities"&&panel.ContainsKey("cityZones")){
                            var text=S(panel,"cityZones");
                            var zones=AdvancedWidgetLogic.Lines(text,7);
                            Require(text.Length<=1024&&zones.Length<=6&&zones.Distinct(StringComparer.Ordinal).Count()==zones.Length&&
                                zones.All(z=>z.Length<=128&&!z.Any(char.IsControl)));
                        }
                        if(S(panel,"type")=="weeklyweather"){
                            Require(S(panel,"weeklyLines").Length<=1024&&AdvancedWidgetLogic.Lines(S(panel,"weeklyLines"),8).Length<=7);
                            Require(S(panel,"weeklyFetched").Length<=32);
                        }
                    }
                    if (S(panel, "type") == "clipboard")
                        panel["enabled"] = false;
                    foreach (var (name, value) in panel)
                        if(key=="docks"&&name=="adaptiveRules")AdaptiveRules(value);
                        else if(key=="docks"&&name=="appFolders")DockFolders(panel,value);
                        else if (name != "items")
                            Require(value is JsonValue);
                }
            }
            else if (key == "nexus") NexusDockLogic.ValidateNexus(v!.AsObject());
            else if(key==AppShortcutLogic.Key)ShortcutMap(v);
            else if(key=="workspaceGlowColor")
                Require(v is JsonValue glowColor&&glowColor.TryGetValue<string>(out var choice)&&
                    choice is "palette" or "lime" or "blue" or "violet" or "teal");
            else if(key=="workspaceGlowIntensity")
                Require(v is JsonValue glowIntensity&&glowIntensity.TryGetValue<int>(out var intensity)&&intensity is >=0 and <=100);
            else if(key=="workspaceGlow")
                Require(v is JsonValue glowEnabled&&glowEnabled.TryGetValue<bool>(out _));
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
        o["onboardingPending"] = false;
        o["startup"] = false;
        o["githubUpdates"] = false;
        o["autoUpdates"] = false;
        o.Remove("feed");
        return o;
    }
}
