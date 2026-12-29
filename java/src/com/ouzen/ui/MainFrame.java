package com.ouzen.ui;

import javax.swing.*;
import javax.swing.border.EmptyBorder;
import java.awt.*;
import java.awt.event.*;
import java.awt.geom.RoundRectangle2D;
import java.util.List;
import java.util.Map;

/**
 * Undecorated Brex Obsidian + Subtle Neon main application frame titled "Ouzen Desktop".
 * Hosts the TubelightNavbar, collapsible GitHub Update Banner, TransitionDeck,
 * bottom toast overlay, in-app window chrome, drag/edge resize, and event pump.
 */
public final class MainFrame extends JFrame {
    private static final int RESIZE_BORDER = 6;

    private final Theme theme = new Theme();
    private final UpdateService updateService = new UpdateService();
    private final Runnable onExitComplete;

    private final GlassComponents.AmbientBackgroundPanel rootPanel;
    private final JPanel topBar = new JPanel(new BorderLayout(12, 0));
    private final JLabel brandTitle;
    private final JLabel brandSub;
    private final TubelightNavbar navbar;
    private final JPanel updateBanner = new JPanel(new BorderLayout(12, 0));
    private final JLabel bannerText;
    private final GlassComponents.LiquidGlassButton bannerBtn;
    private final GlassComponents.LiquidGlassButton updateBadgeBtn;
    private final GlassComponents.LiquidGlassButton themeBtn;
    private final GlassComponents.LiquidGlassButton langBtn;
    private final GlassComponents.LiquidGlassButton eyeBtn;
    private final GlassComponents.LiquidGlassButton minBtn;
    private final GlassComponents.LiquidGlassButton maxBtn;
    private final GlassComponents.LiquidGlassButton closeBtn;
    private final TransitionDeck deck;

    private final WidgetsView widgetsView;
    private final SmoothView smoothView;
    private final PecoFenceView pecoView;
    private final SettingsView settingsView;

    private final JPanel toastOverlay;
    private final JLabel toastLbl;
    private Timer toastTimer;
    private Timer pollTimer;
    private Timer periodicUpdateTimer;

    private boolean closeToTray = true;
    private boolean widgetsVisible = true;
    private boolean autoCheckUpdates = true;
    private boolean maximizedState = false;
    private Rectangle normalBounds;
    private String appVersion = "4.1.0";
    private String dataDir = "";
    private String updateApiUrl = "";
    private UpdateService.CheckResult latestUpdate;
    private String promptedUpdateVersion = "";
    private boolean pendingPromptOnShow = false;
    private boolean checkUiMode = false;
    private UpdatePromptDialog activeUpdateDialog;
    private boolean bannerDismissed = false;
    private boolean exited = false;

    private Map<String, Object> latestPeco = MiniJson.obj();

