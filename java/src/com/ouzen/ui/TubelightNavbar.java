package com.ouzen.ui;

import javax.swing.*;
import java.awt.*;
import java.awt.event.MouseAdapter;
import java.awt.event.MouseEvent;
import java.awt.geom.RoundRectangle2D;
import java.util.function.Consumer;

/**
 * Java2D Tubelight Navbar inspired by 21st.dev/@ayushmxxn/components/tubelight-navbar.
 * Features a 60fps spring-interpolated sliding pill indicator, crisp top glowing bar,
 * and a 3-layer soft radial overhead light cone.
 */
public final class TubelightNavbar extends JComponent {
    private static final String[] IDS = {"widgets", "smooth", "pecofence", "settings"};
    private static final int[] ICON_IDS = {0, 1, 2, 3};

    private final Theme theme;
    private final Consumer<String> onSelect;
    private int selectedIndex = 0;
    private int hoverIndex = -1;
    private float animX = 0f;
    private float animW = 100f;
    private float targetX = 0f;
    private float targetW = 100f;
    private boolean initializedBounds = false;
    private Timer animTimer;

    public TubelightNavbar(Theme theme, Consumer<String> onSelect) {
        this.theme = theme;
        this.onSelect = onSelect;
        setOpaque(false);
        setCursor(Cursor.getPredefinedCursor(Cursor.HAND_CURSOR));
        setPreferredSize(new Dimension(410, 44));
        setMinimumSize(new Dimension(340, 42));

        MouseAdapter ma = new MouseAdapter() {
            @Override public void mouseMoved(MouseEvent e) {
                int idx = indexAt(e.getX());
                if (idx != hoverIndex) {
                    hoverIndex = idx;
                    repaint();
                }
            }
            @Override public void mouseExited(MouseEvent e) {
                hoverIndex = -1;
                repaint();
            }
            @Override public void mousePressed(MouseEvent e) {
                int idx = indexAt(e.getX());
                if (idx >= 0 && idx < IDS.length) {
                    setActiveTab(IDS[idx], true);
                    if (onSelect != null) onSelect.accept(IDS[idx]);
                }
            }
        };
        addMouseListener(ma);
        addMouseMotionListener(ma);
    }

    public void setActiveTab(String tabId, boolean animate) {
        for (int i = 0; i < IDS.length; i++) {
            if (IDS[i].equals(tabId)) {
                selectedIndex = i;
                break;
            }
        }
        updateTarget();
        if (!animate || "reduced".equals(theme.motionMode) || !initializedBounds) {
            animX = targetX;
            animW = targetW;
            repaint();
            return;
        }
        startAnim();
    }

    public String getActiveTab() {
        return IDS[selectedIndex];
    }

    public void refreshTheme() {
        updateTarget();
        if (!initializedBounds) {
            animX = targetX;
            animW = targetW;
        }
        repaint();
    }

    private int displaySlot(int logicalIndex) {
        return theme.arabic ? (IDS.length - 1 - logicalIndex) : logicalIndex;
    }

    private Rectangle slotRect(int logicalIndex) {
        int pad = 5;
        int availW = Math.max(200, getWidth() - pad * 2);
        int slotW = availW / IDS.length;
        int d = displaySlot(logicalIndex);
        int x = pad + d * slotW;
        int w = (d == IDS.length - 1) ? (getWidth() - pad - x) : slotW;
        return new Rectangle(x, 5, w, Math.max(24, getHeight() - 10));
    }

    private int indexAt(int mx) {
        for (int i = 0; i < IDS.length; i++) {
            Rectangle r = slotRect(i);
            if (mx >= r.x && mx <= r.x + r.width) return i;
        }
        return -1;
    }

    private void updateTarget() {
        if (getWidth() <= 20) return;
        Rectangle r = slotRect(selectedIndex);
        targetX = r.x;
        targetW = r.width;
        if (!initializedBounds) {
            animX = targetX;
            animW = targetW;
            initializedBounds = true;
        }
    }

