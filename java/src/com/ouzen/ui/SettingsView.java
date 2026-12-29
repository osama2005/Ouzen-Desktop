package com.ouzen.ui;

import javax.swing.*;
import javax.swing.border.EmptyBorder;
import java.awt.*;
import java.nio.file.Path;
import java.util.List;
import java.util.Map;
import java.util.function.Consumer;

/**
 * Unified Settings view: Appearance & Neon, System & Behavior,
 * GitHub Auto-Updates, and Rust Diagnostics + Backups + About v4.1.0.
 */
public final class SettingsView extends JPanel {
    private final Theme theme;
    private final UpdateService updateService;
    private final Consumer<Map<String, Object>> onStateUpdate;
    private final java.util.function.BiConsumer<UpdateService.CheckResult, Boolean> onUpdateResult;
    private final Consumer<String> onToast;

    private String appVersion = "4.1.0";
    private String dataDir = "";
    private String updateApiUrl = "";
    private Map<String, Object> stateMap = MiniJson.obj();
    private Map<String, Object> diagMap = MiniJson.obj();
    private List<Object> backupsList = List.of();
    private UpdateService.CheckResult lastUpdate;
    private double downloadProgress = -1;
    private String updateStatusMsg = "";
    private boolean checking = false;
    private boolean downloading = false;

    private final JPanel scrollContent = new GlassComponents.ScrollablePanel(new GridBagLayout());
    private final JScrollPane scrollPane;
    private JComponent updatesCardRef;
    private boolean autoResetScroll = true;

    public SettingsView(
            Theme theme,
            UpdateService updateService,
            Consumer<Map<String, Object>> onStateUpdate,
            java.util.function.BiConsumer<UpdateService.CheckResult, Boolean> onUpdateResult,
            Consumer<String> onToast) {
        this.theme = theme;
        this.updateService = updateService;
        this.onStateUpdate = onStateUpdate;
        this.onUpdateResult = onUpdateResult;
        this.onToast = onToast;

        setOpaque(false);
        setLayout(new BorderLayout());
        setBorder(new EmptyBorder(6, 20, 16, 20));

        scrollPane = GlassComponents.wrapScroll(theme, scrollContent);
        add(scrollPane, BorderLayout.CENTER);
        rebuild();
    }

    public void scrollToTop() {
        autoResetScroll = true;
        SwingUtilities.invokeLater(() -> {
            scrollPane.getVerticalScrollBar().setValue(0);
            scrollPane.getHorizontalScrollBar().setValue(0);
        });
    }

    public void scrollToBottom() {
        autoResetScroll = false;
        SwingUtilities.invokeLater(() -> {
            JScrollBar bar = scrollPane.getVerticalScrollBar();
            bar.setValue(bar.getMaximum());
        });
    }

    public void scrollToUpdatesCard() {
        autoResetScroll = false;
        SwingUtilities.invokeLater(() -> {
            if (updatesCardRef != null) {
                int targetY = Math.max(0, updatesCardRef.getBounds().y - 8);
                scrollPane.getVerticalScrollBar().setValue(targetY);
            } else {
                scrollPane.getVerticalScrollBar().setValue(scrollPane.getVerticalScrollBar().getMaximum());
            }
        });
    }

    public void setUpdateApiUrl(String url) {
        this.updateApiUrl = url == null ? "" : url;
    }

    public void hydrate(Map<String, Object> data) {
        appVersion = MiniJson.str(data, "appVersion", appVersion);
        dataDir = MiniJson.str(data, "dataDir", dataDir);
        Map<String, Object> st = MiniJson.getObj(data, "state");
        if (st != null) stateMap = st;
        rebuild();
    }