    public MainFrame(String updateApiUrl, Runnable onExitComplete) {
        super("Ouzen Desktop");
        this.updateApiUrl = updateApiUrl == null ? "" : updateApiUrl;
        this.onExitComplete = onExitComplete;

        setUndecorated(true);
        setDefaultCloseOperation(DO_NOTHING_ON_CLOSE);
        Rectangle maxBounds = GraphicsEnvironment.getLocalGraphicsEnvironment().getMaximumWindowBounds();
        int winW = Math.min(1260, Math.max(960, maxBounds.width - 16));
        int winH = Math.min(760, Math.max(620, maxBounds.height - 16));
        setSize(winW, winH);
        setMinimumSize(new Dimension(900, 600));
        setLocation(
                maxBounds.x + Math.max(0, (maxBounds.width - winW) / 2),
                maxBounds.y + Math.max(0, (maxBounds.height - winH) / 2)
        );
        if (Theme.logo() != null) setIconImage(Theme.logo());

        rootPanel = new GlassComponents.AmbientBackgroundPanel(theme);
        rootPanel.setLayout(new BorderLayout());
        setContentPane(rootPanel);

        // Top bar
        topBar.setOpaque(false);
        topBar.setPreferredSize(new Dimension(0, 60));
        topBar.setBorder(new EmptyBorder(8, 12, 6, 12));
        installWindowDrag(topBar);

        JPanel brandBox = new JPanel(new FlowLayout(FlowLayout.LEADING, 8, 2));
        brandBox.setOpaque(false);
        JLabel logoLbl = new JLabel(GlassComponents.icon("logo", 28, theme.accent));
        JPanel brandText = new JPanel();
        brandText.setOpaque(false);
        brandText.setLayout(new BoxLayout(brandText, BoxLayout.Y_AXIS));
        brandTitle = GlassComponents.label(theme, "أوزن ديسكتوب", 15f, true, theme.textPrimary());
        brandSub = GlassComponents.label(theme, "v4.1.0 • Rust + Java 21", 10f, false, theme.textMuted());
        brandText.add(brandTitle);
        brandText.add(brandSub);
        brandBox.add(logoLbl);
        brandBox.add(brandText);

        navbar = new TubelightNavbar(theme, this::switchTab);
        JPanel navCenter = new JPanel(new GridBagLayout());
        navCenter.setOpaque(false);
        navCenter.add(navbar);

        JPanel utils = new JPanel(new FlowLayout(FlowLayout.TRAILING, 4, 4));
        utils.setOpaque(false);

        updateBadgeBtn = new GlassComponents.LiquidGlassButton(theme, "", GlassComponents.LiquidGlassButton.Style.PRIMARY);
        updateBadgeBtn.setVisible(false);
        updateBadgeBtn.setIcon(GlassComponents.icon("bell", 13, Color.WHITE));
        updateBadgeBtn.addActionListener(e -> {
            if (latestUpdate != null && latestUpdate.updateAvailable()) {
                openUpdatePrompt(latestUpdate, true);
            } else {
                switchTab("settings");
            }
        });

        themeBtn = iconBtn("sun", e -> handleStateResponse(NativeBridge.call("toggleTheme")));
        langBtn = iconBtn("globe", e -> handleStateResponse(NativeBridge.call("toggleLanguage")));
        eyeBtn = iconBtn("eye", e -> handleStateResponse(NativeBridge.call("toggleWidgetsVisible")));

        minBtn = iconBtn("min", e -> {
            setState(Frame.ICONIFIED);
            NativeBridge.call(MiniJson.obj("type", "windowMinimized", "minimized", true));
        });
        maxBtn = iconBtn("max", e -> toggleMaximize());
        closeBtn = iconBtn("close", e -> handleCloseButton());

        utils.add(updateBadgeBtn);
        utils.add(themeBtn);
        utils.add(langBtn);
        utils.add(eyeBtn);
        utils.add(Box.createHorizontalStrut(4));
        utils.add(minBtn);
        utils.add(maxBtn);
        utils.add(closeBtn);

        topBar.add(brandBox, BorderLayout.LINE_START);
        topBar.add(navCenter, BorderLayout.CENTER);
        topBar.add(utils, BorderLayout.LINE_END);

        // Collapsible GitHub update banner
        updateBanner.setOpaque(true);
        updateBanner.setBackground(Theme.withAlpha(theme.accent, 34));
        updateBanner.setBorder(BorderFactory.createCompoundBorder(
                BorderFactory.createMatteBorder(1, 0, 1, 0, Theme.withAlpha(theme.accent, 110)),
                new EmptyBorder(6, 20, 6, 20)
        ));
        updateBanner.setVisible(false);
        bannerText = GlassComponents.label(theme, "", 13f, true, theme.textPrimary());
        bannerBtn = new GlassComponents.LiquidGlassButton(theme, "", GlassComponents.LiquidGlassButton.Style.PRIMARY);
        bannerBtn.addActionListener(e -> {
            if (latestUpdate != null && latestUpdate.updateAvailable()) {
                openUpdatePrompt(latestUpdate, true);
            } else {
                switchTab("settings");
            }
        });
        GlassComponents.LiquidGlassButton dismissBtn = iconBtn("close", e -> {
            bannerDismissed = true;
            updateBanner.setVisible(false);
            revalidate();
        });
        JPanel bannerActions = new JPanel(new FlowLayout(FlowLayout.TRAILING, 8, 0));
        bannerActions.setOpaque(false);
        bannerActions.add(bannerBtn);
        bannerActions.add(dismissBtn);
        updateBanner.add(bannerText, BorderLayout.CENTER);
        updateBanner.add(bannerActions, BorderLayout.LINE_END);

        JPanel northStack = new JPanel();
        northStack.setOpaque(false);
        northStack.setLayout(new BoxLayout(northStack, BoxLayout.Y_AXIS));
        northStack.add(topBar);
        northStack.add(updateBanner);
        rootPanel.add(northStack, BorderLayout.NORTH);

        // Views & TransitionDeck
        widgetsView = new WidgetsView(theme, this::applyHydrate, this::showToast);
        smoothView = new SmoothView(theme, this::applyHydrate, this::showToast);
        pecoView = new PecoFenceView(theme, this::showToast);
        settingsView = new SettingsView(theme, updateService, this::applyHydrate, this::onUpdateChecked, this::showToast);
        settingsView.setUpdateApiUrl(this.updateApiUrl);

        deck = new TransitionDeck(theme);
        deck.addView("widgets", widgetsView);
        deck.addView("smooth", smoothView);
        deck.addView("pecofence", pecoView);
        deck.addView("settings", settingsView);
        rootPanel.add(deck, BorderLayout.CENTER);

        // Floating toast overlay
        toastLbl = GlassComponents.label(theme, "", 13f, true, Color.WHITE);
        toastOverlay = new JPanel(new FlowLayout(FlowLayout.CENTER, 16, 8)) {
            @Override protected void paintComponent(Graphics g) {
                Graphics2D g2 = (Graphics2D) g.create();
                Theme.enableQuality(g2);
                RoundRectangle2D r = new RoundRectangle2D.Float(0, 0, getWidth(), getHeight(), getHeight(), getHeight());
                g2.setColor(theme.dark ? new Color(15, 27, 46, 238) : new Color(15, 23, 42, 235));
                g2.fill(r);
                g2.setColor(Theme.withAlpha(theme.accent, 165));
                g2.draw(r);
                g2.dispose();
            }
        };
        toastOverlay.setOpaque(false);
        toastOverlay.add(toastLbl);
        toastOverlay.setVisible(false);

        JPanel glass = new JPanel(new GridBagLayout());
        glass.setOpaque(false);
        GridBagConstraints gbc = new GridBagConstraints();
        gbc.gridy = 1;
        gbc.weighty = 1;
        gbc.anchor = GridBagConstraints.SOUTH;
        gbc.insets = new Insets(0, 0, 22, 0);
        glass.add(toastOverlay, gbc);
        setGlassPane(glass);
        glass.setVisible(true);

        installEdgeResizer();
        addComponentListener(new ComponentAdapter() {
            @Override public void componentResized(ComponentEvent e) { pecoView.reportBounds(); }
            @Override public void componentMoved(ComponentEvent e) { pecoView.reportBounds(); }
        });
        addWindowListener(new WindowAdapter() {
            @Override public void windowIconified(WindowEvent e) {
                NativeBridge.call(MiniJson.obj("type", "windowMinimized", "minimized", true));
            }
            @Override public void windowDeiconified(WindowEvent e) {
                NativeBridge.call(MiniJson.obj("type", "windowMinimized", "minimized", false));
                pecoView.reportBounds();
                maybeFlushPendingPrompt();
            }
            @Override public void windowClosing(WindowEvent e) { handleCloseButton(); }
        });

        // Poll events pushed by the Rust background thread
        pollTimer = new Timer(100, e -> drainHostEvents());
        pollTimer.start();

        // Periodically re-check GitHub Releases every 6 hours during live sessions
        periodicUpdateTimer = new Timer(6 * 60 * 60 * 1000, e -> {
            if (!checkUiMode && autoCheckUpdates) {
                settingsView.triggerUpdateCheckAsync(false);
            }
        });
        periodicUpdateTimer.setRepeats(true);
    }

