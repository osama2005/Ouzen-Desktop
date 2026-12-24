using System.Text.Json.Nodes;

namespace Ouzen;

// Keep the shipped brand color tied to the real logo, not its preview artwork.
internal static class LimeTheme
{
    internal const string Name="Ouzen Lime";
    internal const string Palette="lime";
    internal const string Accent="#E8FF39";
    internal const string Background="#171A1B";
    internal const string Foreground="#F5F6F1";
    internal const string Mode="dark";
    internal const string FollowPalette="#287EFF"; // Existing appearance preference sentinel.

    // A package or copied theme with modified colors must use its own colors.
    internal static bool IsPreset(JsonObject theme)
    {
        static string Text(JsonObject o,string key)=>o[key] is JsonValue value&&value.TryGetValue<string>(out var s)?s??"":"";
        return Text(theme,"name")==Name && Text(theme,"appearance")==Mode &&
            Text(theme,"accent").Equals(Accent,StringComparison.OrdinalIgnoreCase) &&
            Text(theme,"bg").Equals(Background,StringComparison.OrdinalIgnoreCase) &&
            Text(theme,"fg").Equals(Foreground,StringComparison.OrdinalIgnoreCase);
    }
    internal static bool IsLogoAccent(string value)=>value.Equals(Accent,StringComparison.OrdinalIgnoreCase);
    internal static bool FollowsPalette(string palette,string preference)
        => preference.Equals(FollowPalette,StringComparison.OrdinalIgnoreCase)||(palette==Palette&&IsLogoAccent(preference));

    internal static string AccentOnPalette(string priorPalette,string nextPalette,string preference)
        => FollowsPalette(priorPalette,preference) && priorPalette!=nextPalette
            ? nextPalette==Palette?Accent:FollowPalette
            : preference;
}
