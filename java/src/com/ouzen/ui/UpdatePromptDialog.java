package com.ouzen.ui;

import javax.swing.*;
import javax.swing.border.EmptyBorder;
import java.awt.*;
import java.awt.event.*;
import java.awt.geom.RoundRectangle2D;
import java.nio.file.Path;
import java.util.List;

/**
 * Interactive Brex Obsidian + Subtle Neon + Liquid Glass modal update prompt dialog.
 * Shown proactively when an outdated installed version detects a newer GitHub release,
 * supporting live SHA-256 verified download progress and one-click silent in-place upgrade.
 */
public final class UpdatePromptDialog extends JDialog {
    private final Theme theme;
    private final UpdateService updateService;
    private final UpdateService.CheckResult release;
    private final String dataDir;

    private final GlassComponents.LiquidGlassButton updateBtn;
    private final GlassComponents.LiquidGlassButton relPageBtn;
    private final GlassComponents.LiquidGlassButton laterBtn;
    private final GlassComponents.LiquidGlassButton closeBtn;
    private final JPanel progressWrap;
    private final JLabel statusLbl;
    private final JProgressBar progressBar;

    private boolean downloading = false;
    private boolean disposedNotified = false;

    public UpdatePromptDialog(
            Frame owner,
            Theme theme,
            UpdateService updateService,
            UpdateService.CheckResult release,
            String dataDir,
            boolean modal) {
        super(owner, I18n.t(theme.arabic, "يتوفر تحديث جديد لـ أوزن ديسكتوب", "New Update Available — Ouzen Desktop"), modal);
        this.theme = theme;
        this.updateService = updateService;
        this.release = release;
        this.dataDir = dataDir == null ? "" : dataDir;

        setUndecorated(true);
        setBackground(new Color(0, 0, 0, 0));
        setDefaultCloseOperation(DO_NOTHING_ON_CLOSE);
        setSize(540, 396);
        setResizable(false);
        setLocationRelativeTo(owner);

        boolean ar = theme.arabic;

        // Styled rounded dialog surface
        JPanel card = new JPanel(new BorderLayout(0, 14)) {
            @Override
            protected void paintComponent(Graphics g) {
                Graphics2D g2 = (Graphics2D) g.create();
                Theme.enableQuality(g2);
                int w = getWidth();
                int h = getHeight();
                RoundRectangle2D shape = new RoundRectangle2D.Float(1f, 1f, w - 2f, h - 2f, 20f, 20f);

                g2.setColor(theme.dark ? new Color(8, 16, 30, 248) : new Color(252, 253, 255, 252));
                g2.fill(shape);

                // Subtle top accent wash
                int washAlpha = Math.round((theme.dark ? 42 : 24) * (0.35f + 0.65f * theme.glowFactor()));
                g2.setPaint(new RadialGradientPaint(
                        ar ? w * 0.85f : w * 0.15f, 12f, 240f,
                        new float[]{0f, 1f},
                        new Color[]{Theme.withAlpha(theme.accent, washAlpha), Theme.withAlpha(theme.accent, 0)}
                ));
                g2.fill(shape);

                // Glowing border rim
                g2.setStroke(new BasicStroke(1.4f));
                g2.setColor(Theme.withAlpha(theme.accent, theme.dark ? 165 : 130));
                g2.draw(shape);
                g2.dispose();
            }
        };
        card.setOpaque(false);
        card.setBorder(new EmptyBorder(18, 22, 18, 22));

        // 1. Header row (draggable)
        JPanel header = new JPanel(new BorderLayout(10, 0));
        header.setOpaque(false);
        installDrag(header);

        JPanel titleLeft = new JPanel(new FlowLayout(FlowLayout.LEADING, 10, 0));
        titleLeft.setOpaque(false);

        JPanel iconPill = new JPanel(new GridBagLayout()) {
            @Override public Dimension getPreferredSize() { return new Dimension(38, 38); }
            @Override protected void paintComponent(Graphics g) {
                Graphics2D g2 = (Graphics2D) g.create();
                Theme.enableQuality(g2);
                RoundRectangle2D r = new RoundRectangle2D.Float(0, 0, getWidth(), getHeight(), 12, 12);
                g2.setColor(Theme.withAlpha(theme.accent, theme.dark ? 48 : 30));
                g2.fill(r);
                g2.setColor(Theme.withAlpha(theme.accent, 140));
                g2.draw(r);
                g2.dispose();
            }
        };
        iconPill.setOpaque(false);
        iconPill.add(new JLabel(GlassComponents.icon("bell", 18, theme.accent)));

        JLabel titleLbl = GlassComponents.label(
                theme,
                I18n.t(ar, "يتوفر تحديث جديد لـ أوزن ديسكتوب", "New Update Available"),
                18f, true, theme.textPrimary()
        );
        titleLeft.add(iconPill);
        titleLeft.add(titleLbl);

        closeBtn = new GlassComponents.LiquidGlassButton(theme, "", GlassComponents.LiquidGlassButton.Style.GHOST);
        closeBtn.setIcon(GlassComponents.icon("close", 14, theme.textPrimary()));
        closeBtn.addActionListener(e -> tryClose());

        header.add(titleLeft, BorderLayout.CENTER);
        header.add(closeBtn, BorderLayout.LINE_END);

        // 2. Center content (version comparison, subtitle, notes, progress)
        JPanel center = new JPanel(new GridBagLayout());
        center.setOpaque(false);
        int rowIdx = 0;

        // Version comparison bar
        JPanel verBar = new JPanel(new FlowLayout(FlowLayout.LEADING, 8, 2));
        verBar.setOpaque(false);
        verBar.add(GlassComponents.badge(theme, I18n.bidi("v" + release.currentVersion()), theme.textMuted()));
        verBar.add(versionArrow(ar, theme.accent));
        verBar.add(GlassComponents.badge(theme, I18n.bidi("v" + release.latestVersion()), theme.accent));
        if (release.setupSize() > 0) {
            verBar.add(GlassComponents.badge(theme, I18n.bidi(I18n.formatBytes(release.setupSize())), theme.success()));
        }
        addRow(center, verBar, rowIdx++, 8);

        JLabel subLbl = GlassComponents.label(
                theme,
                I18n.t(ar,
                        "نسختك الحالية غير محدّثة. هل تريد تنزيل الإصدار الأحدث وتثبيته الآن؟",
                        "Your installed version is outdated. Download and install the latest version now?"),
                13.5f, false, theme.textSecondary()
        );
        addRow(center, subLbl, rowIdx++, 10);

        JLabel notesHdr = GlassComponents.label(
                theme,
                I18n.t(ar, "ملاحظات الإصدار", "What's New"),
                12.5f, true, theme.textPrimary()
        );
        notesHdr.setBorder(new EmptyBorder(0, 2, 4, 2));
        addRow(center, notesHdr, rowIdx++, 0);

        String rawNotes = release.releaseNotes() == null || release.releaseNotes().isBlank()
                ? I18n.t(ar, "يتوفر إصدار جديد يتضمن تحسينات وإصلاحات على GitHub.", "A new release with improvements and fixes is available on GitHub.")
                : release.releaseNotes().trim();
        JTextArea notesArea = new JTextArea(rawNotes);
        notesArea.setEditable(false);
        notesArea.setLineWrap(true);
        notesArea.setWrapStyleWord(true);
        notesArea.setCaretPosition(0);
        notesArea.setFont(theme.font(12.5f));
        notesArea.setForeground(theme.textSecondary());
        notesArea.setBackground(theme.bgInput());
        notesArea.setBorder(new EmptyBorder(10, 12, 10, 12));
        notesArea.applyComponentOrientation(ar ? ComponentOrientation.RIGHT_TO_LEFT : ComponentOrientation.LEFT_TO_RIGHT);

        JScrollPane notesScroll = GlassComponents.wrapScroll(theme, notesArea);
        notesScroll.setPreferredSize(new Dimension(490, 136));
        notesScroll.setBorder(BorderFactory.createLineBorder(theme.borderStrong(), 1));
        GridBagConstraints ngc = new GridBagConstraints();
        ngc.gridx = 0;
        ngc.gridy = rowIdx++;
        ngc.weightx = 1.0;
        ngc.weighty = 1.0;
        ngc.fill = GridBagConstraints.BOTH;
        ngc.insets = new Insets(0, 0, 10, 0);
        center.add(notesScroll, ngc);

        // Download progress area (revealed when Update Now starts)
        progressWrap = new JPanel(new BorderLayout(0, 6));
        progressWrap.setOpaque(false);
        statusLbl = GlassComponents.label(theme, "", 12f, true, theme.accent);
        progressBar = new JProgressBar(0, 100);
        progressBar.setPreferredSize(new Dimension(490, 10));
        progressBar.setForeground(theme.accent);
        progressBar.setBackground(theme.bgInput());
        progressBar.setBorderPainted(false);
        progressWrap.add(statusLbl, BorderLayout.NORTH);
        progressWrap.add(progressBar, BorderLayout.CENTER);
        progressWrap.setVisible(false);
        addRow(center, progressWrap, rowIdx++, 0);

        // 3. Footer actions
        JPanel footer = new JPanel(new BorderLayout(10, 0));
        footer.setOpaque(false);

        laterBtn = new GlassComponents.LiquidGlassButton(
                theme, I18n.t(ar, "لاحقاً", "Later"), GlassComponents.LiquidGlassButton.Style.GHOST);
        laterBtn.addActionListener(e -> tryClose());

        JPanel rightBtns = new JPanel(new FlowLayout(FlowLayout.TRAILING, 8, 0));
        rightBtns.setOpaque(false);

        relPageBtn = new GlassComponents.LiquidGlassButton(
                theme, I18n.t(ar, "صفحة الإصدار", "Release Page"), GlassComponents.LiquidGlassButton.Style.GLASS);
        relPageBtn.setVisible(release.htmlUrl() != null && !release.htmlUrl().isBlank());
        relPageBtn.addActionListener(e ->
                NativeBridge.call(MiniJson.obj("type", "openUrl", "url", release.htmlUrl())));

        updateBtn = new GlassComponents.LiquidGlassButton(
                theme, I18n.t(ar, "تحديث الآن", "Update Now"), GlassComponents.LiquidGlassButton.Style.PRIMARY);
        updateBtn.setIcon(GlassComponents.icon("download", 14, Color.WHITE));
        updateBtn.addActionListener(e -> startUpdate());

        rightBtns.add(relPageBtn);
        rightBtns.add(updateBtn);
        footer.add(laterBtn, BorderLayout.LINE_START);
        footer.add(rightBtns, BorderLayout.LINE_END);

        card.add(header, BorderLayout.NORTH);
        card.add(center, BorderLayout.CENTER);
        card.add(footer, BorderLayout.SOUTH);

        ComponentOrientation orient = ar ? ComponentOrientation.RIGHT_TO_LEFT : ComponentOrientation.LEFT_TO_RIGHT;
        card.applyComponentOrientation(orient);
        setContentPane(card);

        // Esc closes when not downloading
        getRootPane().registerKeyboardAction(
                e -> tryClose(),
                KeyStroke.getKeyStroke(KeyEvent.VK_ESCAPE, 0),
                JComponent.WHEN_IN_FOCUSED_WINDOW
        );
        addWindowListener(new WindowAdapter() {
            @Override public void windowOpened(WindowEvent e) {
                NativeBridge.call(MiniJson.obj("type", "modalState", "open", true));
            }
            @Override public void windowClosing(WindowEvent e) { tryClose(); }
            @Override public void windowClosed(WindowEvent e) { notifyClosedOnce(); }
        });
    }