    public WidgetsView widgetsView() { return widgetsView; }
    public SmoothView smoothView() { return smoothView; }
    public PecoFenceView pecoView() { return pecoView; }
    public SettingsView settingsView() { return settingsView; }
    public Map<String, Object> latestPeco() { return latestPeco; }
    public UpdateService.CheckResult latestUpdate() { return latestUpdate; }

    public void initialHydrate(boolean autoCheckOnStart) {
        this.checkUiMode = !autoCheckOnStart;
        Map<String, Object> r = NativeBridge.call("hydrate");
        if (MiniJson.bool(r, "ok", false) && MiniJson.getObj(r, "data") != null) {
            applyHydrate(MiniJson.getObj(r, "data"));
        }
        smoothView.loadConfigFromHost();
        settingsView.refreshDiagnosticsAndBackups();
        if (autoCheckOnStart) {
            periodicUpdateTimer.start();
            if (autoCheckUpdates) {
                settingsView.triggerUpdateCheckAsync(false);
            }
        }
    }

    public void dismissUpdateBanner() {
        bannerDismissed = true;
        updateBanner.setVisible(false);
        updateBadgeBtn.setVisible(false);
        revalidate();
        repaint();
    }

    public void clearToast() {
        if (toastTimer != null) toastTimer.stop();
        toastOverlay.setVisible(false);
    }

