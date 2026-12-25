using System.Text.Json.Nodes;

namespace Ouzen;

internal sealed record NexusThemePreset(
    string Id,
    string NameEn,
    string NameAr,
    string Bg,
    string Accent,
    string Text,
    string Style,
    int Opacity,
    int Radius,
    bool Blur,
    bool Reflections);

internal sealed record NexusCommandDef(
    string Id,
    string NameEn,
    string NameAr,
    string CategoryEn,
    string CategoryAr,
    string Glyph);

internal sealed record NexusModuleDef(
    string Id,
    string NameEn,
    string NameAr,
    string DescEn,
    string DescAr,
    string Glyph,
    string[] Styles,
    string DefaultStyle);

internal sealed record NexusOption(string Id, string NameEn, string NameAr);

internal static class NexusDockLogic
{
    public const int MaxDocks = 6;
    public const int MaxItems = 64;
    public const int MaxChildren = 24;
    public const int MaxAlarms = 16;

    public static readonly NexusThemePreset[] Themes =
    [
        new("nexus_dark_glass", "Nexus Dark Glass", "زجاج نيكسوس الداكن", "#101722", "#5CC8FF", "#F2F6FC", "glass3d", 78, 22, true, true),
        new("ouzen_lime_neon", "Ouzen Lime Neon", "أوزن لايم نيون", "#151819", "#E8FF39", "#F5F6F1", "neonEdge", 88, 20, true, true),
        new("aero_crystal", "Aero Crystal", "كريستال آيرو", "#1B2A3D", "#66D9FF", "#FFFFFF", "glass3d", 68, 18, true, true),
        new("macos_frosted", "macOS Frosted", "فروست ماك", "#F0F2F7", "#007AFF", "#141820", "pill", 72, 26, true, true),
        new("obsidian_metal", "Obsidian Metal", "معدن أوبسيديان", "#0E1014", "#A0AEC0", "#EDF2F7", "shelf", 92, 12, false, true),
        new("cyber_prism", "Cyber Prism", "منشور سايبر", "#1D1330", "#FF5EDB", "#FFF5FD", "neonEdge", 80, 20, true, true),
        new("carbon_flat", "Carbon Flat", "كربون مسطّح", "#1D2024", "#38BDF8", "#F1F5F9", "flat", 94, 14, false, false),
        new("aurora_glow", "Aurora Glow", "وهج الشفق", "#0F2027", "#34D399", "#ECFDF5", "glass3d", 76, 22, true, true),
        new("transparent_minimal", "Transparent Minimal", "شفاف بسيط", "#101216", "#E2E8F0", "#FFFFFF", "transparent", 28, 18, false, true),
        new("light_frost", "Light Frost", "صقيع فاتح", "#FFFFFF", "#2563EB", "#0F172A", "pill", 82, 24, true, true),
    ];

    public static readonly NexusCommandDef[] Commands =
    [
        new("lock", "Lock Screen", "قفل الشاشة", "System", "النظام", "\uE72E"),
        new("sleep", "Sleep PC", "وضع السكون", "System", "النظام", "\uE708"),
        new("empty_recycle", "Empty Recycle Bin", "إفراغ سلة المحذوفات", "System", "النظام", "\uE74D"),
        new("monitor_off", "Turn Off Monitor", "إطفاء الشاشة", "System", "النظام", "\uE7F4"),
        new("show_desktop", "Show Desktop", "إظهار سطح المكتب", "Windows", "ويندوز", "\uE770"),
        new("task_manager", "Task Manager", "مدير المهام", "Windows", "ويندوز", "\uE9D9"),
        new("win_settings", "Windows Settings", "إعدادات ويندوز", "Windows", "ويندوز", "\uE713"),
        new("control_panel", "Control Panel", "لوحة التحكم", "Windows", "ويندوز", "\uE90F"),
        new("screenshot", "Snip / Screenshot", "لقطة شاشة", "Tools", "أدوات", "\uE722"),
        new("explorer", "File Explorer", "مستكشف الملفات", "Windows", "ويندوز", "\uE8B7"),
        new("vol_mute", "Mute Audio", "كتم الصوت", "Media", "الوسائط", "\uE74F"),
        new("vol_up", "Volume Up", "رفع الصوت", "Media", "الوسائط", "\uE995"),
        new("vol_down", "Volume Down", "خفض الصوت", "Media", "الوسائط", "\uE993"),
        new("media_play", "Play / Pause", "تشغيل / إيقاف", "Media", "الوسائط", "\uE768"),
        new("media_next", "Next Track", "المقطع التالي", "Media", "الوسائط", "\uE893"),
        new("media_prev", "Previous Track", "المقطع السابق", "Media", "الوسائط", "\uE892"),
        new("open_ouzen", "Open Ouzen Desktop", "فتح Ouzen Desktop", "Ouzen", "أوزن", "\uE80F"),
        new("nexus_settings", "Nexus Dock Settings", "إعدادات نيكسوس دوك", "Ouzen", "أوزن", "\uE90E"),
    ];