    /** Builds a standalone preview panel for headless Java2D rendering tests in OuzenUiTests. */
    public static JPanel buildPreviewPanel(Theme theme, UpdateService.CheckResult release) {
        boolean ar = theme.arabic;
        JPanel card = new GlassComponents.GlassCard(theme, 20).highlighted(true);
        card.setLayout(new BorderLayout(0, 12));
        card.setBorder(new EmptyBorder(18, 22, 18, 22));

        JLabel title = GlassComponents.label(
                theme,
                I18n.t(ar, "يتوفر تحديث جديد لـ أوزن ديسكتوب", "New Update Available"),
                18f, true, theme.textPrimary()
        );
        JPanel verBar = new JPanel(new FlowLayout(FlowLayout.LEADING, 8, 2));
        verBar.setOpaque(false);
        verBar.add(GlassComponents.badge(theme, I18n.bidi("v" + release.currentVersion()), theme.textMuted()));
        verBar.add(versionArrow(ar, theme.accent));
        verBar.add(GlassComponents.badge(theme, I18n.bidi("v" + release.latestVersion()), theme.accent));

        JTextArea notes = new JTextArea(release.releaseNotes());
        notes.setEditable(false);
        notes.setLineWrap(true);
        notes.setWrapStyleWord(true);
        notes.setFont(theme.font(12.5f));
        notes.setForeground(theme.textSecondary());
        notes.setBackground(theme.bgInput());
        notes.setBorder(new EmptyBorder(10, 12, 10, 12));

        JPanel footer = new JPanel(new FlowLayout(FlowLayout.TRAILING, 8, 0));
        footer.setOpaque(false);
        footer.add(new GlassComponents.LiquidGlassButton(
                theme, I18n.t(ar, "لاحقاً", "Later"), GlassComponents.LiquidGlassButton.Style.GHOST));
        footer.add(new GlassComponents.LiquidGlassButton(
                theme, I18n.t(ar, "تحديث الآن", "Update Now"), GlassComponents.LiquidGlassButton.Style.PRIMARY));

        JPanel top = new JPanel(new GridLayout(2, 1, 0, 6));
        top.setOpaque(false);
        top.add(title);
        top.add(verBar);

        card.add(top, BorderLayout.NORTH);
        card.add(notes, BorderLayout.CENTER);
        card.add(footer, BorderLayout.SOUTH);
        card.applyComponentOrientation(ar ? ComponentOrientation.RIGHT_TO_LEFT : ComponentOrientation.LEFT_TO_RIGHT);
        return card;
    }

