using System.Text.Json.Nodes;
namespace Ouzen;

// Edit only the current matching instance, never a positional array slot or a
// replacement with a new ID. Unchanged fields can be updated by desktop actions.
internal static class InstalledWidgetLogic
{
    internal static void Apply(JsonArray widgets, JsonObject original, JsonObject draft)
    {
        string id=Text(original,"id"), kind=Text(original,"type");
        if(id.Length==0 || kind.Length==0 || Text(draft,"id")!=id || Text(draft,"type")!=kind)
            throw new InvalidOperationException("Widget identity changed. / تغيّرت هوية الويدجت.");
        var matches=widgets.OfType<JsonObject>().Where(w=>Text(w,"id")==id).ToArray();
        if(matches.Length!=1 || Text(matches[0],"type")!=kind)
            throw new InvalidOperationException("Widget changed; reopen its editor. / تغيّر الويدجت؛ أعد فتح محرّره.");
        var current=matches[0];
        foreach(var k in original.Select(x=>x.Key).Union(draft.Select(x=>x.Key),StringComparer.Ordinal))
        {
            if(k is "id" or "type") continue;
            bool had=original.TryGetPropertyValue(k,out var before), has=draft.TryGetPropertyValue(k,out var after);
            if(had==has && JsonNode.DeepEquals(before,after))continue;
            if(has)current[k]=after?.DeepClone();
            else current.Remove(k);
        }
    }
    internal static string Text(JsonObject item,string key) => item[key]?.ToString()??"";
    internal static bool Matches(JsonObject widget,string query,string design)
    {
        var term=query.Trim();
        return term.Length==0 || (Text(widget,"name")+" "+Text(widget,"type")+" "+design)
            .Contains(term,StringComparison.OrdinalIgnoreCase);
    }
}
