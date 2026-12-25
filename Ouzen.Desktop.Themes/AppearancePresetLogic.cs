using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;

namespace Ouzen;

// Named local interface presets are separate from portable .ouzentheme
// packages and whole-workspace backups. Only validated presentation values
// enter this record; the database never receives the source settings object.
internal static class AppearancePresetLogic
{
    internal const string Kind = "appearancePresets";
    internal const int MaximumPresets=24, MaximumNameLength=48;
    internal static readonly string[] Keys=[
        "appearance","workspacePalette","workspaceThemeBackground","workspaceThemeForeground",
        "accent","scale","arabicTypeface","uiSounds","compact","expandSidebarOnNarrow","reduceMotion","reduce",
        "workspaceGlass","workspaceIconSize","workspaceIconColor","workspaceDensity","workspaceGlow","workspaceButtonShape","workspaceGradients",
        "workspaceAdaptiveGlass","workspaceCardRadius","workspaceSpacing","workspaceGlowColor","workspaceGlowIntensity"];
    static readonly HashSet<string> BoolKeys=new(StringComparer.Ordinal){
        "uiSounds","compact","expandSidebarOnNarrow","reduceMotion","reduce","workspaceGlow","workspaceGradients","workspaceAdaptiveGlass"};
    static bool IsChoice(string value,params string[] choices)=>choices.Contains(value,StringComparer.Ordinal);
    static bool Hex(string value)=>value.Length==7&&value[0]=='#'&&value.Skip(1).All(Uri.IsHexDigit);
    internal static string? ValidName(string? raw)
    {
        if(raw is null)return null;
        string name;
        try{name=raw.Trim().Normalize(NormalizationForm.FormC);}catch(ArgumentException){return null;}
        if(name.Length is <1 or >MaximumNameLength)return null;
        // No invisibly formatted/control text in a displayed selector.
        foreach(var rune in name.EnumerateRunes())
        {
            var cat=Rune.GetUnicodeCategory(rune);
            if(cat is UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator or UnicodeCategory.Surrogate or UnicodeCategory.OtherNotAssigned)return null;
        }
        return name;
    }
    internal static bool NameAvailable(IEnumerable<string> existing,string name,string? except=null)=>
        ValidName(name)==name&&!existing.Any(n=>!n.Equals(except,StringComparison.Ordinal)&&
            string.Equals(ValidName(n),name,StringComparison.OrdinalIgnoreCase));

    static bool ValidValue(string key,JsonNode? node)
    {
        if(node is not JsonValue value)return false;
        if(BoolKeys.Contains(key))return value.TryGetValue<bool>(out _);
        if(key is "scale" or "workspaceGlass" or "workspaceIconSize" or "workspaceGlowIntensity")
        {
            if(!value.TryGetValue<int>(out var n))return false;
            return key switch{"scale"=>n is >=85 and <=135,"workspaceGlass"=>n is 80 or 88 or 96 or 100,
                "workspaceIconSize"=>n is 85 or 100 or 115 or 130,"workspaceGlowIntensity"=>n is >=0 and <=100,_=>false};
        }
        if(!value.TryGetValue<string>(out var text)||text is null)return false;
        return key switch
        {
            "appearance"=>IsChoice(text,"light","dark","system"),
            "workspacePalette"=>IsChoice(text,"glass",LimeTheme.Palette,"graphite","garnet","cocoa","indigo","lagoon","clay","ink","theme"),
            "workspaceThemeBackground" or "workspaceThemeForeground" or "accent"=>Hex(text),
            "arabicTypeface"=>IsChoice(text,"harmattan","segoe","naskh","ruqah","thuluth"),
            "workspaceIconColor"=>IsChoice(text,"theme","accent","monochrome"),
            "workspaceDensity"=>IsChoice(text,"compact","comfortable","wide"),
            "workspaceButtonShape"=>IsChoice(text,"rounded","pill","soft"),
            "workspaceCardRadius"=>IsChoice(text,"inherit","square","rounded","soft"),
            "workspaceSpacing"=>IsChoice(text,"auto","tight","regular","relaxed"),
            "workspaceGlowColor"=>IsChoice(text,"palette","lime","blue","violet","teal"),
            _=>false
        };
    }
    static bool ValidateValues(JsonObject values)
    {
        if(values.Count>Keys.Length||values.Any(p=>!Keys.Contains(p.Key,StringComparer.Ordinal)||!ValidValue(p.Key,p.Value)))return false;
        if(values["workspacePalette"]?.GetValue<string>()=="theme"&&
            (!values.ContainsKey("workspaceThemeBackground")||!values.ContainsKey("workspaceThemeForeground")))return false;
        return true;
    }
    internal static JsonObject? Capture(JsonObject source)
    {
        var values=new JsonObject();
        foreach(string key in Keys)
            if(source.ContainsKey(key))values[key]=source[key]?.DeepClone();
        return ValidateValues(values)?new JsonObject{{"schema",1},{"values",values}}:null;
    }
    internal static JsonObject? Read(JsonObject record)
    {
        if(record.Count!=2||record["schema"] is not JsonValue schema||
           !schema.TryGetValue<int>(out var version)||version!=1||record["values"] is not JsonObject values||
           !ValidateValues(values))return null;
        return (JsonObject)values.DeepClone();
    }
}

