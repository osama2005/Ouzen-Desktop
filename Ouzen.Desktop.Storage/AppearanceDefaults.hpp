#pragma once
#include "../Ouzen.Desktop.Profiles/Rules.hpp"

namespace ouzen::appearance_defaults {
inline constexpr const char *theme = "Ouzen Glass";
inline constexpr const char *palette = "glass";
inline constexpr const char *accent = "#5CC8FF"; // Ice-blue accent matching the Ouzen Glass emblem.
inline constexpr const char *mode = "dark";

// A v1.9 profile with no mode/palette and only the old factory values never
// selected an appearance. Upgrade those implicit defaults, not an owner's
// explicit dark/light/system setting, custom accent, palette or theme.
inline bool upgradeImplicit(J &s) {
    if (!s.is_object() || s.contains("appearance") || s.contains("workspacePalette") ||
        s.contains("workspaceThemeBackground") || s.contains("workspaceThemeForeground") ||
        s.contains("workspaceAppearanceUndo"))
        return false;
    if ((s.contains("theme") && str(s,"theme")!="Ouzen Blue") ||
        (s.contains("accent") && lower(str(s,"accent"))!="#287eff"))
        return false;
    s["theme"]=theme;
    s["workspacePalette"]=palette;
    s["accent"]=accent;
    s["appearance"]=mode;
    return true;
}
} // namespace ouzen::appearance_defaults
