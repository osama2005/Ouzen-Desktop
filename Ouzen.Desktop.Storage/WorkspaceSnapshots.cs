using System.Text;
using System.Text.Json.Nodes;
namespace Ouzen;

// The same trusted local settings validator as Export/Restore, but snapshots copy
// customization fields only. Runtime flags, startup and OS integrations remain current.
internal static class WorkspaceSnapshots
{
    public const string Kind = "workspaceSnapshots";
    const int MaxBytes = 4 * 1024 * 1024 - 512;
    static readonly string[] Keys = [
        "accent","appearance","theme","workspacePalette","workspaceThemeBackground","workspaceThemeForeground",
        "arabicTypeface","scale","compact","expandSidebarOnNarrow","reduceMotion","uiSounds","reduce",
        "workspaceGlass","workspaceIconSize","workspaceIconColor","workspaceDensity","workspaceGlow","workspaceButtonShape","workspaceGradients",
        "workspaceAdaptiveGlass","workspaceCardRadius","workspaceSpacing","workspaceGlowColor","workspaceGlowIntensity",
        "quality","limit","rate","hardware","pauseFull","pauseBattery","pauseLock","pause","pauseWidgets","smartPerformance",
        "hideDock","hideIcons","iconSize","cursor","walls","playlist","interval","mute",
        "widgets","groups","docks","nexus","custom","rules","profile","automatic"
    ];
    public static JsonObject Capture(JsonObject source)
    {
        var result = new JsonObject { ["schema"] = 1 };
        foreach (string key in Keys)
            if (source[key] is JsonNode value) result[key] = value.DeepClone();
        // validate and apply the existing privacy/Windows replacement policy
        return Sanitize(result);
    }
    static JsonObject Sanitize(JsonObject state)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(state.ToJsonString());
        if (bytes.Length > MaxBytes) throw new InvalidDataException("Snapshot too large / النسخة كبيرة جداً");
        var validated = Backup.Parse(bytes);
        var result = new JsonObject { ["schema"] = 1 };
        foreach (string key in Keys)
            if (validated[key] is JsonNode value) result[key] = value.DeepClone();
        return result;
    }
    public static JsonObject Merge(JsonObject current, JsonObject snapshot)
    {
        var validated = Sanitize(snapshot);
        var result = current.DeepClone().AsObject();
        foreach (string key in Keys)
        {
            result.Remove(key);
            if (validated[key] is JsonNode value) result[key] = value.DeepClone();
        }
        return result;
    }
    public static bool GoodName(string name) =>
        name.Length is > 0 and <= 80 && !name.Any(char.IsControl);
    public static JsonObject Record(JsonObject current) => new()
    {
        ["created"] = DateTimeOffset.UtcNow.ToString("O"),
        ["settings"] = Capture(current)
    };
    public static void SaveNew(Library db,string name,JsonObject state)
    {
        if (!GoodName(name)) throw new InvalidDataException("Choose a short name / اختر اسماً قصيراً");
        // Never overwrite a previous name, including a corrupt row or an ASCII case-only duplicate.
        if(!db.SaveUnique(Kind,name,Record(state)))
            throw new InvalidDataException("Snapshot name already exists / اسم النسخة موجود مسبقاً");
    }
}
