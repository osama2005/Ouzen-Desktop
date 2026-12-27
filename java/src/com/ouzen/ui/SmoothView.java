package com.ouzen.ui;

import javax.swing.*;
import javax.swing.border.EmptyBorder;
import java.awt.*;
import java.awt.geom.RoundRectangle2D;
import java.util.*;
import java.util.List;
import java.util.function.Consumer;

/**
 * Native Smooth v0.6.0 control panel & full config.toml editor inside Ouzen Desktop.
 *
 * Intentionally contains NO button that launches Smooth's external window or wizard:
 * Ouzen manages the master ON/OFF toggle, safe mode (--try), and every setting,
 * saving atomically with `general.welcomed = true` and silently reloading Smooth.
 */
public final class SmoothView extends JPanel {
    private static final String[] ISLAND_KEYS = {
            "memory", "cpu", "disk", "network", "ai",
            "github", "screen-time", "wallpaper", "tray", "show-desktop"
    };

    private final Theme theme;
    private final Consumer<Map<String, Object>> onStateUpdate;
    private final Consumer<String> onToast;

    private Map<String, Object> smoothStatus = MiniJson.obj();
    private Map<String, Object> config = defaultConfig();
    private boolean safeMode = true;
    private boolean startupEnabled = false;
    private String activeCat = "general";

    private final JLabel statusBadgeHost = new JLabel();
    private final GlassComponents.NeonToggleSwitch masterToggle;
    private final GlassComponents.NeonToggleSwitch safeToggle;
    private final GlassComponents.NeonToggleSwitch startupToggle;
    private final JPanel previewBar;
    private final GlassComponents.SegmentedControl catSeg;
    private final JPanel formContainer = new GlassComponents.ScrollablePanel(new GridBagLayout());
    private int formRow = 0;
    private final GlassComponents.LiquidGlassButton saveBtn;
    private final GlassComponents.LiquidGlassButton syncAccentBtn;
    private final GlassComponents.LiquidGlassButton restoreBtn;
    private final GlassComponents.LiquidGlassButton reloadBtn;
    private final JLabel titleLbl;
    private final JLabel subLbl;
    private final JLabel masterLbl;
    private final JLabel safeLbl;
    private final JLabel startLbl;

    private boolean suppressToggleCallbacks = false;