    private void startAnim() {
        if (animTimer != null && animTimer.isRunning()) return;
        animTimer = new Timer(16, e -> {
            float speed = "snappy".equals(theme.motionMode) ? 0.36f : 0.24f;
            float dx = targetX - animX;
            float dw = targetW - animW;
            animX += dx * speed;
            animW += dw * speed;
            if (Math.abs(dx) < 0.6f && Math.abs(dw) < 0.6f) {
                animX = targetX;
                animW = targetW;
                animTimer.stop();
            }
            repaint();
        });
        animTimer.start();
    }

    @Override
    protected void paintComponent(Graphics g) {
        super.paintComponent(g);
        if (getWidth() < 40 || getHeight() < 20) return;
        updateTarget();
        if (animTimer == null || !animTimer.isRunning()) {
            animX = targetX;
            animW = targetW;
        }

        Graphics2D g2 = (Graphics2D) g.create();
        Theme.enableQuality(g2);

        int h = getHeight();
        int w = getWidth();
        float arc = h;

        // Outer glass pill capsule
        RoundRectangle2D capsule = new RoundRectangle2D.Float(1f, 1f, w - 2f, h - 2f, arc, arc);
        Color trackFill = theme.dark ? new Color(8, 16, 30, 196) : new Color(255, 255, 255, 200);
        g2.setColor(trackFill);
        g2.fill(capsule);

        g2.setStroke(new BasicStroke(1f));
        g2.setColor(theme.borderSubtle());
        g2.draw(capsule);

        // Clip inside capsule for overhead light cone + sliding indicator
        Shape oldClip = g2.getClip();
        g2.clip(capsule);

        float indY = 5f;
        float indH = h - 10f;
        float centerX = animX + animW / 2f;

        // 3-layer soft radial overhead Tubelight cone fading smoothly downward
        float glow = 0.35f + 0.65f * theme.glowFactor();
        Paint coneOuter = new RadialGradientPaint(
                centerX, 2f, Math.max(40f, animW * 0.9f),
                new float[]{0f, 0.55f, 1f},
                new Color[]{
                        Theme.withAlpha(theme.accent, Math.round(78 * glow)),
                        Theme.withAlpha(theme.accent, Math.round(24 * glow)),
                        Theme.withAlpha(theme.accent, 0)
                }
        );
        g2.setPaint(coneOuter);
        g2.fillRect(Math.round(animX - animW * 0.5f), 0, Math.round(animW * 2f), h);

        Paint coneMid = new RadialGradientPaint(
                centerX, 3f, Math.max(24f, animW * 0.5f),
                new float[]{0f, 0.6f, 1f},
                new Color[]{
                        Theme.withAlpha(theme.accent, Math.round(115 * glow)),
                        Theme.withAlpha(theme.accent, Math.round(32 * glow)),
                        Theme.withAlpha(theme.accent, 0)
                }
        );
        g2.setPaint(coneMid);
        g2.fillRect(Math.round(animX - 18), 0, Math.round(animW + 36), Math.round(h * 0.85f));

        // Sliding active pill
        RoundRectangle2D pill = new RoundRectangle2D.Float(animX, indY, animW, indH, indH, indH);
        Color pillTop = theme.dark ? Theme.withAlpha(theme.accent, 42) : Theme.withAlpha(theme.accent, 28);
        Color pillBot = theme.dark ? new Color(255, 255, 255, 14) : new Color(255, 255, 255, 120);
        g2.setPaint(new GradientPaint(0, indY, pillTop, 0, indY + indH, pillBot));
        g2.fill(pill);
        g2.setColor(Theme.withAlpha(theme.accent, theme.dark ? 115 : 95));
        g2.draw(pill);

        // Crisp top Tubelight glowing bar + soft halo
        float barW = Math.max(26f, animW * 0.44f);
        float barX = centerX - barW / 2f;
        Paint barHalo = new RadialGradientPaint(
                centerX, 4f, barW * 0.85f,
                new float[]{0f, 1f},
                new Color[]{Theme.withAlpha(theme.accent, Math.round(190 * glow)), Theme.withAlpha(theme.accent, 0)}
        );
        g2.setPaint(barHalo);
        g2.fillRoundRect(Math.round(barX - 12), 0, Math.round(barW + 24), 12, 8, 8);
        g2.setColor(theme.accent);
        g2.fill(new RoundRectangle2D.Float(barX, 2f, barW, 3.2f, 3f, 3f));
        g2.setColor(new Color(255, 255, 255, 190));
        g2.fill(new RoundRectangle2D.Float(barX + 5f, 2.5f, Math.max(6f, barW - 10f), 1.4f, 2f, 2f));

        g2.setClip(oldClip);

        // Tab labels + icons
        g2.setFont(theme.bold(12.5f));
        FontMetrics fm = g2.getFontMetrics();
        boolean ar = theme.arabic;
        String[] labels = {
                I18n.tabWidgets(ar), I18n.tabSmooth(ar), I18n.tabPeco(ar), I18n.tabSettings(ar)
        };
        for (int i = 0; i < IDS.length; i++) {
            Rectangle r = slotRect(i);
            boolean active = (i == selectedIndex);
            boolean hovered = (i == hoverIndex && !active);
            if (hovered) {
                g2.setColor(theme.dark ? new Color(255, 255, 255, 14) : new Color(15, 23, 42, 10));
                g2.fill(new RoundRectangle2D.Float(r.x + 2, r.y + 1, r.width - 4, r.height - 2, r.height, r.height));
            }
            Color fg = active ? (theme.dark ? Color.WHITE : theme.accent.darker())
                    : hovered ? theme.textPrimary() : theme.textSecondary();
            String text = labels[i];
            int tw = fm.stringWidth(text);
            int iconSize = 14;
            int gap = 6;
            int totalW = iconSize + gap + tw;
            int startX = r.x + (r.width - totalW) / 2;
            int iconY = r.y + (r.height - iconSize) / 2;
            int textX = ar ? startX : (startX + iconSize + gap);
            int iconX = ar ? (startX + tw + gap) : startX;
            int textY = r.y + (r.height + fm.getAscent() - fm.getDescent()) / 2 - (ar ? 1 : 0);

            drawTabIcon(g2, ICON_IDS[i], iconX, iconY, iconSize, active ? theme.accent : fg);
            g2.setColor(fg);
            g2.drawString(text, textX, textY);
        }

        g2.dispose();
    }

