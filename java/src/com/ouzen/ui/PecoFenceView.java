package com.ouzen.ui;

import javax.swing.*;
import javax.swing.border.EmptyBorder;
import java.awt.*;
import java.awt.event.ComponentAdapter;
import java.awt.event.ComponentEvent;
import java.awt.geom.AffineTransform;
import java.awt.geom.RoundRectangle2D;
import java.util.Map;
import java.util.function.Consumer;

/**
 * PecoFence organizer tab. When inactive, displays a frosted preview with a glowing
 * activation gate. When active, reserves an empty DPI-accurate `inlineSlot` and
 * reports its physical pixel client bounds (`pecoBounds`) to Rust so the native
 * restyled PecoFence settings HWND renders cleanly inside Ouzen.
 */
public final class PecoFenceView extends JPanel {
    private final Theme theme;
    private final Consumer<String> onToast;

    private Map<String, Object> pecoStatus = MiniJson.obj();
    private boolean startupEnabled = false;
    private boolean activeTab = false;

    private final JLabel titleLbl;
    private final JLabel statusLbl;
    private final GlassComponents.LiquidGlassButton logsBtn;
    private final GlassComponents.LiquidGlassButton restoreBtn;
    private final GlassComponents.LiquidGlassButton refreshBtn;
    private final GlassComponents.LiquidGlassButton toggleBtn;
    private final GlassComponents.NeonToggleSwitch startupToggle;
    private final JLabel startLbl;
    private final JPanel slotStack = new JPanel(new CardLayout());
    private final JPanel inlineSlot = new JPanel();
    private final FrostedGatePanel frostedGate;

    public PecoFenceView(Theme theme, Consumer<String> onToast) {
        this.theme = theme;
        this.onToast = onToast;
        setOpaque(false);
        setLayout(new BorderLayout(0, 12));
        setBorder(new EmptyBorder(6, 20, 16, 20));

        // Header toolbar (2 clean rows to fit 1008px cleanly)
        GlassComponents.GlassCard header = new GlassComponents.GlassCard(theme, 16);
        header.setLayout(new BorderLayout(0, 8));
        header.setBorder(new EmptyBorder(12, 16, 12, 16));

        JPanel info = new JPanel();
        info.setOpaque(false);
        info.setLayout(new BoxLayout(info, BoxLayout.Y_AXIS));
        titleLbl = GlassComponents.label(theme, "", 19f, true, theme.textPrimary());
        titleLbl.setAlignmentX(Component.LEFT_ALIGNMENT);
        statusLbl = GlassComponents.label(theme, "", 12.5f, false, theme.textSecondary());
        statusLbl.setAlignmentX(Component.LEFT_ALIGNMENT);
        info.add(titleLbl);
        info.add(Box.createVerticalStrut(2));
        info.add(statusLbl);

        JPanel bottomRow = new JPanel(new BorderLayout(10, 0));
        bottomRow.setOpaque(false);

        JPanel launchPair = new JPanel(new FlowLayout(FlowLayout.LEADING, 8, 2));
        launchPair.setOpaque(false);
        startLbl = GlassComponents.label(theme, "", 12f, false, theme.textSecondary());
        startupToggle = new GlassComponents.NeonToggleSwitch(theme, false, on -> {
            startupEnabled = on;
            NativeBridge.call(MiniJson.obj("type", "setPecoStartup", "enabled", on));
        });
        launchPair.add(startLbl);
        launchPair.add(startupToggle);

        JPanel controls = new JPanel(new FlowLayout(FlowLayout.TRAILING, 8, 0));
        controls.setOpaque(false);
        logsBtn = new GlassComponents.LiquidGlassButton(theme, "", GlassComponents.LiquidGlassButton.Style.GLASS);
        logsBtn.addActionListener(e -> NativeBridge.call("openPecoLogFolder"));
        restoreBtn = new GlassComponents.LiquidGlassButton(theme, "", GlassComponents.LiquidGlassButton.Style.GLASS);
        restoreBtn.addActionListener(e -> NativeBridge.call("pecoRestore"));
        refreshBtn = new GlassComponents.LiquidGlassButton(theme, "", GlassComponents.LiquidGlassButton.Style.GLASS);
        refreshBtn.addActionListener(e -> {
            Map<String, Object> r = NativeBridge.call("pecoRefresh");
            if (MiniJson.bool(r, "ok", false) && MiniJson.getObj(r, "data") != null) {
                updateStatus(MiniJson.getObj(r, "data"));
            }
        });
        toggleBtn = new GlassComponents.LiquidGlassButton(theme, "", GlassComponents.LiquidGlassButton.Style.PRIMARY);
        toggleBtn.addActionListener(e -> {
            boolean active = MiniJson.bool(pecoStatus, "active", false);
            NativeBridge.call(active ? "pecoStop" : "pecoStart");
        });

        controls.add(logsBtn);
        controls.add(restoreBtn);
        controls.add(refreshBtn);
        controls.add(toggleBtn);

        bottomRow.add(launchPair, BorderLayout.LINE_START);
        bottomRow.add(controls, BorderLayout.LINE_END);

        header.add(info, BorderLayout.NORTH);
        header.add(bottomRow, BorderLayout.SOUTH);
        add(header, BorderLayout.NORTH);

        // Slot container switching between frosted gate and native HWND hole
        slotStack.setOpaque(false);
        frostedGate = new FrostedGatePanel();
        inlineSlot.setOpaque(true);
        inlineSlot.setBackground(new Color(0x06, 0x0C, 0x16));
        slotStack.add(frostedGate, "gate");
        slotStack.add(inlineSlot, "inline");
        add(slotStack, BorderLayout.CENTER);

        ComponentAdapter boundsWatcher = new ComponentAdapter() {
            @Override public void componentResized(ComponentEvent e) { reportBounds(); }
            @Override public void componentMoved(ComponentEvent e) { reportBounds(); }
            @Override public void componentShown(ComponentEvent e) { reportBounds(); }
            @Override public void componentHidden(ComponentEvent e) { reportBounds(); }
        };
        inlineSlot.addComponentListener(boundsWatcher);
        addComponentListener(boundsWatcher);

        rebuildTexts();
    }