    public void refreshDiagnosticsAndBackups() {
        Map<String, Object> dRes = NativeBridge.call("diagnostics");
        if (MiniJson.bool(dRes, "ok", false) && MiniJson.getObj(dRes, "data") != null) {
            diagMap = MiniJson.getObj(dRes, "data");
        }
        Map<String, Object> bRes = NativeBridge.call("backupList");
        if (MiniJson.bool(bRes, "ok", false) && MiniJson.getObj(bRes, "data") != null) {
            List<Object> list = MiniJson.getList(MiniJson.getObj(bRes, "data"), "backups");
            backupsList = list != null ? list : List.of();
        }
        rebuild();
    }

    public void setUpdateCheckResult(UpdateService.CheckResult res) {
        this.lastUpdate = res;
        this.checking = false;
        if (res == null) {
            updateStatusMsg = "";
        } else if (!res.ok()) {
            updateStatusMsg = I18n.t(theme.arabic, "تعذر التحقق: ", "Check failed: ") + res.error();
        } else if (res.updateAvailable()) {
            updateStatusMsg = I18n.t(theme.arabic,
                    "تحديث جديد متوفر: " + I18n.bidi("v" + res.latestVersion()),
                    "New update available: v" + res.latestVersion());
        } else {
            updateStatusMsg = I18n.t(theme.arabic,
                    "أنت تستخدم أحدث إصدار (" + I18n.bidi("v" + appVersion) + ").",
                    "You are on the latest version (v" + appVersion + ").");
        }
        rebuild();
    }

    public void triggerUpdateCheckAsync() {
        triggerUpdateCheckAsync(false);
    }

    public void triggerUpdateCheckAsync(boolean manual) {
        if (checking) return;
        checking = true;
        updateStatusMsg = I18n.t(theme.arabic, "جارٍ التحقق من GitHub...", "Checking GitHub Releases...");
        rebuild();
        new SwingWorker<UpdateService.CheckResult, Void>() {
            @Override protected UpdateService.CheckResult doInBackground() {
                return updateService.checkLatest(appVersion, updateApiUrl);
            }
            @Override protected void done() {
                try {
                    UpdateService.CheckResult res = get();
                    setUpdateCheckResult(res);
                    if (onUpdateResult != null) onUpdateResult.accept(res, manual);
                } catch (Exception e) {
                    checking = false;
                    updateStatusMsg = e.getMessage();
                    rebuild();
                }
            }
        }.execute();
    }

    public void triggerDownloadAndInstallAsync() {
        if (downloading || lastUpdate == null || !lastUpdate.updateAvailable()) return;
        downloading = true;
        downloadProgress = 0;
        updateStatusMsg = I18n.t(theme.arabic, "جارٍ تنزيل المثبّت والتحقق من SHA-256...", "Downloading installer & verifying SHA-256...");
        rebuild();
        Path updatesDir = Path.of(dataDir.isEmpty() ? "." : dataDir).resolve("updates");
        new SwingWorker<UpdateService.DownloadResult, Integer>() {
            @Override protected UpdateService.DownloadResult doInBackground() {
                return updateService.downloadAndVerify(lastUpdate, updatesDir, pct -> {
                    int p = (int) Math.round(pct * 100);
                    publish(p);
                });
            }
            @Override protected void process(List<Integer> chunks) {
                if (!chunks.isEmpty()) {
                    downloadProgress = chunks.get(chunks.size() - 1) / 100.0;
                    repaint();
                }
            }
            @Override protected void done() {
                downloading = false;
                try {
                    UpdateService.DownloadResult res = get();
                    if (res.ok()) {
                        updateStatusMsg = I18n.t(theme.arabic,
                                "تم التحقق من التوقيع (SHA-256). جارٍ تشغيل المثبّت...",
                                "SHA-256 verified. Launching upgrade installer...");
                        rebuild();
                        Map<String, Object> launch = NativeBridge.call(MiniJson.obj(
                                "type", "launchInstaller",
                                "path", res.filePath().toString()
                        ));
                        if (!MiniJson.bool(launch, "ok", false)) {
                            updateStatusMsg = MiniJson.str(launch, "error", "Launch failed");
                            rebuild();
                        }
                    } else {
                        downloadProgress = -1;
                        updateStatusMsg = I18n.t(theme.arabic, "فشل التحديث: ", "Update failed: ") + res.error();
                        onToast.accept(updateStatusMsg);
                        rebuild();
                    }
                } catch (Exception e) {
                    downloadProgress = -1;
                    updateStatusMsg = e.getMessage();
                    rebuild();
                }
            }
        }.execute();
    }