    private void drawTabIcon(Graphics2D g2, int iconId, int x, int y, int s, Color c) {
        g2.setColor(c);
        g2.setStroke(new BasicStroke(1.6f, BasicStroke.CAP_ROUND, BasicStroke.JOIN_ROUND));
        switch (iconId) {
            case 0 -> { // Widgets 2x2 grid
                int q = (s - 3) / 2;
                g2.drawRoundRect(x, y, q, q, 2, 2);
                g2.drawRoundRect(x + q + 3, y, q, q, 2, 2);
                g2.drawRoundRect(x, y + q + 3, q, q, 2, 2);
                g2.drawRoundRect(x + q + 3, y + q + 3, q, q, 2, 2);
            }
            case 1 -> { // Smooth pill bar
                g2.drawRoundRect(x, y + s / 2 - 4, s, 8, 8, 8);
                g2.fillOval(x + 3, y + s / 2 - 1, 3, 3);
                g2.fillRoundRect(x + 8, y + s / 2 - 1, s - 11, 2, 2, 2);
            }
            case 2 -> { // PecoFence zones
                g2.drawRoundRect(x, y, s, s, 3, 3);
                g2.drawLine(x + s / 2, y, x + s / 2, y + s);
                g2.drawLine(x + s / 2, y + s / 2, x + s, y + s / 2);
            }
            default -> { // Settings sliders
                g2.drawLine(x + 1, y + 3, x + s - 1, y + 3);
                g2.fillOval(x + 4, y + 1, 5, 5);
                g2.drawLine(x + 1, y + s / 2, x + s - 1, y + s / 2);
                g2.fillOval(x + s - 9, y + s / 2 - 2, 5, 5);
                g2.drawLine(x + 1, y + s - 3, x + s - 1, y + s - 3);
                g2.fillOval(x + 6, y + s - 5, 5, 5);
            }
        }
    }
}