// The real local store is exercised against a disposable SQLite database in
// the aggregate test suite. All mutations use kind/name parameters; insert is
// bounded and non-overwriting, rename is one statement, delete is explicit.
internal static class AppearancePresetStore
{
    internal static bool Create(Library db,string name,JsonObject record)
    {
        const string kind=AppearancePresetLogic.Kind;
        var current=db.Load(kind);
        if(AppearancePresetLogic.Read(record)==null||!AppearancePresetLogic.NameAvailable(current.Keys,name)||
           current.Count>=AppearancePresetLogic.MaximumPresets)return false;
        db.Exec("INSERT INTO saved(kind,name,content) SELECT $p0,$p1,$p2 WHERE (SELECT COUNT(*) FROM saved WHERE kind=$p0)<$p3 AND NOT EXISTS(SELECT 1 FROM saved WHERE kind=$p0 AND name=$p1 COLLATE NOCASE)",
            kind,name,record.ToJsonString(),AppearancePresetLogic.MaximumPresets);
        return db.Load(kind).TryGetValue(name,out var result)&&JsonNode.DeepEquals(result,record);
    }
    internal static bool Rename(Library db,string oldName,string newName,JsonObject expected)
    {
        const string kind=AppearancePresetLogic.Kind;
        var current=db.Load(kind);
        if(!AppearancePresetLogic.NameAvailable(current.Keys,newName,oldName)||
           !current.TryGetValue(oldName,out var latest)||!JsonNode.DeepEquals(latest,expected))return false;
        if(oldName==newName)return true;
        db.Exec("UPDATE saved SET name=$p0 WHERE kind=$p1 AND name=$p2 AND content=$p3 AND NOT EXISTS(SELECT 1 FROM saved WHERE kind=$p1 AND name=$p0 COLLATE NOCASE AND name<>$p2)",newName,kind,oldName,expected.ToJsonString());
        var check=db.Load(kind);
        return !check.ContainsKey(oldName)&&check.TryGetValue(newName,out var result)&&JsonNode.DeepEquals(expected,result);
    }
    internal static bool Delete(Library db,string name,JsonObject expected)
    {
        const string kind=AppearancePresetLogic.Kind;
        if(!db.Load(kind).TryGetValue(name,out var latest)||!JsonNode.DeepEquals(latest,expected))return false;
        db.Exec("DELETE FROM saved WHERE kind=$p0 AND name=$p1 AND content=$p2",kind,name,expected.ToJsonString());
        return !db.Load(kind).ContainsKey(name);
    }
}