    public void hydrate(Map<String, Object> data) {
        Map<String, Object> st = MiniJson.getObj(data, "state");
        if (st != null) startupEnabled = MiniJson.bool(st, "pecofenceStartup", false);
        Map<String, Object> p = MiniJson.getObj(data, "peco");
        if (p != null) pecoStatus = p;
        rebuildTexts();
    }

    public void updateStatus(Map<String, Object> p) {
        if (p != null) {
            this.pecoStatus = p;
            rebuildTexts();
            reportBounds();
        }
    }

    public void setTabActive(boolean active) {
        this.activeTab = active;
        rebuildTexts();
        reportBounds();
    }

    public void refreshTheme() {
        rebuildTexts();
        frostedGate.repaint();
    }

    public void reportBounds() {
        boolean ready = MiniJson.bool(pecoStatus, "ready", false);
        if (!activeTab || !ready || !inlineSlot.isShowing() || inlineSlot.getWidth() < 40 || inlineSlot.getHeight() < 40) {
            NativeBridge.call(MiniJson.obj("type", "pecoBounds", "visible", false, "x", 0, "y", 0, "width", 0, "height", 0));
            return;
        }
        Window win = SwingUtilities.getWindowAncestor(inlineSlot);
        if (win == null) return;
        try {
            Point slotOnScreen = inlineSlot.getLocationOnScreen();
            Point winOnScreen = win.getLocationOnScreen();
            GraphicsConfiguration gc = win.getGraphicsConfiguration();
            AffineTransform tx = gc != null ? gc.getDefaultTransform() : new AffineTransform();
            double sx = tx.getScaleX() <= 0 ? 1.0 : tx.getScaleX();
            double sy = tx.getScaleY() <= 0 ? 1.0 : tx.getScaleY();
            int x = (int) Math.round((slotOnScreen.x - winOnScreen.x) * sx);
            int y = (int) Math.round((slotOnScreen.y - winOnScreen.y) * sy);
            int w = (int) Math.round(inlineSlot.getWidth() * sx);
            int h = (int) Math.round(inlineSlot.getHeight() * sy);
            NativeBridge.call(MiniJson.obj(
                    "type", "pecoBounds", "visible", true,
                    "x", x, "y", y, "width", w, "height", h
            ));
        } catch (IllegalComponentStateException ignored) {}
    }