    public void refreshTheme() {
        rebuild();
    }

    private void rebuild() {
        scrollContent.removeAll();
        boolean ar = theme.arabic;
        int rootRow = 0;

        // Title
        JLabel hdr = GlassComponents.label(theme, I18n.t(ar, "إعدادات أوزن ديسكتوب", "Ouzen Desktop Settings"), 20f, true, theme.textPrimary());
        hdr.setBorder(new EmptyBorder(0, 2, 4, 2));
        addRow(scrollContent, hdr, rootRow++, 10);

        // 1. Appearance & Neon
        GlassComponents.GlassCard lookCard = makeCard(I18n.t(ar, "المظهر والإضاءة (Brex + Neon)", "Appearance & Neon"));
        int lookRow = 1;
        GlassComponents.SegmentedControl themeSeg = new GlassComponents.SegmentedControl(
                theme, new String[]{"dark", "light"},
                new String[]{I18n.t(ar, "داكن", "Dark"), I18n.t(ar, "فاتح", "Light")},
                val -> pushAppearance(MiniJson.obj("theme", val))
        );
        themeSeg.setSelectedId(MiniJson.str(stateMap, "theme", "dark"));
        addRow(lookCard, row(I18n.t(ar, "السمة", "Theme Mode"), themeSeg), lookRow++, 0);

        GlassComponents.ColorSwatchRow sw = new GlassComponents.ColorSwatchRow(
                theme, Theme.ACCENT_PRESETS, MiniJson.str(stateMap, "accentColor", "#FF5900"),
                hex -> pushAppearance(MiniJson.obj("accentColor", hex))
        );
        addRow(lookCard, row(I18n.t(ar, "لون الإضاءة الأساسي", "Primary Accent"), sw), lookRow++, 0);

        int neon = MiniJson.intVal(stateMap, "neonIntensity", 55);
        JLabel neonLbl = GlassComponents.label(theme, neon + "%", 12f, true, theme.accent);
        JPanel neonWrap = new JPanel(new BorderLayout(8, 0));
        neonWrap.setOpaque(false);
        neonWrap.setPreferredSize(new Dimension(240, 28));
        neonWrap.add(new GlassComponents.NeonSlider(theme, 0, 100, neon,
                v -> neonLbl.setText(v + "%"),
                v -> pushAppearance(MiniJson.obj("neonIntensity", v))), BorderLayout.CENTER);
        neonWrap.add(neonLbl, BorderLayout.LINE_END);
        addRow(lookCard, row(I18n.t(ar, "شدة النيون", "Neon Intensity"), neonWrap), lookRow++, 0);

        GlassComponents.SegmentedControl motSeg = new GlassComponents.SegmentedControl(
                theme, new String[]{"smooth", "snappy", "reduced"},
                new String[]{I18n.t(ar, "سلس", "Smooth"), I18n.t(ar, "سريع", "Snappy"), I18n.t(ar, "مخفف", "Reduced")},
                val -> pushAppearance(MiniJson.obj("motionMode", val))
        );
        motSeg.setSelectedId(MiniJson.str(stateMap, "motionMode", "smooth"));
        addRow(lookCard, row(I18n.t(ar, "حركة الانتقالات", "Motion Mode"), motSeg), lookRow++, 0);
        addRow(scrollContent, lookCard, rootRow++, 12);

        // 2. System & Behavior
        GlassComponents.GlassCard sysCard = makeCard(I18n.t(ar, "النظام والسلوك", "System & Behavior"));
        int sysRow = 1;
        GlassComponents.SegmentedControl langSeg = new GlassComponents.SegmentedControl(
                theme, new String[]{"ar", "en"},
                new String[]{"العربية", "English"},
                val -> pushBehavior(MiniJson.obj("language", val))
        );
        langSeg.setSelectedId(MiniJson.str(stateMap, "language", "ar"));
        addRow(sysCard, row(I18n.t(ar, "اللغة", "Language"), langSeg), sysRow++, 0);
        addRow(sysCard, row(I18n.t(ar, "التشغيل مع ويندوز", "Start with Windows"),
                new GlassComponents.NeonToggleSwitch(theme, MiniJson.bool(stateMap, "startWithWindows", false),
                        v -> pushBehavior(MiniJson.obj("startWithWindows", v)))), sysRow++, 0);
        addRow(sysCard, row(I18n.t(ar, "الإغلاق إلى صينية النظام", "Close to System Tray"),
                new GlassComponents.NeonToggleSwitch(theme, MiniJson.bool(stateMap, "closeToTray", true),
                        v -> pushBehavior(MiniJson.obj("closeToTray", v)))), sysRow++, 0);
        addRow(sysCard, row(I18n.t(ar, "إظهار الودجت على سطح المكتب", "Show Desktop Widgets"),
                new GlassComponents.NeonToggleSwitch(theme, MiniJson.bool(stateMap, "widgetsVisible", true),
                        v -> pushBehavior(MiniJson.obj("widgetsVisible", v)))), sysRow++, 0);
        addRow(sysCard, row(I18n.t(ar, "فحص تحديثات GitHub تلقائياً", "Auto-Check GitHub Updates"),
                new GlassComponents.NeonToggleSwitch(theme, MiniJson.bool(stateMap, "autoCheckUpdates", true),
                        v -> pushBehavior(MiniJson.obj("autoCheckUpdates", v)))), sysRow++, 0);
        GlassComponents.SegmentedControl gridSeg = new GlassComponents.SegmentedControl(
                theme, new String[]{"0", "8", "16", "24"}, new String[]{"0", "8", "16", "24"},
                val -> pushBehavior(MiniJson.obj("snapGrid", Integer.parseInt(val)))
        );
        gridSeg.setSelectedId(String.valueOf(MiniJson.intVal(stateMap, "snapGrid", 16)));
        addRow(sysCard, row(I18n.t(ar, "شبكة الالتقاط (Snap Grid)", "Snap Grid"), gridSeg), sysRow++, 0);

        JPanel sysBtns = new JPanel(new FlowLayout(FlowLayout.LEADING, 8, 6));
        sysBtns.setOpaque(false);
        GlassComponents.LiquidGlassButton openDataBtn = new GlassComponents.LiquidGlassButton(
                theme, I18n.t(ar, "فتح مجلد البيانات", "Open Data Folder"), GlassComponents.LiquidGlassButton.Style.GLASS);
        openDataBtn.setIcon(GlassComponents.icon("folder", 14, theme.textPrimary()));
        openDataBtn.addActionListener(e -> NativeBridge.call("openDataFolder"));
        GlassComponents.LiquidGlassButton resetBtn = new GlassComponents.LiquidGlassButton(
                theme, I18n.t(ar, "استعادة الافتراضي", "Reset Defaults"), GlassComponents.LiquidGlassButton.Style.DANGER);
        resetBtn.addActionListener(e -> {
            Map<String, Object> r = NativeBridge.call("resetDefaults");
            if (MiniJson.bool(r, "ok", false) && MiniJson.getObj(r, "data") != null) {
                onStateUpdate.accept(MiniJson.getObj(r, "data"));
            }
        });
        sysBtns.add(openDataBtn);
        sysBtns.add(resetBtn);
        addRow(sysCard, sysBtns, sysRow++, 0);
        addRow(scrollContent, sysCard, rootRow++, 12);

        // 3. GitHub Auto-Updates
        GlassComponents.GlassCard updCard = makeCard(I18n.t(ar, "تحديثات GitHub التلقائية", "GitHub Auto-Updates"));
        this.updatesCardRef = updCard;
        int updRow = 1;
        boolean hasUpd = lastUpdate != null && lastUpdate.updateAvailable();
        if (hasUpd) updCard.highlighted(true);
        addRow(updCard, row(
                I18n.t(ar, "الإصدار الحالي", "Installed Version"),
                GlassComponents.badge(theme, I18n.bidi("v" + appVersion), theme.accent)
        ), updRow++, 0);
        if (!updateStatusMsg.isEmpty()) {
            JLabel msg = GlassComponents.label(theme, updateStatusMsg, 13f, true,
                    hasUpd ? theme.success() : theme.textSecondary());
            msg.setBorder(new EmptyBorder(6, 2, 4, 2));
            addRow(updCard, msg, updRow++, 2);
        }
        if (hasUpd) {
            JTextArea notes = new JTextArea(lastUpdate.releaseNotes().isBlank()
                    ? I18n.t(ar, "إصدار جديد متوفر على GitHub.", "A new release is available on GitHub.")
                    : lastUpdate.releaseNotes());
            notes.setEditable(false);
            notes.setLineWrap(true);
            notes.setWrapStyleWord(true);
            notes.setRows(2);
            notes.setFont(theme.font(12f));
            notes.setForeground(theme.textSecondary());
            notes.setBackground(theme.bgInput());
            notes.setBorder(new EmptyBorder(8, 10, 8, 10));
            addRow(updCard, notes, updRow++, 6);
        }
        if (downloading && downloadProgress >= 0) {
            JProgressBar bar = new JProgressBar(0, 100);
            bar.setValue((int) Math.round(downloadProgress * 100));
            bar.setForeground(theme.accent);
            bar.setBackground(theme.bgInput());
            addRow(updCard, bar, updRow++, 6);
        }

        JPanel updBtns = new JPanel(new FlowLayout(FlowLayout.LEADING, 8, 4));
        updBtns.setOpaque(false);
        GlassComponents.LiquidGlassButton checkBtn = new GlassComponents.LiquidGlassButton(
                theme, checking ? I18n.t(ar, "جارٍ الفحص...", "Checking...") : I18n.t(ar, "فحص التحديثات الآن", "Check for Updates"),
                GlassComponents.LiquidGlassButton.Style.GLASS);
        checkBtn.setIcon(GlassComponents.icon("refresh", 14, theme.textPrimary()));
        checkBtn.setEnabled(!checking && !downloading);
        checkBtn.addActionListener(e -> triggerUpdateCheckAsync(true));
        updBtns.add(checkBtn);

        if (hasUpd) {
            GlassComponents.LiquidGlassButton dlBtn = new GlassComponents.LiquidGlassButton(
                    theme, I18n.t(ar, "تنزيل وتثبيت v" + lastUpdate.latestVersion(), "Download & Install v" + lastUpdate.latestVersion()),
                    GlassComponents.LiquidGlassButton.Style.PRIMARY);
            dlBtn.setIcon(GlassComponents.icon("download", 14, Color.WHITE));
            dlBtn.setEnabled(!downloading && !lastUpdate.setupDownloadUrl().isBlank());
            dlBtn.addActionListener(e -> triggerDownloadAndInstallAsync());
            updBtns.add(dlBtn);

            if (!lastUpdate.htmlUrl().isBlank()) {
                GlassComponents.LiquidGlassButton openRel = new GlassComponents.LiquidGlassButton(
                        theme, I18n.t(ar, "صفحة الإصدار", "Release Page"), GlassComponents.LiquidGlassButton.Style.GLASS);
                openRel.addActionListener(e -> NativeBridge.call(MiniJson.obj("type", "openUrl", "url", lastUpdate.htmlUrl())));
                updBtns.add(openRel);
            }
        }
        addRow(updCard, updBtns, updRow++, 0);
        addRow(scrollContent, updCard, rootRow++, 12);

        // 4. Diagnostics, Backups & About
        GlassComponents.GlassCard diagCard = makeCard(I18n.t(ar, "التشخيص والنسخ الاحتياطي وحول البرنامج", "Diagnostics, Backups & About"));
        int diagRow = 1;
        Map<String, Object> javaInfo = MiniJson.getObj(diagMap, "java");
        Map<String, Object> pecoInfo = MiniJson.getObj(diagMap, "pecofence");
        Map<String, Object> smoothInfo = MiniJson.getObj(diagMap, "smooth");
        Map<String, Object> stInfo = MiniJson.getObj(diagMap, "state");

        addRow(diagCard, row(I18n.t(ar, "البيئة البرمجية", "Stack"), GlassComponents.badge(theme, "Rust + Java 21", theme.accent)), diagRow++, 0);
        addRow(diagCard, row(I18n.t(ar, "محرك Java 21 المدمج", "Bundled Java 21 Runtime"),
                statusTag(MiniJson.bool(javaInfo, "bundled", false) && MiniJson.bool(javaInfo, "jarPresent", false), ar)), diagRow++, 0);
        addRow(diagCard, row("PecoFence Engine", statusTag(MiniJson.bool(pecoInfo, "exePresent", false), ar)), diagRow++, 0);
        addRow(diagCard, row("Smooth Engine", statusTag(MiniJson.bool(smoothInfo, "exePresent", false), ar)), diagRow++, 0);
        addRow(diagCard, row(I18n.t(ar, "ملف الحالة (state.json)", "State File Health"),
                statusTag(MiniJson.bool(stInfo, "valid", false), ar)), diagRow++, 0);

        JPanel bkBtns = new JPanel(new FlowLayout(FlowLayout.LEADING, 8, 6));
        bkBtns.setOpaque(false);
        GlassComponents.LiquidGlassButton createBk = new GlassComponents.LiquidGlassButton(
                theme, I18n.t(ar, "إنشاء نسخة احتياطية", "Create Backup"), GlassComponents.LiquidGlassButton.Style.PRIMARY);
        createBk.addActionListener(e -> {
            Map<String, Object> r = NativeBridge.call("backupCreate");
            if (MiniJson.bool(r, "ok", false)) {
                Map<String, Object> d = MiniJson.getObj(r, "data");
                if (d != null) {
                    List<Object> ls = MiniJson.getList(d, "backups");
                    backupsList = ls != null ? ls : List.of();
                }
                rebuild();
            }
        });
        GlassComponents.LiquidGlassButton refDiag = new GlassComponents.LiquidGlassButton(
                theme, I18n.t(ar, "تحديث الفحص", "Refresh Diagnostics"), GlassComponents.LiquidGlassButton.Style.GLASS);
        refDiag.addActionListener(e -> refreshDiagnosticsAndBackups());
        bkBtns.add(createBk);
        bkBtns.add(refDiag);
        addRow(diagCard, bkBtns, diagRow++, 0);

        int shown = 0;
        for (Object o : backupsList) {
            Map<String, Object> b = MiniJson.asObj(o);
            if (b == null || shown >= 5) continue;
            shown++;
            String name = MiniJson.str(b, "name", "");
            long sz = MiniJson.longVal(b, "size", 0);
            GlassComponents.LiquidGlassButton restoreBk = new GlassComponents.LiquidGlassButton(
                    theme, I18n.t(ar, "استعادة", "Restore"), GlassComponents.LiquidGlassButton.Style.GLASS);
            restoreBk.addActionListener(e -> {
                Map<String, Object> r = NativeBridge.call(MiniJson.obj("type", "backupRestore", "name", name));
                if (MiniJson.bool(r, "ok", false) && MiniJson.getObj(r, "data") != null) {
                    onStateUpdate.accept(MiniJson.getObj(r, "data"));
                }
            });
            addRow(diagCard, row(I18n.bidi(name) + " (" + I18n.formatBytes(sz) + ")", restoreBk), diagRow++, 0);
        }
        JLabel about = GlassComponents.label(
                theme,
                I18n.t(ar,
                        "أوزن ديسكتوب " + I18n.bidi("v" + appVersion) + " — مبني بالكامل بلغة Rust + Java 21 (بدون HTML/CSS/JS/Python/PowerShell).",
                        "Ouzen Desktop v" + appVersion + " — built purely with Rust + Java 21."),
                12f, false, theme.textMuted());
        about.setBorder(new EmptyBorder(10, 2, 0, 2));
        addRow(diagCard, about, diagRow++, 0);

        addRow(scrollContent, diagCard, rootRow++, 12);

        GridBagConstraints glue = new GridBagConstraints();
        glue.gridx = 0;
        glue.gridy = rootRow;
        glue.weightx = 1.0;
        glue.weighty = 1.0;
        glue.fill = GridBagConstraints.BOTH;
        scrollContent.add(Box.createGlue(), glue);

        applyComponentOrientation(ar ? ComponentOrientation.RIGHT_TO_LEFT : ComponentOrientation.LEFT_TO_RIGHT);
        scrollContent.revalidate();
        scrollContent.repaint();
        if (autoResetScroll) {
            SwingUtilities.invokeLater(() -> scrollPane.getVerticalScrollBar().setValue(0));
        }
    }