    private void startUpdate() {
        if (downloading) return;
        if (release.setupDownloadUrl() == null || release.setupDownloadUrl().isBlank()) {
            if (release.htmlUrl() != null && !release.htmlUrl().isBlank()) {
                NativeBridge.call(MiniJson.obj("type", "openUrl", "url", release.htmlUrl()));
            }
            return;
        }
        boolean ar = theme.arabic;
        downloading = true;
        updateBtn.setEnabled(false);
        laterBtn.setEnabled(false);
        closeBtn.setEnabled(false);
        progressWrap.setVisible(true);
        statusLbl.setForeground(theme.accent);
        statusLbl.setText(I18n.t(ar,
                "جارٍ تنزيل المثبّت والتحقق من بصمة SHA-256...",
                "Downloading installer & verifying SHA-256..."));
        progressBar.setValue(0);
        revalidate();
        repaint();

        Path updatesDir = Path.of(dataDir.isEmpty() ? "." : dataDir).resolve("updates");
        new SwingWorker<UpdateService.DownloadResult, Integer>() {
            @Override
            protected UpdateService.DownloadResult doInBackground() {
                return updateService.downloadAndVerify(release, updatesDir, pct -> {
                    publish((int) Math.round(pct * 100.0));
                });
            }

            @Override
            protected void process(List<Integer> chunks) {
                if (!chunks.isEmpty()) {
                    int p = chunks.get(chunks.size() - 1);
                    progressBar.setValue(p);
                    statusLbl.setText(I18n.t(ar,
                            "جارٍ تنزيل المثبّت... " + p + "%",
                            "Downloading installer... " + p + "%"));
                }
            }

            @Override
            protected void done() {
                downloading = false;
                try {
                    UpdateService.DownloadResult res = get();
                    if (res.ok()) {
                        progressBar.setValue(100);
                        statusLbl.setForeground(theme.success());
                        statusLbl.setText(I18n.t(ar,
                                "تم التحقق من SHA-256. جارٍ تشغيل الترقية الصامتة...",
                                "SHA-256 verified. Launching silent upgrade..."));
                        MapCompat.checkLaunch(res.filePath().toString(), msg -> {
                            statusLbl.setForeground(theme.danger());
                            statusLbl.setText(msg);
                            reEnableButtons();
                        });
                    } else {
                        statusLbl.setForeground(theme.danger());
                        statusLbl.setText(I18n.t(ar, "فشل التحديث: ", "Update failed: ") + res.error());
                        reEnableButtons();
                    }
                } catch (Exception e) {
                    statusLbl.setForeground(theme.danger());
                    statusLbl.setText(I18n.t(ar, "فشل التحديث: ", "Update failed: ") + e.getMessage());
                    reEnableButtons();
                }
            }
        }.execute();
    }