    public static readonly NexusModuleDef[] Modules =
    [
        new("clock", "Atomic Clock", "الساعة الحية", "Live digital or analog clock with optional seconds and 12/24h.", "ساعة رقمية أو تناظرية حية مع خيار الثواني ونظام ١٢/٢٤ ساعة.", "\uE823", ["digital", "analog"], "digital"),
        new("cpu", "CPU Meter", "مؤشر المعالج", "Real-time processor load gauge or live history graph.", "مقياس أو مخطط حي لاستهلاك المعالج.", "\uE950", ["gauge", "histogram"], "gauge"),
        new("ram", "RAM Meter", "مؤشر الذاكرة", "Real-time system memory utilization module.", "وحدة قياس استهلاك الذاكرة العشوائية مباشرة.", "\uE964", ["gauge", "histogram"], "gauge"),
        new("net", "Network Meter", "مؤشر الشبكة", "Live upload and download bandwidth graph.", "مخطط حي لسرعة التنزيل والرفع عبر الشبكة.", "\uE839", ["histogram", "gauge"], "histogram"),
        new("disk", "Disk Activity", "نشاط القرص", "Drive utilization and read/write activity gauge.", "مؤشر نشاط وسرعة القرص الصلب.", "\uEDA2", ["gauge", "histogram"], "gauge"),
        new("battery", "Battery Meter", "مؤشر البطارية", "Live charge percentage and power state indicator.", "عرض نسبة الشحن وحالة الطاقة مباشرة.", "\uE83F", ["gauge", "badge"], "gauge"),
        new("recycleBin", "Recycle Bin", "سلة المحذوفات", "Live item count badge with quick empty and open actions.", "شارة حية لعدد العناصر مع فتح وإفراغ سريع.", "\uE74D", ["badge", "gauge"], "badge"),
        new("calendar", "Calendar Flip", "التقويم", "Flip-style day and weekday badge on the dock.", "أيقونة تقويم أنيقة تعرض اليوم والتاريخ.", "\uE787", ["flip", "badge"], "flip"),
        new("weather", "Weather Tile", "الطقس", "Local weather indicator tile (manual or cached display).", "بطاقة حالة الطقس المحلية داخل الشريط.", "\uE753", ["badge", "gauge"], "badge"),
    ];

    public static readonly NexusOption[] Edges =
    [
        new("bottom", "Bottom", "الأسفل"),
        new("top", "Top", "الأعلى"),
        new("left", "Left", "اليسار"),
        new("right", "Right", "اليمين"),
    ];

    public static readonly NexusOption[] Alignments =
    [
        new("start", "Start", "البداية"),
        new("center", "Center", "المنتصف"),
        new("end", "End", "النهاية"),
    ];

    public static readonly NexusOption[] ZOrders =
    [
        new("alwaysOnTop", "Always on Top", "فوق النوافذ دائماً"),
        new("normal", "Normal", "عادي"),
        new("desktopOnly", "Desktop Only", "سطح المكتب فقط"),
    ];

    public static readonly NexusOption[] SpaceModes =
    [
        new("overlay", "Floating Overlay", "عائم فوق النوافذ"),
        new("reserveSpace", "Reserve Screen Space", "حجز مساحة من الشاشة"),
        new("dodgeWindows", "Dodge Active Windows", "الاختفاء عند اقتراب النوافذ"),
        new("autoHide", "Auto-Hide (Edge Bump)", "إخفاء تلقائي (الظهور عند الحافة)"),
    ];