    public SmoothView(Theme theme, Consumer<Map<String, Object>> onStateUpdate, Consumer<String> onToast) {
        this.theme = theme;
        this.onStateUpdate = onStateUpdate;
        this.onToast = onToast;
        this.previewBar = new BarPreviewPanel();
        setOpaque(false);
        setLayout(new BorderLayout(0, 12));
        setBorder(new EmptyBorder(6, 20, 16, 20));

        // Top master control card (2 clean rows to fit 1008px cleanly)
        GlassComponents.GlassCard headerCard = new GlassComponents.GlassCard(theme, 16);
        headerCard.setLayout(new BorderLayout(0, 8));
        headerCard.setBorder(new EmptyBorder(12, 16, 12, 16));
        headerCard.setAlignmentX(Component.LEFT_ALIGNMENT);

        titleLbl = GlassComponents.label(theme, "", 19f, true, theme.textPrimary());
        subLbl = GlassComponents.label(theme, "", 12f, false, theme.textSecondary());

        JPanel topRow = new JPanel(new BorderLayout(12, 0));
        topRow.setOpaque(false);
        topRow.add(titleLbl, BorderLayout.LINE_START);
        topRow.add(statusBadgeHost, BorderLayout.LINE_END);

        JPanel toggles = new JPanel(new FlowLayout(FlowLayout.TRAILING, 12, 0));
        toggles.setOpaque(false);

        masterToggle = new GlassComponents.NeonToggleSwitch(theme, false, on -> {
            if (suppressToggleCallbacks) return;
            runAsyncToggle(on);
        });
        safeToggle = new GlassComponents.NeonToggleSwitch(theme, true, on -> {
            if (suppressToggleCallbacks) return;
            safeMode = on;
            Map<String, Object> r = NativeBridge.call(MiniJson.obj("type", "smoothSetSafeMode", "safeMode", on));
            if (MiniJson.bool(r, "ok", false) && MiniJson.getObj(r, "data") != null) {
                onStateUpdate.accept(MiniJson.getObj(r, "data"));
            }
        });
        startupToggle = new GlassComponents.NeonToggleSwitch(theme, false, on -> {
            if (suppressToggleCallbacks) return;
            startupEnabled = on;
            Map<String, Object> r = NativeBridge.call(MiniJson.obj("type", "smoothSetStartup", "enabled", on));
            if (MiniJson.bool(r, "ok", false) && MiniJson.getObj(r, "data") != null) {
                onStateUpdate.accept(MiniJson.getObj(r, "data"));
            }
        });

        masterLbl = GlassComponents.label(theme, "", 12.5f, true, theme.textPrimary());
        safeLbl = GlassComponents.label(theme, "", 12f, false, theme.textSecondary());
        startLbl = GlassComponents.label(theme, "", 12f, false, theme.textSecondary());

        toggles.add(pair(safeLbl, safeToggle));
        toggles.add(pair(startLbl, startupToggle));
        toggles.add(pair(masterLbl, masterToggle));

        JPanel bottomHdrRow = new JPanel(new BorderLayout(10, 0));
        bottomHdrRow.setOpaque(false);
        bottomHdrRow.add(subLbl, BorderLayout.CENTER);
        bottomHdrRow.add(toggles, BorderLayout.LINE_END);

        headerCard.add(topRow, BorderLayout.NORTH);
        headerCard.add(bottomHdrRow, BorderLayout.SOUTH);

        // Live miniature Smooth bar preview + category tabs
        JPanel topStack = new JPanel();
        topStack.setOpaque(false);
        topStack.setLayout(new BoxLayout(topStack, BoxLayout.Y_AXIS));
        headerCard.setAlignmentX(Component.LEFT_ALIGNMENT);
        previewBar.setAlignmentX(Component.LEFT_ALIGNMENT);
        topStack.add(headerCard);
        topStack.add(Box.createVerticalStrut(10));
        topStack.add(previewBar);
        topStack.add(Box.createVerticalStrut(10));

        catSeg = new GlassComponents.SegmentedControl(
                theme,
                new String[]{"general", "look", "bar", "home"},
                new String[]{"General", "Look", "Bar", "Home"},
                cat -> {
                    activeCat = cat;
                    rebuildCategoryForm();
                }
        );
        JPanel segWrap = new JPanel(new FlowLayout(FlowLayout.LEADING, 0, 0));
        segWrap.setOpaque(false);
        segWrap.setAlignmentX(Component.LEFT_ALIGNMENT);
        segWrap.add(catSeg);
        topStack.add(segWrap);
        add(topStack, BorderLayout.NORTH);

        // Scrollable native settings form
        GlassComponents.GlassCard formCard = new GlassComponents.GlassCard(theme, 16);
        formCard.setLayout(new BorderLayout());
        formCard.setBorder(new EmptyBorder(14, 18, 14, 18));
        formCard.add(GlassComponents.wrapScroll(theme, formContainer), BorderLayout.CENTER);
        add(formCard, BorderLayout.CENTER);

        // Footer action bar
        JPanel footer = new JPanel(new BorderLayout(10, 0));
        footer.setOpaque(false);
        reloadBtn = new GlassComponents.LiquidGlassButton(theme, "", GlassComponents.LiquidGlassButton.Style.GLASS);
        reloadBtn.addActionListener(e -> loadConfigFromHost());
        syncAccentBtn = new GlassComponents.LiquidGlassButton(theme, "", GlassComponents.LiquidGlassButton.Style.GLASS);
        syncAccentBtn.addActionListener(e -> {
            section("look").put("accent", theme.accentHex);
            previewBar.repaint();
            rebuildCategoryForm();
            onToast.accept(I18n.t(theme.arabic, "تمت مزامنة لون أوزن: " + theme.accentHex, "Synced Ouzen accent: " + theme.accentHex));
        });
        restoreBtn = new GlassComponents.LiquidGlassButton(theme, "", GlassComponents.LiquidGlassButton.Style.DANGER);
        restoreBtn.addActionListener(e -> new SwingWorker<Void, Void>() {
            @Override protected Void doInBackground() {
                NativeBridge.call("smoothRestore");
                return null;
            }
        }.execute());
        saveBtn = new GlassComponents.LiquidGlassButton(theme, "", GlassComponents.LiquidGlassButton.Style.PRIMARY);
        saveBtn.addActionListener(e -> saveAndApplyAsync());

        JPanel leftBtns = new JPanel(new FlowLayout(FlowLayout.LEADING, 8, 0));
        leftBtns.setOpaque(false);
        leftBtns.add(reloadBtn);
        leftBtns.add(syncAccentBtn);
        leftBtns.add(restoreBtn);

        footer.add(leftBtns, BorderLayout.LINE_START);
        footer.add(saveBtn, BorderLayout.LINE_END);
        add(footer, BorderLayout.SOUTH);

        rebuildAll();
    }

    public void hydrate(Map<String, Object> data) {
        Map<String, Object> st = MiniJson.getObj(data, "state");
        if (st != null) {
            safeMode = MiniJson.bool(st, "smoothSafeMode", true);
            startupEnabled = MiniJson.bool(st, "smoothStartup", false);
        }
        Map<String, Object> sm = MiniJson.getObj(data, "smooth");
        if (sm != null) smoothStatus = sm;
        rebuildAll();
    }