    public void switchTab(String tab) {
        clearToast();
        Map<String, Object> res = NativeBridge.call(MiniJson.obj("type", "setTab", "tab", tab));
        if (MiniJson.bool(res, "ok", false) && MiniJson.getObj(res, "data") != null) {
            Map<String, Object> data = MiniJson.getObj(res, "data");
            navbar.setActiveTab(tab, true);
            deck.showView(tab, true);
            applyHydrate(data);
            pecoView.setTabActive("pecofence".equals(tab));
            if ("smooth".equals(tab)) smoothView.loadConfigFromHost();
            if ("settings".equals(tab)) settingsView.refreshDiagnosticsAndBackups();
        }
    }

    public void applyHydrate(Map<String, Object> data) {
        if (data == null) return;
        appVersion = MiniJson.str(data, "appVersion", appVersion);
        dataDir = MiniJson.str(data, "dataDir", dataDir);
        Map<String, Object> st = MiniJson.getObj(data, "state");
        boolean prevAr = theme.arabic;
        boolean prevDark = theme.dark;
        String prevAcc = theme.accentHex;
        int prevNeon = theme.neonIntensity;
        String prevMot = theme.motionMode;

        if (st != null) {
            theme.applyMap(st);
            closeToTray = MiniJson.bool(st, "closeToTray", true);
            widgetsVisible = MiniJson.bool(st, "widgetsVisible", true);
            autoCheckUpdates = MiniJson.bool(st, "autoCheckUpdates", true);
            String tab = MiniJson.str(st, "activeTab", "widgets");
            navbar.setActiveTab(tab, false);
            if (!tab.equals(deck.currentKey())) {
                deck.showView(tab, false);
                pecoView.setTabActive("pecofence".equals(tab));
            }
        }
        Map<String, Object> p = MiniJson.getObj(data, "peco");
        if (p != null) latestPeco = p;

        boolean lookChanged = prevAr != theme.arabic || prevDark != theme.dark
                || !prevAcc.equals(theme.accentHex) || prevNeon != theme.neonIntensity
                || !prevMot.equals(theme.motionMode);

        widgetsView.hydrate(data);
        smoothView.hydrate(data);
        pecoView.hydrate(data);
        settingsView.hydrate(data);

        if (lookChanged) {
            refreshChrome();
            widgetsView.refreshTheme();
            smoothView.refreshTheme();
            pecoView.refreshTheme();
            settingsView.refreshTheme();
        } else {
            refreshChrome();
        }
    }