    private void rebuildTexts() {
        setComponentOrientation(theme.arabic ? ComponentOrientation.RIGHT_TO_LEFT : ComponentOrientation.LEFT_TO_RIGHT);
        boolean ar = theme.arabic;
        boolean avail = MiniJson.bool(pecoStatus, "available", false);
        boolean active = MiniJson.bool(pecoStatus, "active", false);
        boolean ready = MiniJson.bool(pecoStatus, "ready", false);
        boolean attached = MiniJson.bool(pecoStatus, "inlineAttached", false);
        String msg = MiniJson.str(pecoStatus, "activationMessage", "");

        titleLbl.setText(I18n.t(ar, "منظّم سطح المكتب بيكو فنس", "PecoFence Desktop Organizer"));
        titleLbl.setFont(theme.bold(20f));
        titleLbl.setForeground(theme.textPrimary());
        startLbl.setText(I18n.t(ar, "مع التشغيل", "On Launch"));
        startupToggle.setSelected(startupEnabled, false);

        String stText;
        if (!avail) {
            stText = I18n.t(ar, "ملفات محرك PecoFence غير مكتملة.", "PecoFence engine files are incomplete.");
        } else if (active && attached) {
            stText = I18n.t(ar, "متصل ويعرض إعدادات بيكو فنس المنسّقة داخل أوزن.", "Connected — restyled PecoFence settings attached inline.");
        } else if (active && ready) {
            stText = I18n.t(ar, "المحرك جاهز، جارٍ تحميل واجهة الإعدادات المدمجة...", "Engine ready, attaching inline settings surface...");
        } else if (active) {
            stText = I18n.t(ar, "جارٍ تشغيل محرك بيكو فنس...", "Starting PecoFence engine...");
        } else if (!msg.isEmpty()) {
            stText = msg;
        } else {
            stText = I18n.t(ar, "الإعدادات جاهزة وتظهر هنا مباشرة بعد تفعيل المحرك.", "Settings appear cleanly here right after activating the engine.");
        }
        statusLbl.setText(stText);
        statusLbl.setFont(theme.font(12.5f));
        statusLbl.setForeground(active && ready ? theme.success() : theme.textSecondary());

        logsBtn.setText(I18n.t(ar, "السجلات", "Logs"));
        logsBtn.setIcon(GlassComponents.icon("folder", 13, theme.textPrimary()));
        restoreBtn.setText(I18n.t(ar, "استعادة", "Restore"));
        refreshBtn.setText(I18n.t(ar, "تحديث", "Refresh"));
        toggleBtn.setText(active ? I18n.t(ar, "إيقاف المحرك", "Stop Engine") : I18n.t(ar, "تفعيل بيكو فنس", "Activate PecoFence"));
        toggleBtn.setStyle(active ? GlassComponents.LiquidGlassButton.Style.DANGER : GlassComponents.LiquidGlassButton.Style.PRIMARY);
        toggleBtn.setEnabled(avail);

        ((CardLayout) slotStack.getLayout()).show(slotStack, ready ? "inline" : "gate");
        slotStack.revalidate();
        frostedGate.refresh();
        applyComponentOrientation(ar ? ComponentOrientation.RIGHT_TO_LEFT : ComponentOrientation.LEFT_TO_RIGHT);
    }

    /** Blurred/frosted architectural preview shown until PecoFence is activated. */
    private final class FrostedGatePanel extends GlassComponents.GlassCard {
        private final GlassComponents.LiquidGlassButton cta;
        private final JLabel gateTitle;
        private final JLabel gateDesc;