    public void updateStatus(Map<String, Object> sm) {
        if (sm != null) {
            this.smoothStatus = sm;
            updateHeaderState();
        }
    }

    public void loadConfigFromHost() {
        new SwingWorker<Map<String, Object>, Void>() {
            @Override protected Map<String, Object> doInBackground() {
                return NativeBridge.call("smoothGetConfig");
            }
            @Override protected void done() {
                try {
                    Map<String, Object> r = get();
                    if (MiniJson.bool(r, "ok", false)) {
                        Map<String, Object> d = MiniJson.getObj(r, "data");
                        if (d != null) {
                            config = deepCopyMap(d);
                            previewBar.repaint();
                            rebuildCategoryForm();
                        }
                    }
                } catch (Exception ignored) {}
            }
        }.execute();
    }

    /** Used by CI verification harness to test saving settings end-to-end. */
    public Map<String, Object> saveConfigBlockingForCheck() {
        return NativeBridge.call(MiniJson.obj("type", "smoothSaveConfig", "config", config));
    }

    public void setCategory(String cat) {
        this.activeCat = cat;
        catSeg.setSelectedId(cat);
        rebuildCategoryForm();
    }

    public void refreshTheme() {
        rebuildAll();
    }

    private void runAsyncToggle(boolean enable) {
        masterToggle.setEnabled(false);
        new SwingWorker<Map<String, Object>, Void>() {
            @Override protected Map<String, Object> doInBackground() {
                return NativeBridge.call(MiniJson.obj(
                        "type", "smoothSetEnabled",
                        "enabled", enable,
                        "safeMode", safeMode
                ));
            }
            @Override protected void done() {
                masterToggle.setEnabled(true);
                try {
                    Map<String, Object> r = get();
                    if (MiniJson.bool(r, "ok", false) && MiniJson.getObj(r, "data") != null) {
                        smoothStatus = MiniJson.getObj(r, "data");
                    }
                } catch (Exception ignored) {}
                updateHeaderState();
            }
        }.execute();
    }

    private void saveAndApplyAsync() {
        saveBtn.setEnabled(false);
        saveBtn.setText(I18n.t(theme.arabic, "جارٍ الحفظ...", "Saving..."));
        Map<String, Object> snapshot = deepCopyMap(config);
        new SwingWorker<Map<String, Object>, Void>() {
            @Override protected Map<String, Object> doInBackground() {
                return NativeBridge.call(MiniJson.obj("type", "smoothSaveConfig", "config", snapshot));
            }
            @Override protected void done() {
                saveBtn.setEnabled(true);
                saveBtn.setText(I18n.t(theme.arabic, "حفظ وتطبيق بصمت", "Save & Apply Silently"));
                try {
                    Map<String, Object> r = get();
                    if (MiniJson.bool(r, "ok", false) && MiniJson.getObj(r, "data") != null) {
                        config = deepCopyMap(MiniJson.getObj(r, "data"));
                        previewBar.repaint();
                        rebuildCategoryForm();
                    }
                } catch (Exception ignored) {}
            }
        }.execute();
    }

    private void rebuildAll() {
        boolean ar = theme.arabic;
        titleLbl.setText(I18n.t(ar, "إعدادات Smooth المدمجة", "Integrated Smooth Settings"));
        titleLbl.setFont(theme.bold(19f));
        titleLbl.setForeground(theme.textPrimary());
        subLbl.setText(I18n.t(ar,
                "تحكّم كامل بشريط Smooth وإعدادات config.toml بصمت من داخل أوزن.",
                "Full Smooth bar & config.toml control inside Ouzen with silent reload."));
        subLbl.setFont(theme.font(12f));
        subLbl.setForeground(theme.textSecondary());
        masterLbl.setText(I18n.t(ar, "تفعيل Smooth", "Enable Smooth"));
        safeLbl.setText(I18n.t(ar, "وضع آمن (--try)", "Safe (--try)"));
        startLbl.setText(I18n.t(ar, "مع التشغيل", "On Startup"));

        catSeg.setOptions(
                new String[]{"general", "look", "bar", "home"},
                new String[]{
                        I18n.t(ar, "عام والاختصارات", "General & Keys"),
                        I18n.t(ar, "المظهر والزجاج", "Look & Glass"),
                        I18n.t(ar, "الشريط والجزر", "Bar & Islands"),
                        I18n.t(ar, "الرئيسية والتنبيهات", "Home & Alerts"),
                },
                activeCat
        );
        reloadBtn.setText(I18n.t(ar, "إعادة قراءة", "Reload"));
        reloadBtn.setIcon(GlassComponents.icon("refresh", 14, theme.textPrimary()));
        syncAccentBtn.setText(I18n.t(ar, "مزامنة لون أوزن", "Sync Accent"));
        restoreBtn.setText(I18n.t(ar, "استعادة شريط ويندوز", "Restore Taskbar"));
        saveBtn.setText(I18n.t(ar, "حفظ وتطبيق بصمت", "Save & Apply Silently"));

        updateHeaderState();
        previewBar.repaint();
        rebuildCategoryForm();
        applyComponentOrientation(ar ? ComponentOrientation.RIGHT_TO_LEFT : ComponentOrientation.LEFT_TO_RIGHT);
    }