    private void onUpdateChecked(UpdateService.CheckResult res, boolean fromManualCheck) {
        this.latestUpdate = res;
        boolean avail = res != null && res.ok() && res.updateAvailable();
        updateBadgeBtn.setVisible(avail);
        if (avail) {
            updateBadgeBtn.setText("v" + res.latestVersion());
            bannerText.setText(I18n.t(theme.arabic,
                    "تحديث جديد متوفر: " + I18n.bidi("v" + res.latestVersion()) + " (الحالي " + I18n.bidi("v" + appVersion) + ")",
                    "Update available: v" + res.latestVersion() + " (current v" + appVersion + ")"));
            bannerBtn.setText(I18n.t(theme.arabic, "تحديث الآن", "Update Now"));
            if (!bannerDismissed) updateBanner.setVisible(true);

            // Proactively ask the user to update when an outdated version is detected
            if (!checkUiMode && (fromManualCheck || !res.latestVersion().equals(promptedUpdateVersion))) {
                boolean shown = isVisible() && (getExtendedState() & Frame.ICONIFIED) == 0;
                if (shown) {
                    promptedUpdateVersion = res.latestVersion();
                    pendingPromptOnShow = false;
                    SwingUtilities.invokeLater(() -> openUpdatePrompt(res, true));
                } else {
                    pendingPromptOnShow = true;
                }
            }
        } else {
            updateBanner.setVisible(false);
            pendingPromptOnShow = false;
        }
        refreshChrome();
        revalidate();
        repaint();
    }

    private void maybeFlushPendingPrompt() {
        if (!checkUiMode && pendingPromptOnShow && latestUpdate != null && latestUpdate.updateAvailable()) {
            pendingPromptOnShow = false;
            promptedUpdateVersion = latestUpdate.latestVersion();
            UpdateService.CheckResult snap = latestUpdate;
            SwingUtilities.invokeLater(() -> openUpdatePrompt(snap, true));
        }
    }

    private void openUpdatePrompt(UpdateService.CheckResult res, boolean modal) {
        if (res == null || !res.ok() || !res.updateAvailable()) return;
        if (activeUpdateDialog != null && activeUpdateDialog.isShowing()) {
            activeUpdateDialog.toFront();
            return;
        }
        UpdatePromptDialog dlg = new UpdatePromptDialog(this, theme, updateService, res, dataDir, modal);
        activeUpdateDialog = dlg;
        dlg.addWindowListener(new WindowAdapter() {
            @Override public void windowClosed(WindowEvent e) {
                if (activeUpdateDialog == dlg) activeUpdateDialog = null;
            }
        });
        dlg.setVisible(true);
    }

    /** Non-modal preview helper used exclusively by CI screenshot verification. */
    public void showUpdatePromptForCheck(UpdateService.CheckResult res) {
        openUpdatePrompt(res, false);
    }

    public void closeUpdatePrompt() {
        if (activeUpdateDialog != null) {
            activeUpdateDialog.dispose();
            activeUpdateDialog = null;
        }
    }