    public static readonly NexusOption[] BackgroundStyles =
    [
        new("glass3d", "3D Glass", "زجاج ثلاثي الأبعاد"),
        new("neonEdge", "Neon Edge", "حافة نيون"),
        new("pill", "Rounded Pill", "كبسولة ناعمة"),
        new("shelf", "Metal Shelf", "رف معدني"),
        new("flat", "Flat Solid", "مسطّح صلب"),
        new("transparent", "Transparent", "شفاف"),
    ];

    public static readonly NexusOption[] LabelModes =
    [
        new("hover", "On Hover", "عند التحويم"),
        new("always", "Always Visible", "ظاهرة دائماً"),
        new("hidden", "Hidden", "مخفية"),
    ];

    public static readonly NexusOption[] LabelPositions =
    [
        new("above", "Above Icons", "فوق الأيقونات"),
        new("below", "Below Icons", "أسفل الأيقونات"),
    ];

    public static readonly NexusOption[] IndicatorStyles =
    [
        new("neonBar", "Neon Bar", "شريط نيون"),
        new("glowDot", "Glow Dot", "نقطة مضيئة"),
        new("ring", "Outer Ring", "حلقة خارجية"),
        new("none", "None", "بدون"),
    ];

    public static readonly NexusOption[] HoverEffects =
    [
        new("magnify", "Magnify (Parabolic)", "تكبير انسيابي"),
        new("fluidWave", "Fluid Wave", "موجة سائلة"),
        new("bounce", "Bounce", "قفز خفيف"),
        new("swing", "Swing", "تأرجح"),
        new("glow", "Aura Glow", "توهّج"),
        new("rock", "Rock", "تمايل"),
        new("squish", "Squish", "انضغاط مرن"),
        new("none", "None", "بدون"),
    ];

    public static readonly NexusOption[] LaunchEffects =
    [
        new("bounce", "Bounce", "ارتداد"),
        new("pulse", "Pulse", "نبض"),
        new("spin", "Spin", "دوران"),
        new("flash", "Flash", "وميض"),
        new("none", "None", "بدون"),
    ];

    public static readonly NexusOption[] AttentionEffects =
    [
        new("bounce", "Bounce", "ارتداد"),
        new("glow", "Glow", "توهّج"),
        new("rock", "Rock", "تمايل"),
        new("none", "None", "بدون"),
    ];

    public static readonly NexusOption[] DeleteEffects =
    [
        new("poof", "Poof Cloud", "تلاشي دخاني"),
        new("shrink", "Shrink", "تصغير"),
        new("fade", "Fade Out", "تلاشي تدريجي"),
        new("none", "None", "بدون"),
    ];

    public static readonly NexusOption[] AnimationSpeeds =
    [
        new("fast", "Fast", "سريع"),
        new("normal", "Normal", "متوازن"),
        new("smooth", "Smooth", "ناعم"),
    ];

    public static readonly NexusOption[] RepeatModes =
    [
        new("once", "Once", "مرة واحدة"),
        new("daily", "Daily", "يومياً"),
        new("weekdays", "Weekdays", "أيام العمل"),
        new("weekly", "Weekly", "أسبوعياً"),
    ];

    public static readonly string[] Hotkeys =
    [
        "Ctrl+Shift+Space",
        "Ctrl+Alt+N",
        "Ctrl+Shift+D",
        "Ctrl+Alt+F12",
        "Ctrl+Shift+F11",
        "Off",
    ];

    public static readonly string[] ItemKinds =
        ["app", "url", "command", "module", "subdock", "gridstack", "launchpad", "separator"];

    static readonly HashSet<string> ValidCommandIds = Commands.Select(c => c.Id).ToHashSet(StringComparer.Ordinal);
    static readonly HashSet<string> ValidModuleIds = Modules.Select(m => m.Id).ToHashSet(StringComparer.Ordinal);
    static readonly HashSet<string> ValidThemes = Themes.Select(t => t.Id).Append("custom").ToHashSet(StringComparer.Ordinal);
    static readonly HashSet<string> ValidKinds = ItemKinds.ToHashSet(StringComparer.Ordinal);
    static readonly HashSet<string> ValidEdges = Edges.Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
    static readonly HashSet<string> ValidAligns = Alignments.Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
    static readonly HashSet<string> ValidZOrders = ZOrders.Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
    static readonly HashSet<string> ValidSpaceModes = SpaceModes.Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
    static readonly HashSet<string> ValidBgStyles = BackgroundStyles.Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
    static readonly HashSet<string> ValidLabelModes = LabelModes.Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
    static readonly HashSet<string> ValidLabelPositions = LabelPositions.Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
    static readonly HashSet<string> ValidIndicators = IndicatorStyles.Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
    static readonly HashSet<string> ValidHovers = HoverEffects.Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
    static readonly HashSet<string> ValidLaunches = LaunchEffects.Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
    static readonly HashSet<string> ValidAttentions = AttentionEffects.Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
    static readonly HashSet<string> ValidDeletes = DeleteEffects.Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
    static readonly HashSet<string> ValidSpeeds = AnimationSpeeds.Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
    static readonly HashSet<string> ValidRepeats = RepeatModes.Select(x => x.Id).ToHashSet(StringComparer.Ordinal);

