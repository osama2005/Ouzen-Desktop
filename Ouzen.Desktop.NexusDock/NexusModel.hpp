#pragma once
#include <nlohmann/json.hpp>
#include <algorithm>
#include <array>
#include <cctype>
#include <cmath>
#include <set>
#include <string>
#include <vector>

namespace ouzen::nexus {
using J = nlohmann::json;
using std::string;
using std::vector;

inline constexpr int MaxDocks = 6;
inline constexpr int MaxItems = 64;
inline constexpr int MaxChildren = 24;
inline constexpr int MaxAlarms = 16;
inline constexpr double Pi = 3.14159265358979323846;

struct ThemePreset {
    const char *id;
    const char *bg;
    const char *accent;
    const char *text;
    const char *style;
    int opacity;
    int radius;
    bool blur;
    bool reflections;
};

inline constexpr std::array<ThemePreset, 10> Themes{{
    {"nexus_dark_glass", "#101722", "#5CC8FF", "#F2F6FC", "glass3d", 78, 22, true, true},
    {"ouzen_lime_neon", "#151819", "#E8FF39", "#F5F6F1", "neonEdge", 88, 20, true, true},
    {"aero_crystal", "#1B2A3D", "#66D9FF", "#FFFFFF", "glass3d", 68, 18, true, true},
    {"macos_frosted", "#F0F2F7", "#007AFF", "#141820", "pill", 72, 26, true, true},
    {"obsidian_metal", "#0E1014", "#A0AEC0", "#EDF2F7", "shelf", 92, 12, false, true},
    {"cyber_prism", "#1D1330", "#FF5EDB", "#FFF5FD", "neonEdge", 80, 20, true, true},
    {"carbon_flat", "#1D2024", "#38BDF8", "#F1F5F9", "flat", 94, 14, false, false},
    {"aurora_glow", "#0F2027", "#34D399", "#ECFDF5", "glass3d", 76, 22, true, true},
    {"transparent_minimal", "#101216", "#E2E8F0", "#FFFFFF", "transparent", 28, 18, false, true},
    {"light_frost", "#FFFFFF", "#2563EB", "#0F172A", "pill", 82, 24, true, true},
}};

inline const ThemePreset &themeById(const string &id) {
    for (const auto &t : Themes)
        if (id == t.id)
            return t;
    return Themes[0];
}

inline bool isHexColor(const string &hex) {
    if (hex.size() != 7 || hex[0] != '#')
        return false;
    for (size_t i = 1; i < 7; ++i)
        if (!std::isxdigit(static_cast<unsigned char>(hex[i])))
            return false;
    return true;
}

inline bool inSet(const string &val, std::initializer_list<const char *> allowed) {
    for (const char *a : allowed)
        if (val == a)
            return true;
    return false;
}

inline string jstr(const J &o, const char *key, const string &fallback = "") {
    if (!o.is_object())
        return fallback;
    auto it = o.find(key);
    return it != o.end() && it->is_string() ? it->get<string>() : fallback;
}

inline int jnum(const J &o, const char *key, int fallback, int lo, int hi) {
    if (!o.is_object())
        return fallback;
    auto it = o.find(key);
    if (it == o.end() || !it->is_number())
        return fallback;
    double v = it->get<double>();
    if (!std::isfinite(v))
        return fallback;
    return std::clamp(static_cast<int>(std::lround(v)), lo, hi);
}

inline bool jflag(const J &o, const char *key, bool fallback = false) {
    if (!o.is_object())
        return fallback;
    auto it = o.find(key);
    return it != o.end() && it->is_boolean() ? it->get<bool>() : fallback;
}

inline bool isSafeText(const string &s, size_t maxLen) {
    if (s.size() > maxLen)
        return false;
    for (unsigned char c : s)
        if (c < 0x20 || c == 0x7F)
            return false;
    return true;
}

inline bool isSafeLocalPath(const string &p) {
    if (p.size() < 3 || p.size() > 32000 || !isSafeText(p, 32000))
        return false;
    if (!std::isalpha(static_cast<unsigned char>(p[0])) || p[1] != ':' || (p[2] != '\\' && p[2] != '/'))
        return false;
    return p.find(':', 2) == string::npos;
}

inline bool isSafeUrl(const string &u) {
    if (u.size() < 8 || u.size() > 2048 || !isSafeText(u, 2048))
        return false;
    string low;
    low.reserve(8);
    for (size_t i = 0; i < std::min<size_t>(8, u.size()); ++i)
        low.push_back(static_cast<char>(std::tolower(static_cast<unsigned char>(u[i]))));
    return low.starts_with("https://") || low.starts_with("http://");
}

inline bool isSafeCommand(const string &id) {
    return inSet(id, {"lock", "sleep", "empty_recycle", "monitor_off", "show_desktop", "task_manager",
                      "win_settings", "control_panel", "screenshot", "explorer", "vol_mute", "vol_up",
                      "vol_down", "media_play", "media_next", "media_prev", "open_ouzen", "nexus_settings"});
}

inline bool isSafeModule(const string &id) {
    return inSet(id, {"clock", "cpu", "ram", "net", "disk", "battery", "recycleBin", "weather", "calendar"});
}

inline bool isSafeTheme(const string &id) {
    if (id == "custom")
        return true;
    for (const auto &t : Themes)
        if (id == t.id)
            return true;
    return false;
}

inline bool isSafeItemKind(const string &kind) {
    return inSet(kind, {"app", "url", "command", "module", "subdock", "gridstack", "launchpad", "separator"});
}

inline bool isSafeEdge(const string &edge) { return inSet(edge, {"bottom", "top", "left", "right"}); }
inline bool isSafeAlignment(const string &a) { return inSet(a, {"start", "center", "end"}); }
inline bool isSafeZOrder(const string &z) { return inSet(z, {"alwaysOnTop", "normal", "desktopOnly"}); }
inline bool isSafeSpaceMode(const string &s) { return inSet(s, {"overlay", "reserveSpace", "dodgeWindows", "autoHide"}); }
inline bool isSafeBgStyle(const string &s) { return inSet(s, {"glass3d", "flat", "pill", "shelf", "transparent", "neonEdge"}); }
inline bool isSafeLabelMode(const string &s) { return inSet(s, {"hover", "always", "hidden"}); }
inline bool isSafeLabelPos(const string &s) { return inSet(s, {"above", "below"}); }
inline bool isSafeIndicator(const string &s) { return inSet(s, {"glowDot", "neonBar", "ring", "none"}); }
inline bool isSafeHoverEffect(const string &s) {
    return inSet(s, {"magnify", "bounce", "swing", "glow", "rock", "squish", "fluidWave", "none"});
}
inline bool isSafeLaunchEffect(const string &s) { return inSet(s, {"bounce", "pulse", "spin", "flash", "none"}); }
inline bool isSafeAttentionEffect(const string &s) { return inSet(s, {"bounce", "glow", "rock", "none"}); }
inline bool isSafeDeleteEffect(const string &s) { return inSet(s, {"poof", "shrink", "fade", "none"}); }
inline bool isSafeAnimSpeed(const string &s) { return inSet(s, {"fast", "normal", "smooth"}); }
inline bool isSafeRepeat(const string &s) { return inSet(s, {"once", "daily", "weekdays", "weekly"}); }

inline bool validItem(const J &item, int depth = 0) {
    if (!item.is_object() || depth > 1)
        return false;
    string kind = jstr(item, "kind");
    if (!isSafeItemKind(kind))
        return false;
    if (!isSafeText(jstr(item, "id"), 64) || !isSafeText(jstr(item, "label"), 120))
        return false;
    string target = jstr(item, "target");
    string iconPath = jstr(item, "iconPath");
    if (!iconPath.empty() && !isSafeLocalPath(iconPath))
        return false;
    if (kind == "app") {
        if (!target.empty() && !isSafeLocalPath(target) && !target.starts_with("shell:AppsFolder\\"))
            return false;
    } else if (kind == "gridstack") {
        if (!target.empty() && !isSafeLocalPath(target))
            return false;
    } else if (kind == "url") {
        if (!target.empty() && !isSafeUrl(target))
            return false;
    } else if (kind == "command") {
        if (!target.empty() && !isSafeCommand(target))
            return false;
    } else if (kind == "module") {
        if (!target.empty() && !isSafeModule(target))
            return false;
    } else if (kind == "subdock" || kind == "launchpad") {
        if (item.contains("children")) {
            if (!item["children"].is_array() || item["children"].size() > MaxChildren)
                return false;
            for (const auto &child : item["children"])
                if (!validItem(child, depth + 1))
                    return false;
        }
    }
    return true;
}

inline bool validDock(const J &d) {
    if (!d.is_object())
        return false;
    if (jstr(d, "id").empty() || !isSafeText(jstr(d, "id"), 64) || !isSafeText(jstr(d, "name"), 80))
        return false;
    if (d.contains("edge") && !isSafeEdge(jstr(d, "edge")))
        return false;
    if (d.contains("theme") && !isSafeTheme(jstr(d, "theme")))
        return false;
    if (d.contains("alignment") && !isSafeAlignment(jstr(d, "alignment")))
        return false;
    if (d.contains("zOrder") && !isSafeZOrder(jstr(d, "zOrder")))
        return false;
    if (d.contains("spaceMode") && !isSafeSpaceMode(jstr(d, "spaceMode")))
        return false;
    if (d.contains("backgroundStyle") && !isSafeBgStyle(jstr(d, "backgroundStyle")))
        return false;
    if (d.contains("labelMode") && !isSafeLabelMode(jstr(d, "labelMode")))
        return false;
    if (d.contains("labelPosition") && !isSafeLabelPos(jstr(d, "labelPosition")))
        return false;
    if (d.contains("runningIndicatorStyle") && !isSafeIndicator(jstr(d, "runningIndicatorStyle")))
        return false;
    if (d.contains("hoverEffect") && !isSafeHoverEffect(jstr(d, "hoverEffect")))
        return false;
    if (d.contains("launchEffect") && !isSafeLaunchEffect(jstr(d, "launchEffect")))
        return false;
    if (d.contains("attentionEffect") && !isSafeAttentionEffect(jstr(d, "attentionEffect")))
        return false;
    if (d.contains("deleteEffect") && !isSafeDeleteEffect(jstr(d, "deleteEffect")))
        return false;
    if (d.contains("animationSpeed") && !isSafeAnimSpeed(jstr(d, "animationSpeed")))
        return false;
    for (const char *ck : {"backgroundColor", "accentColor", "textColor"}) {
        if (d.contains(ck) && !isHexColor(jstr(d, ck)))
            return false;
    }
    if (d.contains("screen") && !isSafeText(jstr(d, "screen"), 512))
        return false;
    if (d.contains("items")) {
        if (!d["items"].is_array() || d["items"].size() > MaxItems)
            return false;
        for (const auto &item : d["items"])
            if (!validItem(item))
                return false;
    }
    return true;
}

inline bool validAlarm(const J &a) {
    if (!a.is_object())
        return false;
    if (!isSafeText(jstr(a, "id"), 64) || !isSafeText(jstr(a, "label"), 120))
        return false;
    if (a.contains("hour") && (!a["hour"].is_number_integer() || a["hour"].get<int>() < 0 || a["hour"].get<int>() > 23))
        return false;
    if (a.contains("minute") && (!a["minute"].is_number_integer() || a["minute"].get<int>() < 0 || a["minute"].get<int>() > 59))
        return false;
    if (a.contains("repeat") && !isSafeRepeat(jstr(a, "repeat")))
        return false;
    string cmd = jstr(a, "command");
    if (!cmd.empty() && !isSafeCommand(cmd))
        return false;
    return true;
}

inline bool validConfig(const J &nx) {
    if (!nx.is_object())
        return false;
    if (nx.contains("docks")) {
        if (!nx["docks"].is_array() || nx["docks"].size() > MaxDocks)
            return false;
        for (const auto &d : nx["docks"])
            if (!validDock(d))
                return false;
    }
    if (nx.contains("alarms")) {
        if (!nx["alarms"].is_array() || nx["alarms"].size() > MaxAlarms)
            return false;
        for (const auto &a : nx["alarms"])
            if (!validAlarm(a))
                return false;
    }
    if (nx.contains("modules") && !nx["modules"].is_object())
        return false;
    if (nx.contains("sounds") && !nx["sounds"].is_object())
        return false;
    if (nx.contains("hotkey") && !isSafeText(jstr(nx, "hotkey"), 40))
        return false;
    if (nx.contains("themePreset") && !isSafeText(jstr(nx, "themePreset"), 48))
        return false;
    return true;
}

inline J defaultDock(const string &id = "nexus-main", const string &name = "Nexus Dock") {
    return J{
        {"id", id},
        {"name", name},
        {"enabled", true},
        {"screen", ""},
        {"edge", "bottom"},
        {"alignment", "center"},
        {"edgeOffset", 12},
        {"zOrder", "alwaysOnTop"},
        {"spaceMode", "overlay"},
        {"autoHideDelayMs", 650},
        {"edgeBumpReveal", true},
        {"respectTaskbar", true},
        {"theme", "nexus_dark_glass"},
        {"lockTheme", false},
        {"iconSize", 52},
        {"iconSpacing", 10},
        {"backgroundStyle", "glass3d"},
        {"backgroundColor", "#101722"},
        {"accentColor", "#5CC8FF"},
        {"textColor", "#F2F6FC"},
        {"opacity", 82},
        {"blurBehind", true},
        {"cornerRadius", 22},
        {"reflections", true},
        {"reflectionOpacity", 38},
        {"reflectionHeight", 42},
        {"labelMode", "hover"},
        {"labelPosition", "above"},
        {"fontSize", 12},
        {"runningIndicatorStyle", "neonBar"},
        {"tintBackground", false},
        {"colorizeHue", 0},
        {"hoverEffect", "magnify"},
        {"magnifyScale", 155},
        {"magnifyRange", 3},
        {"launchEffect", "bounce"},
        {"attentionEffect", "bounce"},
        {"deleteEffect", "poof"},
        {"fluidRipple", true},
        {"animationSpeed", "normal"},
        {"showRunningApps", true},
        {"groupRunningWindows", true},
        {"separateRunningApps", true},
        {"minimizeToDock", false},
        {"showSystemTrayIndicator", false},
        {"showControlIcon", true},
        {"autoHideOnlyWhenFocused", true},
        {"openFoldersAsMenus", true},
        {"confirmDelete", true},
        {"dragAndDropEnabled", true},
        {"lockIcons", false},
        {"singleInstanceLaunch", true},
        {"hoverTooltipDelayMs", 120},
        {"showWindowPreviews", true},
        {"keyboardNavigation", true},
        {"multiMonitorProfiles", false},
        {"items", J::array({
            {{"id", "n-explorer"}, {"kind", "command"}, {"label", "Explorer"}, {"target", "explorer"}, {"iconPath", ""}},
            {{"id", "n-sep-1"}, {"kind", "separator"}, {"label", ""}, {"target", ""}, {"iconPath", ""}},
            {{"id", "n-clock"}, {"kind", "module"}, {"label", "Clock"}, {"target", "clock"}, {"iconPath", ""}},
            {{"id", "n-cpu"}, {"kind", "module"}, {"label", "CPU"}, {"target", "cpu"}, {"iconPath", ""}},
            {{"id", "n-ram"}, {"kind", "module"}, {"label", "RAM"}, {"target", "ram"}, {"iconPath", ""}},
            {{"id", "n-recycle"}, {"kind", "module"}, {"label", "Recycle Bin"}, {"target", "recycleBin"}, {"iconPath", ""}},
            {{"id", "n-sep-2"}, {"kind", "separator"}, {"label", ""}, {"target", ""}, {"iconPath", ""}},
            {{"id", "n-settings"}, {"kind", "command"}, {"label", "Nexus Settings"}, {"target", "nexus_settings"}, {"iconPath", ""}},
        })}};
}

inline bool hasControlSettingsItem(const J &items) {
    if (!items.is_array())
        return false;
    for (const auto &it : items) {
        if (jstr(it, "kind") == "command" && jstr(it, "target") == "nexus_settings")
            return true;
    }
    return false;
}

inline J defaultModules() {
    return J{
        {"clock", {{"enabled", true}, {"style", "digital"}, {"seconds", false}, {"hour12", false}, {"disableAnim", false}}},
        {"cpu", {{"enabled", true}, {"style", "gauge"}, {"disableAnim", false}}},
        {"ram", {{"enabled", true}, {"style", "gauge"}, {"disableAnim", false}}},
        {"net", {{"enabled", true}, {"style", "histogram"}, {"disableAnim", false}}},
        {"disk", {{"enabled", true}, {"style", "gauge"}, {"disableAnim", false}}},
        {"battery", {{"enabled", true}, {"style", "gauge"}, {"disableAnim", false}}},
        {"recycleBin", {{"enabled", true}, {"style", "badge"}, {"disableAnim", false}}},
        {"calendar", {{"enabled", true}, {"style", "flip"}, {"disableAnim", false}}},
        {"weather", {{"enabled", false}, {"style", "badge"}, {"label", ""}, {"temp", "--"}, {"disableAnim", false}}},
    };
}

inline J defaultConfig() {
    return J{
        {"enabled", false},
        {"activeDockId", "nexus-main"},
        {"themePreset", "nexus_dark_glass"},
        {"hotkey", "Ctrl+Shift+Space"},
        {"modules", defaultModules()},
        {"sounds", {{"enabled", false}, {"volume", 45}, {"onHover", false}, {"onLaunch", true}, {"onAttention", true}, {"onDelete", true}}},
        {"alarms", J::array()},
        {"docks", J::array({defaultDock()})},
    };
}

// Smooth cosine magnification curve inspired by Winstep Nexus.
inline float magnifyFactor(float distanceSlots, int range, float maxScale) {
    float r = static_cast<float>(std::clamp(range, 1, 5));
    float peak = std::clamp(maxScale, 1.0f, 2.2f);
    float d = std::fabs(distanceSlots);
    if (d >= r)
        return 1.0f;
    float t = 0.5f * (1.0f + std::cos(static_cast<float>(Pi) * d / r));
    return 1.0f + (peak - 1.0f) * t;
}

struct IconPose {
    float scaleX = 1.0f;
    float scaleY = 1.0f;
    float offsetY = 0.0f;
    float rotationDeg = 0.0f;
    float glowAlpha = 0.0f;
};

// Computes instantaneous pose for hover animations.
inline IconPose hoverTransform(const string &effect, float progress, float phaseSec, float distanceSlots, int range, float maxScale) {
    IconPose pose;
    float p = std::clamp(progress, 0.0f, 1.0f);
    if (effect == "none" || p <= 0.001f)
        return pose;
    if (effect == "magnify") {
        float s = 1.0f + (magnifyFactor(distanceSlots, range, maxScale) - 1.0f) * p;
        pose.scaleX = pose.scaleY = s;
        pose.glowAlpha = (s - 1.0f) / std::max(0.1f, maxScale - 1.0f) * 0.45f;
        return pose;
    }
    if (effect == "fluidWave") {
        float base = magnifyFactor(distanceSlots, range, maxScale);
        float wave = 0.04f * std::sin(phaseSec * 7.0f - distanceSlots * 1.1f) * p;
        pose.scaleX = pose.scaleY = 1.0f + (base - 1.0f) * p + wave;
        pose.offsetY = -std::fabs(wave) * 18.0f - (base - 1.0f) * p * 6.0f;
        pose.glowAlpha = 0.25f * p;
        return pose;
    }
    if (std::fabs(distanceSlots) > 0.55f)
        return pose;
    if (effect == "bounce") {
        float b = std::fabs(std::sin(phaseSec * 6.5f)) * p;
        pose.offsetY = -12.0f * b;
        pose.scaleX = 1.0f + 0.06f * p;
        pose.scaleY = 1.0f + 0.06f * p;
    } else if (effect == "swing") {
        pose.rotationDeg = std::sin(phaseSec * 8.0f) * 12.0f * p;
        pose.scaleX = pose.scaleY = 1.0f + 0.08f * p;
    } else if (effect == "glow") {
        pose.glowAlpha = 0.65f * p;
        pose.scaleX = pose.scaleY = 1.0f + 0.07f * p;
    } else if (effect == "rock") {
        pose.rotationDeg = std::sin(phaseSec * 5.2f) * 7.5f * p;
        pose.offsetY = -4.0f * p;
    } else if (effect == "squish") {
        float s = std::sin(phaseSec * 7.5f) * 0.12f * p;
        pose.scaleX = 1.0f + 0.10f * p + s;
        pose.scaleY = 1.0f + 0.10f * p - s;
    }
    return pose;
}

inline IconPose launchTransform(const string &effect, float progress) {
    IconPose pose;
    float p = std::clamp(progress, 0.0f, 1.0f);
    if (effect == "none" || p <= 0.0f || p >= 1.0f)
        return pose;
    float decay = 1.0f - p;
    if (effect == "bounce") {
        pose.offsetY = -std::fabs(std::sin(p * static_cast<float>(Pi) * 3.0f)) * 18.0f * decay;
    } else if (effect == "pulse") {
        float s = 1.0f + 0.28f * std::sin(p * static_cast<float>(Pi)) * decay;
        pose.scaleX = pose.scaleY = s;
        pose.glowAlpha = 0.6f * decay;
    } else if (effect == "spin") {
        pose.rotationDeg = p * 360.0f;
    } else if (effect == "flash") {
        pose.glowAlpha = std::fabs(std::sin(p * static_cast<float>(Pi) * 4.0f)) * 0.85f * decay;
    }
    return pose;
}

inline bool alarmDue(const J &alarm, int year, int month, int day, int weekday0Sun, int hour, int minute, const string &lastKey) {
    if (!jflag(alarm, "enabled", true))
        return false;
    if (jnum(alarm, "hour", -1, 0, 23) != hour || jnum(alarm, "minute", -1, 0, 59) != minute)
        return false;
    string key = std::to_string(year) + "-" + std::to_string(month) + "-" + std::to_string(day) + " " +
                 std::to_string(hour) + ":" + std::to_string(minute);
    if (key == lastKey)
        return false;
    string rep = jstr(alarm, "repeat", "daily");
    if (rep == "weekdays")
        return weekday0Sun >= 1 && weekday0Sun <= 5;
    if (rep == "weekly")
        return jnum(alarm, "weekday", 0, 0, 6) == weekday0Sun;
    return true;
}

inline bool wantsMetric(const J &config, const string &metric) {
    if (!jflag(config, "enabled", false))
        return false;
    const auto it = config.find("docks");
    if (it == config.end() || !it->is_array())
        return false;
    for (const auto &d : *it) {
        if (!jflag(d, "enabled", true))
            continue;
        auto itemsIt = d.find("items");
        if (itemsIt == d.end() || !itemsIt->is_array())
            continue;
        for (const auto &item : *itemsIt) {
            if (jstr(item, "kind") == "module" && jstr(item, "target") == metric)
                return true;
        }
    }
    return false;
}

} // namespace ouzen::nexus