    private static void addRow(JPanel parent, JComponent c, int gridy, int bottomGap) {
        GridBagConstraints gc = new GridBagConstraints();
        gc.gridx = 0;
        gc.gridy = gridy;
        gc.weightx = 1.0;
        gc.fill = GridBagConstraints.HORIZONTAL;
        gc.anchor = GridBagConstraints.PAGE_START;
        gc.insets = new Insets(0, 0, bottomGap, 0);
        parent.add(c, gc);
    }

    private JComponent statusTag(boolean ok, boolean ar) {
        return GlassComponents.badge(
                theme,
                ok ? I18n.t(ar, "جاهز", "Ready") : I18n.t(ar, "غير متوفر", "Missing"),
                ok ? theme.success() : theme.warning()
        );
    }

    private GlassComponents.GlassCard makeCard(String heading) {
        GlassComponents.GlassCard card = new GlassComponents.GlassCard(theme, 16);
        card.setLayout(new GridBagLayout());
        card.setBorder(new EmptyBorder(14, 18, 14, 18));
        JLabel l = GlassComponents.label(theme, heading, 16f, true, theme.textPrimary());
        l.setBorder(new EmptyBorder(0, 0, 8, 0));
        addRow(card, l, 0, 0);
        return card;
    }

    private JPanel row(String label, JComponent control) {
        JPanel p = new JPanel(new BorderLayout(12, 0));
        p.setOpaque(false);
        p.setBorder(BorderFactory.createCompoundBorder(
                BorderFactory.createMatteBorder(0, 0, 1, 0, theme.borderSubtle()),
                new EmptyBorder(6, 2, 6, 2)
        ));
        p.add(GlassComponents.label(theme, label, 13.5f, false, theme.textPrimary()), BorderLayout.CENTER);
        p.add(control, BorderLayout.LINE_END);
        return p;
    }

    private void pushAppearance(Map<String, Object> fields) {
        fields.put("type", "setAppearance");
        Map<String, Object> r = NativeBridge.call(fields);
        if (MiniJson.bool(r, "ok", false) && MiniJson.getObj(r, "data") != null) {
            onStateUpdate.accept(MiniJson.getObj(r, "data"));
        }
    }

    private void pushBehavior(Map<String, Object> fields) {
        fields.put("type", "setBehavior");
        Map<String, Object> r = NativeBridge.call(fields);
        if (MiniJson.bool(r, "ok", false) && MiniJson.getObj(r, "data") != null) {
            onStateUpdate.accept(MiniJson.getObj(r, "data"));
        }
    }
}