    private void updateHeaderState() {
        boolean ar = theme.arabic;
        boolean avail = MiniJson.bool(smoothStatus, "available", false);
        boolean running = MiniJson.bool(smoothStatus, "running", false);
        boolean win11 = MiniJson.bool(smoothStatus, "win11Supported", false);
        int build = MiniJson.intVal(smoothStatus, "osBuild", 0);

        suppressToggleCallbacks = true;
        masterToggle.setSelected(running, false);
        masterToggle.setEnabled(avail);
        safeToggle.setSelected(safeMode, false);
        startupToggle.setSelected(startupEnabled, false);
        suppressToggleCallbacks = false;

        String pill;
        Color color;
        if (!avail) {
            pill = I18n.t(ar, "المحرك غير متاح", "Engine missing");
            color = theme.danger();
        } else if (running) {
            pill = I18n.t(ar, "يعمل الآن", "Running");
            color = theme.success();
        } else if (win11) {
            pill = I18n.t(ar, "جاهز • بناء " + build, "Ready • Build " + build);
            color = theme.accent;
        } else {
            pill = I18n.t(ar, "متوقف • بناء " + build, "Stopped • Build " + build);
            color = theme.warning();
        }
        statusBadgeHost.setText("  " + pill + "  ");
        statusBadgeHost.setFont(theme.bold(11.5f));
        statusBadgeHost.setForeground(color);
        statusBadgeHost.setBorder(BorderFactory.createCompoundBorder(
                BorderFactory.createLineBorder(Theme.withAlpha(color, 130), 1, true),
                new EmptyBorder(3, 8, 3, 8)
        ));
    }