    private void refreshChrome() {
        boolean ar = theme.arabic;
        ComponentOrientation orient = ar ? ComponentOrientation.RIGHT_TO_LEFT : ComponentOrientation.LEFT_TO_RIGHT;
        rootPanel.applyComponentOrientation(orient);
        updateBanner.setBackground(Theme.withAlpha(theme.accent, theme.dark ? 42 : 28));
        brandTitle.setText(I18n.appTitle(ar));
        brandTitle.setFont(theme.bold(15f));
        brandTitle.setForeground(theme.textPrimary());
        brandSub.setText(I18n.bidi("v" + appVersion) + " • " + I18n.editionBadge(ar));
        brandSub.setFont(theme.font(10f));
        brandSub.setForeground(theme.textMuted());
        themeBtn.setIcon(GlassComponents.icon(theme.dark ? "sun" : "moon", 15, theme.textPrimary()));
        langBtn.setIcon(GlassComponents.icon("globe", 15, theme.textPrimary()));
        eyeBtn.setIcon(GlassComponents.icon("eye", 15, widgetsVisible ? theme.accent : theme.textMuted()));
        minBtn.setIcon(GlassComponents.icon("min", 15, theme.textPrimary()));
        maxBtn.setIcon(GlassComponents.icon("max", 14, theme.textPrimary()));
        closeBtn.setIcon(GlassComponents.icon("close", 14, theme.textPrimary()));
        navbar.refreshTheme();
        rootPanel.revalidate();
        rootPanel.repaint();
    }

    private void handleStateResponse(Map<String, Object> res) {
        if (MiniJson.bool(res, "ok", false) && MiniJson.getObj(res, "data") != null) {
            applyHydrate(MiniJson.getObj(res, "data"));
        }
    }

    private void drainHostEvents() {
        List<Object> list = NativeBridge.drainEvents();
        for (Object item : list) {
            Map<String, Object> evt = MiniJson.asObj(item);
            if (evt == null) continue;
            String kind = MiniJson.str(evt, "event", "");
            switch (kind) {
                case "hydrate" -> applyHydrate(MiniJson.getObj(evt, "data"));
                case "telemetry" -> widgetsView.updateTelemetry(MiniJson.getObj(evt, "data"));
                case "peco" -> {
                    Map<String, Object> p = MiniJson.getObj(evt, "data");
                    if (p != null) {
                        latestPeco = p;
                        pecoView.updateStatus(p);
                    }
                }
                case "smooth" -> smoothView.updateStatus(MiniJson.getObj(evt, "data"));
                case "toast" -> showToast(MiniJson.str(evt, "data", ""));
                case "showWindow" -> {
                    setVisible(true);
                    setState(Frame.NORMAL);
                    setAlwaysOnTop(true);
                    toFront();
                    requestFocus();
                    setAlwaysOnTop(false);
                    NativeBridge.call(MiniJson.obj("type", "windowMinimized", "minimized", false));
                    pecoView.reportBounds();
                    maybeFlushPendingPrompt();
                }
                case "exit" -> exitNow();
                default -> {}
            }
        }
    }

    public void showToast(String msg) {
        if (msg == null || msg.isBlank()) return;
        toastLbl.setText(msg);
        toastLbl.setFont(theme.bold(13f));
        toastOverlay.setVisible(true);
        toastOverlay.revalidate();
        if (toastTimer != null) toastTimer.stop();
        toastTimer = new Timer(3200, e -> toastOverlay.setVisible(false));
        toastTimer.setRepeats(false);
        toastTimer.start();
    }

    private void toggleMaximize() {
        if (!maximizedState) {
            normalBounds = getBounds();
            Rectangle maxBounds = GraphicsEnvironment.getLocalGraphicsEnvironment().getMaximumWindowBounds();
            setBounds(maxBounds);
            maximizedState = true;
        } else {
            if (normalBounds != null) setBounds(normalBounds);
            maximizedState = false;
        }
        pecoView.reportBounds();
    }

    private void handleCloseButton() {
        if (!closeToTray) {
            exitNow();
        } else {
            NativeBridge.call(MiniJson.obj("type", "windowMinimized", "minimized", true));
            setVisible(false);
        }
    }

