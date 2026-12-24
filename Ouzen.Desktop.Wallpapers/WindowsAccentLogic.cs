namespace Ouzen;

internal enum WindowsAccentMode { Unknown, Manual, Automatic }
internal enum WindowsAccentAction { None, NotConfirmed, Unavailable, ObserveWindows, OpenWindowsSettings }
internal readonly record struct WallpaperDisplayAccent(string Id, bool Primary, string Current);

internal static class WindowsWallpaperAccentLogic
{
    internal const string ColorsPage = "ms-settings:personalization-colors";
    // Windows has a single accent, not one independently configurable value
    // for every monitor. Only a still image on the primary/all displays is
    // eligible for this handoff to the system's own wallpaper color mode.
    internal static bool IsTargetAllowed(string target, IReadOnlyList<WallpaperDisplayAccent> displays)
        => displays.Count>0 && displays.Any(d=>d.Primary) &&
            (target=="*" || displays.Any(d=>d.Primary&&d.Id==target));

    internal static bool Confirmed(string expected,string target,IReadOnlyList<WallpaperDisplayAccent> displays,
        bool safe,string? engineWarning)
    {
        if(safe||!string.IsNullOrEmpty(engineWarning)||string.IsNullOrWhiteSpace(expected)||
            !IsTargetAllowed(target,displays))return false;
        // The engine returns native IDesktopWallpaper readback, not just the
        // saved library selection. Its exact applied path can be a converted
        // WebP cache image, so compare against the actual transmitted path.
        bool matches(WallpaperDisplayAccent d) =>
            !string.IsNullOrWhiteSpace(d.Current)&&
            string.Equals(d.Current.Replace('/','\\'),expected.Replace('/','\\'),StringComparison.OrdinalIgnoreCase);
        return target=="*"?displays.All(matches):displays.Any(d=>d.Primary&&d.Id==target&&matches(d));
    }

    internal static WindowsAccentAction Decide(bool requested,bool confirmed,bool? highContrast,WindowsAccentMode mode)
    {
        if(!requested)return WindowsAccentAction.None;
        if(highContrast!=false)return WindowsAccentAction.Unavailable;
        if(!confirmed)return WindowsAccentAction.NotConfirmed;
        return mode==WindowsAccentMode.Automatic
            ? WindowsAccentAction.ObserveWindows : WindowsAccentAction.OpenWindowsSettings;
    }
}