        FrostedGatePanel() {
            super(PecoFenceView.this.theme, 18);
            setLayout(new GridBagLayout());

            GlassComponents.GlassCard gateBox = new GlassComponents.GlassCard(PecoFenceView.this.theme, 20)
                    .highlighted(true)
                    .elevated(true);
            gateBox.setLayout(new BoxLayout(gateBox, BoxLayout.Y_AXIS));
            gateBox.setBorder(new EmptyBorder(26, 36, 26, 36));

            gateTitle = GlassComponents.label(theme, "", 20f, true, theme.textPrimary());
            gateTitle.setAlignmentX(Component.CENTER_ALIGNMENT);
            gateDesc = GlassComponents.label(theme, "", 13f, false, theme.textSecondary());
            gateDesc.setAlignmentX(Component.CENTER_ALIGNMENT);

            cta = new GlassComponents.LiquidGlassButton(theme, "", GlassComponents.LiquidGlassButton.Style.PRIMARY);
            cta.setAlignmentX(Component.CENTER_ALIGNMENT);
            cta.addActionListener(e -> {
                Map<String, Object> r = NativeBridge.call("pecoStart");
                if (!MiniJson.bool(r, "ok", false)) {
                    onToast.accept(MiniJson.str(r, "error", "Failed to start PecoFence"));
                }
            });

            gateBox.add(new JLabel(GlassComponents.icon("logo", 40, theme.accent)) {{ setAlignmentX(CENTER_ALIGNMENT); }});
            gateBox.add(Box.createVerticalStrut(12));
            gateBox.add(gateTitle);
            gateBox.add(Box.createVerticalStrut(6));
            gateBox.add(gateDesc);
            gateBox.add(Box.createVerticalStrut(18));
            gateBox.add(cta);
            add(gateBox);
            refresh();
        }

        void refresh() {
            boolean ar = theme.arabic;
            boolean avail = MiniJson.bool(pecoStatus, "available", false);
            gateTitle.setText(I18n.t(ar, "واجهة بيكو فنس المنسّقة", "Restyled PecoFence Settings"));
            gateDesc.setText(I18n.t(ar,
                    "تصميم Brex الزجاجي مع ألوان أوزن — فعّل المحرك لإظهار الإعدادات الحقيقية هنا.",
                    "Brex Obsidian glass skin synced with Ouzen — activate the engine to reveal live settings."));
            cta.setText(I18n.t(ar, "تفعيل بيكو فنس الآن", "Activate PecoFence Now"));
            cta.setEnabled(avail);
            repaint();
        }

        @Override
        protected void paintComponent(Graphics g) {
            super.paintComponent(g);
            Graphics2D g2 = (Graphics2D) g.create();
            Theme.enableQuality(g2);
            int w = getWidth();
            int h = getHeight();
            // Stylized frosted skeleton silhouette of PecoFence settings behind the gate
            g2.setColor(theme.dark ? new Color(255, 255, 255, 10) : new Color(15, 23, 42, 10));
            int sbW = 200;
            g2.fill(new RoundRectangle2D.Float(24, 24, sbW, h - 48, 16, 16));
            for (int i = 0; i < 6; i++) {
                g2.setColor(i == 0 ? Theme.withAlpha(theme.accent, 34)
                        : (theme.dark ? new Color(255, 255, 255, 14) : new Color(15, 23, 42, 14)));
                g2.fillRoundRect(40, 52 + i * 44, sbW - 32, 30, 12, 12);
            }
            int cx = 24 + sbW + 20;
            int cw = Math.max(120, w - cx - 24);
            for (int row = 0; row < 3; row++) {
                g2.setColor(theme.dark ? new Color(255, 255, 255, 12) : new Color(15, 23, 42, 10));
                g2.fillRoundRect(cx, 24 + row * 124, cw, 106, 16, 16);
                g2.setColor(theme.dark ? new Color(255, 255, 255, 20) : new Color(15, 23, 42, 18));
                g2.fillRoundRect(cx + 20, 48 + row * 124, Math.min(220, cw - 60), 14, 7, 7);
                g2.fillRoundRect(cx + 20, 74 + row * 124, Math.min(340, cw - 60), 10, 5, 5);
                g2.fillRoundRect(cx + 20, 94 + row * 124, Math.min(180, cw - 60), 10, 5, 5);
            }
            // Translucent frost veil
            g2.setColor(theme.dark ? new Color(3, 9, 20, 155) : new Color(241, 245, 249, 175));
            g2.fillRect(1, 1, w - 2, h - 2);
            g2.dispose();
        }
    }
}