    private void reEnableButtons() {
        updateBtn.setEnabled(true);
        laterBtn.setEnabled(true);
        closeBtn.setEnabled(true);
    }

    private void tryClose() {
        if (downloading) return;
        dispose();
    }

    private void notifyClosedOnce() {
        if (!disposedNotified) {
            disposedNotified = true;
            NativeBridge.call(MiniJson.obj("type", "modalState", "open", false));
        }
    }

    @Override
    public void dispose() {
        notifyClosedOnce();
        super.dispose();
    }

    private void installDrag(JComponent comp) {
        final Point[] offset = new Point[1];
        comp.addMouseListener(new MouseAdapter() {
            @Override public void mousePressed(MouseEvent e) { offset[0] = e.getPoint(); }
        });
        comp.addMouseMotionListener(new MouseMotionAdapter() {
            @Override public void mouseDragged(MouseEvent e) {
                if (offset[0] == null) return;
                Point screen = e.getLocationOnScreen();
                setLocation(screen.x - offset[0].x, screen.y - offset[0].y);
            }
        });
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

    private static JComponent versionArrow(boolean left, Color color) {
        JComponent arrow = new JComponent() {
            @Override public Dimension getPreferredSize() { return new Dimension(18, 16); }
            @Override protected void paintComponent(Graphics g) {
                Graphics2D g2 = (Graphics2D) g.create();
                Theme.enableQuality(g2);
                g2.setColor(color);
                g2.setStroke(new BasicStroke(1.8f, BasicStroke.CAP_ROUND, BasicStroke.JOIN_ROUND));
                int cy = getHeight() / 2;
                int x1 = 3;
                int x2 = getWidth() - 3;
                g2.drawLine(x1, cy, x2, cy);
                if (left) {
                    g2.drawLine(x1, cy, x1 + 4, cy - 4);
                    g2.drawLine(x1, cy, x1 + 4, cy + 4);
                } else {
                    g2.drawLine(x2, cy, x2 - 4, cy - 4);
                    g2.drawLine(x2, cy, x2 - 4, cy + 4);
                }
                g2.dispose();
            }
        };
        arrow.setOpaque(false);
        return arrow;
    }

    private static final class MapCompat {
        static void checkLaunch(String path, java.util.function.Consumer<String> onErr) {
            java.util.Map<String, Object> launch = NativeBridge.call(MiniJson.obj(
                    "type", "launchInstaller",
                    "path", path
            ));
            if (!MiniJson.bool(launch, "ok", false)) {
                onErr.accept(MiniJson.str(launch, "error", "Failed to launch installer"));
            }
        }
    }
}
