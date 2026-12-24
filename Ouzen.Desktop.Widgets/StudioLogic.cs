using System.Text.Json.Nodes;
namespace Ouzen;

// Scalar fields remain compatible with the existing backup/snapshot validators.
internal static class StudioLogic
{
    internal static readonly string[] ValidParts = ["clock", "weather", "battery", "media"];
    internal static string[] Parts(JsonObject? item)
    {
        if (item?["studioParts"] is not JsonValue v || !v.TryGetValue<string>(out var raw) ||
            raw == null || raw.Length > 64) return [];
        return raw.Split(',').Where(ValidParts.Contains).Distinct(StringComparer.Ordinal).ToArray();
    }
    internal static string Encode(IEnumerable<string> parts) =>
        string.Join(",", parts.Where(ValidParts.Contains).Distinct(StringComparer.Ordinal));
    internal static bool Grid(JsonObject? item) =>
        item?["studioLayout"] is JsonValue v && v.TryGetValue<string>(out var text) && text=="grid";
    internal static string Weather(string? reading)
    {
        if (reading is null || reading.Length > 256 ||
            !reading.Contains("°C",StringComparison.Ordinal) ||
            !reading.Contains('·') || !reading.Contains("Open-Meteo",StringComparison.Ordinal) ||
            System.Text.Encoding.UTF8.GetByteCount(reading)>512) return "";
        return reading;
    }
    internal static bool GoodName(string name)=>!string.IsNullOrWhiteSpace(name)&&name.Length<=80&&!name.Any(char.IsControl);
    internal static void Set(JsonObject item,string name,IEnumerable<string> parts,bool grid,string weather)
    {
        var encoded=Encode(parts);
        if (encoded.Length==0 || !GoodName(name))
            throw new InvalidDataException("Invalid widget composition / تركيب الويدجت غير صالح");
        item["name"]=name.Trim();
        item["studioParts"]=encoded;
        item["studioLayout"]=grid?"grid":"stack";
        if (Parts(item).Contains("weather")) item["studioWeather"]=Weather(weather);
        else item.Remove("studioWeather");
    }
}