    public static NexusThemePreset ThemeById(string id) =>
        Themes.FirstOrDefault(t => t.Id == id) ?? Themes[0];

    public static NexusCommandDef? CommandById(string id) =>
        Commands.FirstOrDefault(c => c.Id == id);

    public static NexusModuleDef? ModuleById(string id) =>
        Modules.FirstOrDefault(m => m.Id == id);

    public static JsonObject DefaultModules() => new()
    {
        ["clock"] = new JsonObject { ["enabled"] = true, ["style"] = "digital", ["seconds"] = false, ["hour12"] = false, ["disableAnim"] = false },
        ["cpu"] = new JsonObject { ["enabled"] = true, ["style"] = "gauge", ["disableAnim"] = false },
        ["ram"] = new JsonObject { ["enabled"] = true, ["style"] = "gauge", ["disableAnim"] = false },
        ["net"] = new JsonObject { ["enabled"] = true, ["style"] = "histogram", ["disableAnim"] = false },
        ["disk"] = new JsonObject { ["enabled"] = true, ["style"] = "gauge", ["disableAnim"] = false },
        ["battery"] = new JsonObject { ["enabled"] = true, ["style"] = "gauge", ["disableAnim"] = false },
        ["recycleBin"] = new JsonObject { ["enabled"] = true, ["style"] = "badge", ["disableAnim"] = false },
        ["calendar"] = new JsonObject { ["enabled"] = true, ["style"] = "flip", ["disableAnim"] = false },
        ["weather"] = new JsonObject { ["enabled"] = false, ["style"] = "badge", ["label"] = "", ["temp"] = "--", ["disableAnim"] = false },
    };

    public static JsonObject NewItem(string kind, string label, string target = "", string iconPath = "")
    {
        var obj = new JsonObject
        {
            ["id"] = "ni-" + Guid.NewGuid().ToString("N")[..10],
            ["kind"] = kind,
            ["label"] = label,
            ["target"] = target,
            ["iconPath"] = iconPath,
        };
        if (kind is "subdock" or "launchpad")
            obj["children"] = new JsonArray();
        return obj;
    }