    private void rebuildCategoryForm() {
        formContainer.removeAll();
        formRow = 0;
        boolean ar = theme.arabic;
        switch (activeCat) {
            case "look" -> {
                Map<String, Object> look = section("look");
                addComboRow(I18n.t(ar, "السمة", "Theme"), new String[]{"dark", "light", "system"},
                        MiniJson.str(look, "theme", "dark"), v -> { look.put("theme", v); previewBar.repaint(); });
                addComboRow(I18n.t(ar, "نمط الزجاج", "Glass Surface"), new String[]{"acrylic", "mica", "blur", "solid"},
                        MiniJson.str(look, "glass", "acrylic"), v -> look.put("glass", v));
                addComboRow(I18n.t(ar, "الأسلوب", "Style"), new String[]{"pill", "floating", "dock", "classic"},
                        MiniJson.str(look, "style", "pill"), v -> { look.put("style", v); previewBar.repaint(); });
                addComboRow(I18n.t(ar, "سرعة الحركة", "Motion Speed"), new String[]{"smooth", "snappy", "calm", "off"},
                        MiniJson.str(look, "speed", "smooth"), v -> look.put("speed", v));
                int tintPct = (int) Math.round(MiniJson.dbl(look, "tint", 0.72) * 100.0);
                addSliderRow(I18n.t(ar, "شفافية التظليل (Tint)", "Glass Tint Opacity"), 10, 95, tintPct, "%",
                        v -> { look.put("tint", v / 100.0); previewBar.repaint(); });
                addAccentRow(I18n.t(ar, "اللون المميز للشريط", "Bar Accent Color"),
                        MiniJson.str(look, "accent", "#FF5900"), v -> { look.put("accent", v); previewBar.repaint(); });
                addSwitchRow(I18n.t(ar, "لون غلاف الألبوم التلقائي", "Album-art Dynamic Color"),
                        MiniJson.bool(look, "album_colour", true), v -> look.put("album_colour", v));
                addSwitchRow(I18n.t(ar, "تمرير النص الطويل (Marquee)", "Scrolling Title Marquee"),
                        MiniJson.bool(look, "marquee", true), v -> look.put("marquee", v));
            }
            case "bar" -> {
                Map<String, Object> bar = section("bar");
                addComboRow(I18n.t(ar, "موضع الشريط", "Screen Edge"), new String[]{"top", "bottom"},
                        MiniJson.str(bar, "edge", "top"), v -> { bar.put("edge", v); previewBar.repaint(); });
                addSliderRow(I18n.t(ar, "حجم الأيقونات", "Icon Size"), 16, 32,
                        MiniJson.intVal(bar, "icon_size", 22), " px", v -> { bar.put("icon_size", v); previewBar.repaint(); });
                addSwitchRow(I18n.t(ar, "على جميع الشاشات", "Show on All Monitors"),
                        MiniJson.bool(bar, "all_screens", false), v -> bar.put("all_screens", v));
                addSwitchRow(I18n.t(ar, "إظهار التطبيقات المفتوحة", "Show Open Apps"),
                        MiniJson.bool(bar, "apps_on", true), v -> bar.put("apps_on", v));
                addSwitchRow(I18n.t(ar, "لوحات عائمة منفصلة", "Floating Panels"),
                        MiniJson.bool(bar, "floating_panels", true), v -> bar.put("floating_panels", v));
                addSwitchRow(I18n.t(ar, "إخفاء تلقائي", "Auto-Hide Bar"),
                        MiniJson.bool(bar, "hide", false), v -> bar.put("hide", v));
                addSwitchRow(I18n.t(ar, "حجز مساحة للشريط", "Reserve Screen Space"),
                        MiniJson.bool(bar, "reserve_space", true), v -> bar.put("reserve_space", v));
                addSwitchRow(I18n.t(ar, "تكبير الأيقونات عند المرور", "Magnify on Hover"),
                        MiniJson.bool(bar, "magnify", false), v -> bar.put("magnify", v));
                addSwitchRow(I18n.t(ar, "النقر الأوسط يغلق النافذة", "Middle-Click Closes App"),
                        MiniJson.bool(bar, "middle_click_closes", true), v -> bar.put("middle_click_closes", v));
                addSwitchRow(I18n.t(ar, "إظهار عناوين التطبيقات", "Show App Labels"),
                        MiniJson.bool(bar, "labels", false), v -> bar.put("labels", v));
                addTextRow(I18n.t(ar, "القرص المراقب (مثل C:)", "Monitored Disk"),
                        MiniJson.str(bar, "disk", "C:"), v -> bar.put("disk", v));

                JLabel islTitle = GlassComponents.label(theme, I18n.t(ar, "الجزر والوحدات الظاهرة", "Visible Bar Islands"), 14f, true, theme.textPrimary());
                addFormRow(islTitle, 10, 6);

                Map<String, Object> islands = MiniJson.getObj(bar, "islands");
                if (islands == null) {
                    islands = MiniJson.obj();
                    bar.put("islands", islands);
                }
                final Map<String, Object> islandsRef = islands;
                JPanel chips = new JPanel(new GridLayout(0, 5, 8, 8));
                chips.setOpaque(false);
                for (String key : ISLAND_KEYS) {
                    boolean active = MiniJson.bool(islandsRef, key, List.of("memory", "cpu", "disk", "network", "tray").contains(key));
                    GlassComponents.LiquidGlassButton chip = new GlassComponents.LiquidGlassButton(
                            theme, islandLabel(key, ar),
                            active ? GlassComponents.LiquidGlassButton.Style.PRIMARY : GlassComponents.LiquidGlassButton.Style.GLASS
                    );
                    chip.addActionListener(e -> {
                        boolean next = !MiniJson.bool(islandsRef, key, false);
                        islandsRef.put(key, next);
                        chip.setStyle(next ? GlassComponents.LiquidGlassButton.Style.PRIMARY : GlassComponents.LiquidGlassButton.Style.GLASS);
                        previewBar.repaint();
                    });
                    chips.add(chip);
                }
                addFormRow(chips, 0, 4);
            }
            case "home" -> {
                Map<String, Object> home = section("home");
                Map<String, Object> search = section("search");
                Map<String, Object> alerts = section("alerts");
                Map<String, Object> games = section("games");
                Map<String, Object> weather = section("weather");
                Map<String, Object> feeds = section("feeds");

                addSwitchRow(I18n.t(ar, "وحدة الوسائط", "Home Media Widget"), MiniJson.bool(home, "media", true), v -> home.put("media", v));
                addSwitchRow(I18n.t(ar, "المؤقت والتركيز", "Focus Timer"), MiniJson.bool(home, "timer", true), v -> home.put("timer", v));
                addSliderRow(I18n.t(ar, "مدة جلسة التركيز", "Focus Duration"), 5, 90,
                        MiniJson.intVal(home, "focus_minutes", 25), " min", v -> home.put("focus_minutes", v));
                addSwitchRow(I18n.t(ar, "مذكرة الملفات (Stash)", "File Stash"), MiniJson.bool(home, "stash", true), v -> home.put("stash", v));
                addSwitchRow(I18n.t(ar, "قائمة المهام", "To-Do Panel"), MiniJson.bool(home, "todo", true), v -> home.put("todo", v));
                addSwitchRow(I18n.t(ar, "الإشعارات", "Notifications"), MiniJson.bool(home, "notifications", true), v -> home.put("notifications", v));
                addSwitchRow(I18n.t(ar, "التقويم", "Calendar"), MiniJson.bool(home, "calendar", true), v -> home.put("calendar", v));
                addComboRow(I18n.t(ar, "محرك البحث", "Search Engine"), new String[]{"google", "duckduckgo", "brave", "bing"},
                        MiniJson.str(search, "engine", "google"), v -> search.put("engine", v));
                addSwitchRow(I18n.t(ar, "وضع عدم الإزعاج للتنبيهات", "Alerts Do Not Disturb"), MiniJson.bool(alerts, "do_not_disturb", false), v -> alerts.put("do_not_disturb", v));
                addSliderRow(I18n.t(ar, "مدة بقاء التنبيه", "Alert Timeout"), 2, 60,
                        MiniJson.intVal(alerts, "seconds", 6), " s", v -> alerts.put("seconds", v));
                addSwitchRow(I18n.t(ar, "التراجع تلقائياً مع الألعاب", "Step Aside for Fullscreen Games"), MiniJson.bool(games, "step_aside", true), v -> games.put("step_aside", v));
                addComboRow(I18n.t(ar, "وحدات الطقس", "Weather Units"), new String[]{"celsius", "fahrenheit"},
                        MiniJson.str(weather, "units", "celsius"), v -> weather.put("units", v));
                addSwitchRow(I18n.t(ar, "مراقبة الحافظة", "Clipboard Feed"), MiniJson.bool(feeds, "clipboard", true), v -> feeds.put("clipboard", v));
            }
            default -> { // general
                Map<String, Object> gen = section("general");
                addComboRow(I18n.t(ar, "لغة Smooth", "Smooth Language"), new String[]{"auto", "en", "ar"},
                        MiniJson.str(gen, "language", "auto"), v -> gen.put("language", v));
                addTextRow(I18n.t(ar, "الاسم المعروض", "Greeting Name"),
                        MiniJson.str(gen, "name", ""), v -> gen.put("name", v));
                addComboRow(I18n.t(ar, "حجم الواجهة", "UI Density"), new String[]{"small", "medium", "large"},
                        MiniJson.str(gen, "size", "medium"), v -> gen.put("size", v));
                addComboRow(I18n.t(ar, "صيغة الساعة", "Clock Format"), new String[]{"24h", "12h"},
                        MiniJson.str(gen, "clock", "24h"), v -> gen.put("clock", v));
                addSwitchRow(I18n.t(ar, "بداية الأسبوع يوم الإثنين", "Week Starts Monday"),
                        MiniJson.bool(gen, "week_starts_monday", false), v -> gen.put("week_starts_monday", v));
                addSwitchRow(I18n.t(ar, "استبدال شريط مهام ويندوز", "Replace Windows Taskbar"),
                        MiniJson.bool(gen, "replace_taskbar", false), v -> gen.put("replace_taskbar", v));
                addSwitchRow(I18n.t(ar, "اعتراض مفتاح Win لقائمة ابدأ", "Intercept Win Key"),
                        MiniJson.bool(gen, "win_key", false), v -> gen.put("win_key", v));
                addSwitchRow(I18n.t(ar, "مبدّل Alt+Tab المحسّن", "Smooth Alt+Tab Switcher"),
                        MiniJson.bool(gen, "alt_tab", false), v -> gen.put("alt_tab", v));
                addSwitchRow(I18n.t(ar, "أزرار الوسائط", "Media Keys Integration"),
                        MiniJson.bool(gen, "media_keys", true), v -> gen.put("media_keys", v));
                addSwitchRow(I18n.t(ar, "اختصار الحافظة", "Clipboard Hotkey"),
                        MiniJson.bool(gen, "clips_key", true), v -> gen.put("clips_key", v));
                addSwitchRow(I18n.t(ar, "فحص تحديثات Smooth تلقائياً", "Smooth Update Check"),
                        MiniJson.bool(gen, "updates", false), v -> gen.put("updates", v));
            }
        }
        GridBagConstraints glue = new GridBagConstraints();
        glue.gridx = 0;
        glue.gridy = formRow++;
        glue.weightx = 1.0;
        glue.weighty = 1.0;
        glue.fill = GridBagConstraints.BOTH;
        formContainer.add(Box.createGlue(), glue);

        formContainer.applyComponentOrientation(ar ? ComponentOrientation.RIGHT_TO_LEFT : ComponentOrientation.LEFT_TO_RIGHT);
        formContainer.revalidate();
        formContainer.repaint();
    }

