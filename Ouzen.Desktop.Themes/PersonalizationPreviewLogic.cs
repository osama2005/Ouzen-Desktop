using System.Text.Json.Nodes;

namespace Ouzen;

// Theme packages can contain wallpaper, performance, native panel style and
// other settings. A live interface preview must only stage the five appearance
// fields; the separate explicit Apply selected parts command remains available.
internal static class PersonalizationPreviewLogic
{
    internal static JsonObject? StageTheme(JsonObject draft, JsonObject theme)
    {
        static string? StringField(JsonObject o,string key) =>
            o[key] is JsonValue value && value.TryGetValue<string>(out var text)?text:null;
        static bool Hex(string? text)=>text is {Length:7} && text[0]=='#' && text.Skip(1).All(Uri.IsHexDigit);
        var mode=StringField(theme,"appearance");
        var accent=StringField(theme,"accent");
        var bg=StringField(theme,"bg");
        var fg=StringField(theme,"fg");
        if(mode is not ("light" or "dark" or "system")||!Hex(accent)||!Hex(bg)||!Hex(fg))return null;
        var next=new JsonObject();
        foreach(var key in AppearancePresetLogic.Keys)
            if(draft.ContainsKey(key))next[key]=draft[key]?.DeepClone();
        next["appearance"]=mode;
        next["accent"]=accent;
        next["workspacePalette"]=LimeTheme.IsGlassPreset(theme)?LimeTheme.GlassPalette:LimeTheme.IsPreset(theme)?LimeTheme.Palette:"theme";
        next["workspaceThemeBackground"]=bg;
        next["workspaceThemeForeground"]=fg;
        return next;
    }
}