    public static JsonObject DefaultDock(string id = "nexus-main", string name = "Nexus Dock") => new()
    {
        ["id"] = id,
        ["name"] = name,
        ["enabled"] = true,
        ["screen"] = "",
        ["edge"] = "bottom",
        ["alignment"] = "center",
        ["edgeOffset"] = 12,
        ["zOrder"] = "alwaysOnTop",
        ["spaceMode"] = "overlay",
        ["autoHideDelayMs"] = 650,
        ["edgeBumpReveal"] = true,
        ["respectTaskbar"] = true,
        ["theme"] = "nexus_dark_glass",
        ["lockTheme"] = false,
        ["iconSize"] = 52,
        ["iconSpacing"] = 10,
        ["backgroundStyle"] = "glass3d",
        ["backgroundColor"] = "#101722",
        ["accentColor"] = "#5CC8FF",
        ["textColor"] = "#F2F6FC",
        ["opacity"] = 82,
        ["blurBehind"] = true,
        ["cornerRadius"] = 22,
        ["reflections"] = true,
        ["reflectionOpacity"] = 38,
        ["reflectionHeight"] = 42,
        ["labelMode"] = "hover",
        ["labelPosition"] = "above",
        ["fontSize"] = 12,
        ["runningIndicatorStyle"] = "neonBar",
        ["tintBackground"] = false,
        ["colorizeHue"] = 0,
        ["hoverEffect"] = "magnify",
        ["magnifyScale"] = 155,
        ["magnifyRange"] = 3,
        ["launchEffect"] = "bounce",
        ["attentionEffect"] = "bounce",
        ["deleteEffect"] = "poof",
        ["fluidRipple"] = true,
        ["animationSpeed"] = "normal",
        ["showRunningApps"] = true,
        ["groupRunningWindows"] = true,
        ["separateRunningApps"] = true,
        ["minimizeToDock"] = false,
        ["showSystemTrayIndicator"] = false,
        ["showControlIcon"] = true,
        ["autoHideOnlyWhenFocused"] = true,
        ["openFoldersAsMenus"] = true,
        ["confirmDelete"] = true,
        ["dragAndDropEnabled"] = true,
        ["lockIcons"] = false,
        ["singleInstanceLaunch"] = true,
        ["hoverTooltipDelayMs"] = 120,
        ["showWindowPreviews"] = true,
        ["keyboardNavigation"] = true,
        ["multiMonitorProfiles"] = false,
        ["items"] = new JsonArray
        {
            new JsonObject { ["id"] = "n-explorer", ["kind"] = "command", ["label"] = "Explorer", ["target"] = "explorer", ["iconPath"] = "" },
            new JsonObject { ["id"] = "n-sep-1", ["kind"] = "separator", ["label"] = "", ["target"] = "", ["iconPath"] = "" },
            new JsonObject { ["id"] = "n-clock", ["kind"] = "module", ["label"] = "Clock", ["target"] = "clock", ["iconPath"] = "" },
            new JsonObject { ["id"] = "n-cpu", ["kind"] = "module", ["label"] = "CPU", ["target"] = "cpu", ["iconPath"] = "" },
            new JsonObject { ["id"] = "n-ram", ["kind"] = "module", ["label"] = "RAM", ["target"] = "ram", ["iconPath"] = "" },
            new JsonObject { ["id"] = "n-recycle", ["kind"] = "module", ["label"] = "Recycle Bin", ["target"] = "recycleBin", ["iconPath"] = "" },
            new JsonObject { ["id"] = "n-sep-2", ["kind"] = "separator", ["label"] = "", ["target"] = "", ["iconPath"] = "" },
            new JsonObject { ["id"] = "n-settings", ["kind"] = "command", ["label"] = "Nexus Settings", ["target"] = "nexus_settings", ["iconPath"] = "" },
        },
    };

    public static JsonObject DefaultConfig() => new()
    {
        ["enabled"] = false,
        ["activeDockId"] = "nexus-main",
        ["themePreset"] = "nexus_dark_glass",
        ["hotkey"] = "Ctrl+Shift+Space",
        ["modules"] = DefaultModules(),
        ["sounds"] = new JsonObject
        {
            ["enabled"] = false,
            ["volume"] = 45,
            ["onHover"] = false,
            ["onLaunch"] = true,
            ["onAttention"] = true,
            ["onDelete"] = true,
        },
        ["alarms"] = new JsonArray(),
        ["docks"] = new JsonArray { DefaultDock() },
    };

    public static void ApplyThemePreset(JsonObject dock, string themeId)
    {
        var preset = ThemeById(themeId);
        dock["theme"] = preset.Id;
        dock["backgroundColor"] = preset.Bg;
        dock["accentColor"] = preset.Accent;
        dock["textColor"] = preset.Text;
        dock["backgroundStyle"] = preset.Style;
        dock["opacity"] = preset.Opacity;
        dock["cornerRadius"] = preset.Radius;
        dock["blurBehind"] = preset.Blur;
        dock["reflections"] = preset.Reflections;
    }

    public static double MagnifyFactor(double distanceSlots, int range, double maxScale)
    {
        double r = Math.Clamp(range, 1, 5);
        double peak = Math.Clamp(maxScale, 1.0, 2.2);
        double d = Math.Abs(distanceSlots);
        if (d >= r) return 1.0;
        double t = 0.5 * (1.0 + Math.Cos(Math.PI * d / r));
        return 1.0 + (peak - 1.0) * t;
    }