    private void addFormRow(JComponent c, int topGap, int bottomGap) {
        GridBagConstraints gc = new GridBagConstraints();
        gc.gridx = 0;
        gc.gridy = formRow++;
        gc.weightx = 1.0;
        gc.fill = GridBagConstraints.HORIZONTAL;
        gc.anchor = GridBagConstraints.PAGE_START;
        gc.insets = new Insets(topGap, 0, bottomGap, 0);
        formContainer.add(c, gc);
    }

    private void addSwitchRow(String label, boolean initial, Consumer<Boolean> cb) {
        JPanel row = rowBase(label);
        row.add(new GlassComponents.NeonToggleSwitch(theme, initial, cb), BorderLayout.LINE_END);
        addFormRow(row, 0, 0);
    }

    private void addComboRow(String label, String[] options, String current, Consumer<String> cb) {
        JPanel row = rowBase(label);
        JComboBox<String> box = GlassComponents.createComboBox(theme, options);
        box.setSelectedItem(current);
        box.setPreferredSize(new Dimension(170, 32));
        box.addActionListener(e -> cb.accept(String.valueOf(box.getSelectedItem())));
        row.add(box, BorderLayout.LINE_END);
        addFormRow(row, 0, 0);
    }

    private void addTextRow(String label, String current, Consumer<String> cb) {
        JPanel row = rowBase(label);
        JTextField tf = GlassComponents.createTextField(theme, current, 14);
        tf.setPreferredSize(new Dimension(190, 32));
        tf.getDocument().addDocumentListener(new javax.swing.event.DocumentListener() {
            void push() { cb.accept(tf.getText()); }
            @Override public void insertUpdate(javax.swing.event.DocumentEvent e) { push(); }
            @Override public void removeUpdate(javax.swing.event.DocumentEvent e) { push(); }
            @Override public void changedUpdate(javax.swing.event.DocumentEvent e) { push(); }
        });
        row.add(tf, BorderLayout.LINE_END);
        addFormRow(row, 0, 0);
    }