    public synchronized void exitNow() {
        if (exited) return;
        exited = true;
        if (pollTimer != null) pollTimer.stop();
        if (periodicUpdateTimer != null) periodicUpdateTimer.stop();
        if (toastTimer != null) toastTimer.stop();
        closeUpdatePrompt();
        dispose();
        if (onExitComplete != null) onExitComplete.run();
    }

    private GlassComponents.LiquidGlassButton iconBtn(String iconName, ActionListener al) {
        GlassComponents.LiquidGlassButton b = new GlassComponents.LiquidGlassButton(
                theme, "", GlassComponents.LiquidGlassButton.Style.GHOST);
        b.setIcon(GlassComponents.icon(iconName, 15, theme.textPrimary()));
        b.addActionListener(al);
        return b;
    }

    private void installWindowDrag(JComponent comp) {
        final Point[] offset = new Point[1];
        comp.addMouseListener(new MouseAdapter() {
            @Override public void mousePressed(MouseEvent e) {
                if (e.getClickCount() == 2) {
                    toggleMaximize();
                    return;
                }
                offset[0] = e.getPoint();
            }
        });
        comp.addMouseMotionListener(new MouseMotionAdapter() {
            @Override public void mouseDragged(MouseEvent e) {
                if (maximizedState || offset[0] == null) return;
                Point screen = e.getLocationOnScreen();
                setLocation(screen.x - offset[0].x, screen.y - offset[0].y);
            }
        });
    }

    private void installEdgeResizer() {
        MouseAdapter resizer = new MouseAdapter() {
            private int mode = 0;
            private Point startScreen;
            private Rectangle startBounds;

            private int hitEdge(Point p) {
                int m = 0;
                if (p.x < RESIZE_BORDER) m |= 1;
                if (p.x > getWidth() - RESIZE_BORDER) m |= 2;
                if (p.y < RESIZE_BORDER) m |= 4;
                if (p.y > getHeight() - RESIZE_BORDER) m |= 8;
                return m;
            }

            @Override public void mouseMoved(MouseEvent e) {
                int h = hitEdge(e.getPoint());
                int c = switch (h) {
                    case 1, 2 -> Cursor.E_RESIZE_CURSOR;
                    case 4, 8 -> Cursor.S_RESIZE_CURSOR;
                    case 5 -> Cursor.NW_RESIZE_CURSOR;
                    case 6 -> Cursor.NE_RESIZE_CURSOR;
                    case 9 -> Cursor.SW_RESIZE_CURSOR;
                    case 10 -> Cursor.SE_RESIZE_CURSOR;
                    default -> Cursor.DEFAULT_CURSOR;
                };
                setCursor(Cursor.getPredefinedCursor(c));
            }

            @Override public void mousePressed(MouseEvent e) {
                mode = hitEdge(e.getPoint());
                startScreen = e.getLocationOnScreen();
                startBounds = getBounds();
            }

            @Override public void mouseDragged(MouseEvent e) {
                if (mode == 0 || maximizedState || startBounds == null) return;
                int dx = e.getLocationOnScreen().x - startScreen.x;
                int dy = e.getLocationOnScreen().y - startScreen.y;
                Rectangle b = new Rectangle(startBounds);
                Dimension min = getMinimumSize();
                if ((mode & 2) != 0) b.width = Math.max(min.width, startBounds.width + dx);
                if ((mode & 8) != 0) b.height = Math.max(min.height, startBounds.height + dy);
                if ((mode & 1) != 0) {
                    int nw = Math.max(min.width, startBounds.width - dx);
                    b.x = startBounds.x + (startBounds.width - nw);
                    b.width = nw;
                }
                if ((mode & 4) != 0) {
                    int nh = Math.max(min.height, startBounds.height - dy);
                    b.y = startBounds.y + (startBounds.height - nh);
                    b.height = nh;
                }
                setBounds(b);
            }
        };
        rootPanel.addMouseListener(resizer);
        rootPanel.addMouseMotionListener(resizer);
    }
}