    static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidDataException($"Invalid Nexus Dock settings: {message}");
    }

    static string Str(JsonObject o, string key) => o[key] is JsonValue v && v.TryGetValue<string>(out var s) ? s : "";

    public static bool IsSafeText(string s, int maxLen) =>
        s.Length <= maxLen && !s.Any(c => c < 0x20 || c == 0x7F);

    public static bool IsHexColor(string hex) =>
        hex.Length == 7 && hex[0] == '#' && hex.Skip(1).All(Uri.IsHexDigit);

    public static bool IsSafeLocalPath(string p) =>
        p.Length is >= 3 and <= 32000 && IsSafeText(p, 32000) &&
        char.IsAsciiLetter(p[0]) && p[1] == ':' && (p[2] == '\\' || p[2] == '/') &&
        p.IndexOf(':', 2) < 0;

    public static bool IsSafeUrl(string u) =>
        u.Length is >= 8 and <= 2048 && IsSafeText(u, 2048) &&
        (u.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
         u.StartsWith("http://", StringComparison.OrdinalIgnoreCase));

    static void ValidateItem(JsonObject item, int depth)
    {
        Require(depth <= 1, "nesting depth exceeded");
        var kind = Str(item, "kind");
        Require(ValidKinds.Contains(kind), $"unknown item kind '{kind}'");
        Require(IsSafeText(Str(item, "id"), 64), "bad item id");
        Require(IsSafeText(Str(item, "label"), 120), "bad item label");
        var iconPath = Str(item, "iconPath");
        Require(iconPath == "" || IsSafeLocalPath(iconPath), "unsafe icon path");
        var target = Str(item, "target");
        switch (kind)
        {
            case "app":
                Require(target == "" || IsSafeLocalPath(target) || target.StartsWith(@"shell:AppsFolder\", StringComparison.Ordinal), "unsafe app target");
                break;
            case "gridstack":
                Require(target == "" || IsSafeLocalPath(target), "unsafe folder target");
                break;
            case "url":
                Require(target == "" || IsSafeUrl(target), "unsafe URL");
                break;
            case "command":
                Require(target == "" || ValidCommandIds.Contains(target), $"unknown command '{target}'");
                break;
            case "module":
                Require(target == "" || ValidModuleIds.Contains(target), $"unknown module '{target}'");
                break;
            case "subdock":
            case "launchpad":
                if (item.TryGetPropertyValue("children", out var childrenNode) && childrenNode != null)
                {
                    var children = childrenNode as JsonArray;
                    Require(children != null && children.Count <= MaxChildren, "bad sub-dock children");
                    foreach (var child in children!)
                        ValidateItem(child as JsonObject ?? throw new InvalidDataException("Invalid Nexus child item"), depth + 1);
                }
                break;
        }
    }

    static void ValidateDock(JsonObject d)
    {
        var id = Str(d, "id");
        Require(id.Length > 0 && IsSafeText(id, 64), "bad dock id");
        Require(IsSafeText(Str(d, "name"), 80), "bad dock name");
        if (d.ContainsKey("edge")) Require(ValidEdges.Contains(Str(d, "edge")), "bad edge");
        if (d.ContainsKey("theme")) Require(ValidThemes.Contains(Str(d, "theme")), "bad theme");
        if (d.ContainsKey("alignment")) Require(ValidAligns.Contains(Str(d, "alignment")), "bad alignment");
        if (d.ContainsKey("zOrder")) Require(ValidZOrders.Contains(Str(d, "zOrder")), "bad zOrder");
        if (d.ContainsKey("spaceMode")) Require(ValidSpaceModes.Contains(Str(d, "spaceMode")), "bad spaceMode");
        if (d.ContainsKey("backgroundStyle")) Require(ValidBgStyles.Contains(Str(d, "backgroundStyle")), "bad backgroundStyle");
        if (d.ContainsKey("labelMode")) Require(ValidLabelModes.Contains(Str(d, "labelMode")), "bad labelMode");
        if (d.ContainsKey("labelPosition")) Require(ValidLabelPositions.Contains(Str(d, "labelPosition")), "bad labelPosition");
        if (d.ContainsKey("runningIndicatorStyle")) Require(ValidIndicators.Contains(Str(d, "runningIndicatorStyle")), "bad runningIndicatorStyle");
        if (d.ContainsKey("hoverEffect")) Require(ValidHovers.Contains(Str(d, "hoverEffect")), "bad hoverEffect");
        if (d.ContainsKey("launchEffect")) Require(ValidLaunches.Contains(Str(d, "launchEffect")), "bad launchEffect");
        if (d.ContainsKey("attentionEffect")) Require(ValidAttentions.Contains(Str(d, "attentionEffect")), "bad attentionEffect");
        if (d.ContainsKey("deleteEffect")) Require(ValidDeletes.Contains(Str(d, "deleteEffect")), "bad deleteEffect");
        if (d.ContainsKey("animationSpeed")) Require(ValidSpeeds.Contains(Str(d, "animationSpeed")), "bad animationSpeed");
        foreach (var colorKey in new[] { "backgroundColor", "accentColor", "textColor" })
            if (d.ContainsKey(colorKey)) Require(IsHexColor(Str(d, colorKey)), $"bad color {colorKey}");
        if (d.ContainsKey("screen")) Require(IsSafeText(Str(d, "screen"), 512), "bad screen id");
        if (d.TryGetPropertyValue("items", out var itemsNode) && itemsNode != null)
        {
            var items = itemsNode as JsonArray;
            Require(items != null && items.Count <= MaxItems, "bad dock items array");
            foreach (var entry in items!)
                ValidateItem(entry as JsonObject ?? throw new InvalidDataException("Invalid Nexus dock item"), 0);
        }
    }

    static void ValidateAlarm(JsonObject a)
    {
        Require(IsSafeText(Str(a, "id"), 64) && IsSafeText(Str(a, "label"), 120), "bad alarm text");
        if (a.TryGetPropertyValue("hour", out var hNode) && hNode != null)
            Require(hNode is JsonValue hv && hv.TryGetValue<int>(out var h) && h is >= 0 and <= 23, "bad alarm hour");
        if (a.TryGetPropertyValue("minute", out var mNode) && mNode != null)
            Require(mNode is JsonValue mv && mv.TryGetValue<int>(out var m) && m is >= 0 and <= 59, "bad alarm minute");
        if (a.ContainsKey("repeat")) Require(ValidRepeats.Contains(Str(a, "repeat")), "bad alarm repeat");
        var cmd = Str(a, "command");
        Require(cmd == "" || ValidCommandIds.Contains(cmd), "bad alarm command");
    }

    public static void ValidateNexus(JsonObject nx)
    {
        if (nx.TryGetPropertyValue("docks", out var docksNode) && docksNode != null)
        {
            var docks = docksNode as JsonArray;
            Require(docks != null && docks.Count <= MaxDocks, "too many docks");
            foreach (var entry in docks!)
                ValidateDock(entry as JsonObject ?? throw new InvalidDataException("Invalid Nexus dock object"));
        }
        if (nx.TryGetPropertyValue("alarms", out var alarmsNode) && alarmsNode != null)
        {
            var alarms = alarmsNode as JsonArray;
            Require(alarms != null && alarms.Count <= MaxAlarms, "too many alarms");
            foreach (var entry in alarms!)
                ValidateAlarm(entry as JsonObject ?? throw new InvalidDataException("Invalid Nexus alarm object"));
        }
        if (nx.TryGetPropertyValue("modules", out var modNode) && modNode != null)
            Require(modNode is JsonObject, "bad modules object");
        if (nx.TryGetPropertyValue("sounds", out var sndNode) && sndNode != null)
            Require(sndNode is JsonObject, "bad sounds object");
        if (nx.ContainsKey("hotkey")) Require(IsSafeText(Str(nx, "hotkey"), 40), "bad hotkey");
        if (nx.ContainsKey("themePreset")) Require(IsSafeText(Str(nx, "themePreset"), 48), "bad themePreset");
    }

    public static JsonObject EnsureNexus(JsonObject state)
    {
        if (state["nexus"] is JsonObject existing)
        {
            if (existing["docks"] is not JsonArray docks || docks.Count == 0)
                existing["docks"] = new JsonArray { DefaultDock() };
            if (existing["modules"] is not JsonObject)
                existing["modules"] = DefaultModules();
            if (existing["alarms"] is not JsonArray)
                existing["alarms"] = new JsonArray();
            if (existing["sounds"] is not JsonObject)
                existing["sounds"] = DefaultConfig()["sounds"]!.DeepClone();
            return existing;
        }
        var created = DefaultConfig();
        state["nexus"] = created;
        return created;
    }

    public static JsonObject CloneDock(JsonObject src, string newName)
    {
        var copy = src.DeepClone().AsObject();
        copy["id"] = "nexus-" + Guid.NewGuid().ToString("N")[..8];
        copy["name"] = newName;
        if (copy["items"] is JsonArray items)
        {
            foreach (var entry in items)
            {
                if (entry is JsonObject item)
                    item["id"] = "ni-" + Guid.NewGuid().ToString("N")[..10];
            }
        }
        return copy;
    }
}