    private void addSliderRow(String label, int min, int max, int initial, String unit, java.util.function.IntConsumer cb) {
        JPanel row = rowBase(label);
        JPanel ctrl = new JPanel(new BorderLayout(8, 0));
        ctrl.setOpaque(false);
        ctrl.setPreferredSize(new Dimension(250, 28));
        JLabel valLbl = GlassComponents.label(theme, initial + unit, 12f, true, theme.accent);
        valLbl.setPreferredSize(new Dimension(52, 24));
        GlassComponents.NeonSlider s = new GlassComponents.NeonSlider(theme, min, max, initial, v -> {
            valLbl.setText(v + unit);
            cb.accept(v);
        });
        ctrl.add(s, BorderLayout.CENTER);
        ctrl.add(valLbl, BorderLayout.LINE_END);
        row.add(ctrl, BorderLayout.LINE_END);
        addFormRow(row, 0, 0);
    }

    private void addAccentRow(String label, String current, Consumer<String> cb) {
        JPanel row = rowBase(label);
        row.add(new GlassComponents.ColorSwatchRow(theme, Theme.ACCENT_PRESETS, current, cb), BorderLayout.LINE_END);
        addFormRow(row, 0, 0);
    }

    private JPanel rowBase(String label) {
        JPanel p = new JPanel(new BorderLayout(12, 0));
        p.setOpaque(false);
        p.setBorder(BorderFactory.createCompoundBorder(
                BorderFactory.createMatteBorder(0, 0, 1, 0, theme.borderSubtle()),
                new EmptyBorder(6, 4, 6, 4)
        ));
        p.add(GlassComponents.label(theme, label, 13.5f, false, theme.textPrimary()), BorderLayout.CENTER);
        return p;
    }

    private JPanel pair(JLabel lbl, JComponent ctrl) {
        JPanel p = new JPanel(new FlowLayout(FlowLayout.LEADING, 6, 0));
        p.setOpaque(false);
        p.add(lbl);
        p.add(ctrl);
        return p;
    }

    private Map<String, Object> section(String name) {
        Map<String, Object> s = MiniJson.getObj(config, name);
        if (s == null) {
            s = MiniJson.obj();
            config.put(name, s);
        }
        return s;
    }

    private static String islandLabel(String key, boolean ar) {
        return switch (key) {
            case "memory" -> ar ? "الذاكرة" : "RAM";
            case "cpu" -> ar ? "المعالج" : "CPU";
            case "disk" -> ar ? "القرص" : "Disk";
            case "network" -> ar ? "الشبكة" : "Net";
            case "ai" -> "AI";
            case "github" -> "GitHub";
            case "screen-time" -> ar ? "الوقت" : "Time";
            case "wallpaper" -> ar ? "الخلفية" : "Wall";
            case "tray" -> ar ? "النظام" : "Tray";
            default -> ar ? "سطح المكتب" : "Desktop";
        };
    }

    private static Map<String, Object> defaultConfig() {
        return MiniJson.obj(
                "general", MiniJson.obj("language", "auto", "clock", "24h", "welcomed", true, "size", "medium"),
                "look", MiniJson.obj("theme", "dark", "glass", "acrylic", "tint", 0.72, "accent", "#FF5900", "style", "pill", "speed", "smooth"),
                "bar", MiniJson.obj("edge", "top", "icon_size", 22, "apps_on", true, "floating_panels", true,
                        "islands", MiniJson.obj("memory", true, "cpu", true, "disk", true, "network", true, "tray", true)),
                "home", MiniJson.obj("media", true, "timer", true, "focus_minutes", 25, "stash", true, "todo", true),
                "search", MiniJson.obj("engine", "google"),
                "alerts", MiniJson.obj("do_not_disturb", false, "seconds", 6),
                "games", MiniJson.obj("step_aside", true),
                "weather", MiniJson.obj("units", "celsius"),
                "feeds", MiniJson.obj("clipboard", true)
        );
    }

    @SuppressWarnings("unchecked")
    private static Map<String, Object> deepCopyMap(Map<String, Object> src) {
        return (Map<String, Object>) MiniJson.parse(MiniJson.stringify(src));
    }

    /** Live miniature preview of the configured Smooth bar. */
    private final class BarPreviewPanel extends GlassComponents.GlassCard {
        BarPreviewPanel() {
            super(SmoothView.this.theme, 14);
            setPreferredSize(new Dimension(0, 62));
            setMaximumSize(new Dimension(Integer.MAX_VALUE, 62));
            setAlignmentX(Component.LEFT_ALIGNMENT);
        }

        @Override
        protected void paintComponent(Graphics g) {
            super.paintComponent(g);
            Graphics2D g2 = (Graphics2D) g.create();
            Theme.enableQuality(g2);
            Map<String, Object> look = section("look");
            Map<String, Object> bar = section("bar");
            String edge = MiniJson.str(bar, "edge", "top");
            Color acc = Theme.parseHex(MiniJson.str(look, "accent", theme.accentHex), theme.accent);
            double tint = Math.max(0.15, Math.min(0.95, MiniJson.dbl(look, "tint", 0.72)));
            int iconSz = Math.max(12, Math.min(26, MiniJson.intVal(bar, "icon_size", 22) - 4));

            int bx = 24;
            int bw = getWidth() - 48;
            int bh = 32;
            int by = "bottom".equals(edge) ? (getHeight() - bh - 8) : 8;
            RoundRectangle2D pill = new RoundRectangle2D.Float(bx, by, bw, bh, bh, bh);
            Color base = theme.dark ? new Color(10, 18, 32, (int) Math.round(255 * tint))
                    : new Color(255, 255, 255, (int) Math.round(255 * tint));
            g2.setColor(base);
            g2.fill(pill);
            g2.setColor(Theme.withAlpha(acc, 130));
            g2.draw(pill);

            // Start orb + active pill + app dots + active islands
            g2.setColor(acc);
            g2.fillOval(bx + 12, by + (bh - 14) / 2, 14, 14);
            g2.setColor(Theme.withAlpha(theme.textPrimary(), 45));
            g2.fillRoundRect(bx + 36, by + 8, 80, 16, 10, 10);

            int cx = bx + bw / 2 - 42;
            for (int i = 0; i < 4; i++) {
                g2.setColor(i == 1 ? Theme.withAlpha(acc, 210) : Theme.withAlpha(theme.textSecondary(), 120));
                g2.fillRoundRect(cx + i * (iconSz + 6), by + (bh - iconSz) / 2, iconSz, iconSz, 6, 6);
            }

            Map<String, Object> islands = MiniJson.getObj(bar, "islands");
            int rx = bx + bw - 12;
            g2.setFont(theme.bold(9.5f));
            FontMetrics ifm = g2.getFontMetrics();
            for (String key : List.of("tray", "network", "cpu", "memory")) {
                if (islands != null && MiniJson.bool(islands, key, false)) {
                    String txt = key.toUpperCase();
                    int pw = ifm.stringWidth(txt) + 14;
                    rx -= pw;
                    g2.setColor(Theme.withAlpha(acc, 38));
                    g2.fillRoundRect(rx, by + 7, pw, 18, 9, 9);
                    g2.setColor(theme.textPrimary());
                    g2.drawString(txt, rx + 7, by + 19);
                    rx -= 6;
                }
            }

            g2.setFont(theme.font(10.5f));
            g2.setColor(theme.textMuted());
            String lbl = I18n.t(theme.arabic, "معاينة حية للشريط (" + edge + ")", "Live bar preview (" + edge + ")");
            g2.drawString(lbl, bx + 6, "bottom".equals(edge) ? 18 : getHeight() - 7);
            g2.dispose();
        }
    }
}
