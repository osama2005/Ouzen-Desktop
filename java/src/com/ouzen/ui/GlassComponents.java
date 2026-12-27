package com.ouzen.ui;

import javax.swing.*;
import javax.swing.border.EmptyBorder;
import javax.swing.plaf.basic.BasicComboBoxUI;
import javax.swing.plaf.basic.BasicScrollBarUI;
import java.awt.*;
import java.awt.event.MouseAdapter;
import java.awt.event.MouseEvent;
import java.awt.geom.GeneralPath;
import java.awt.geom.Path2D;
import java.awt.geom.RoundRectangle2D;
import java.util.Map;
import java.util.function.Consumer;
import java.util.function.IntConsumer;

/**
 * Shared Brex Obsidian + Subtle Neon + Liquid Glass Java2D UI controls,
 * vector icons, and live miniature renderer for all 12 Ouzen desktop widgets.
 */
public final class GlassComponents {
    private GlassComponents() {}

    /** Root ambient canvas with subtle corner neon radial glow and obsidian gradient. */
    public static final class AmbientBackgroundPanel extends JPanel {
        private final Theme theme;

        public AmbientBackgroundPanel(Theme theme) {
            this.theme = theme;
            setOpaque(true);
        }

        @Override
        protected void paintComponent(Graphics g) {
            Graphics2D g2 = (Graphics2D) g.create();
            Theme.enableQuality(g2);
            int w = getWidth();
            int h = getHeight();

            g2.setPaint(new GradientPaint(0, 0, theme.bgRoot(), 0, h, theme.bgDeep()));
            g2.fillRect(0, 0, w, h);

            float glow = 0.25f + 0.75f * theme.glowFactor();
            int a1 = Math.round((theme.dark ? 44 : 22) * glow);
            int a2 = Math.round((theme.dark ? 28 : 14) * glow);

            g2.setPaint(new RadialGradientPaint(
                    w * 0.14f, h * 0.08f, Math.max(260f, w * 0.44f),
                    new float[]{0f, 1f},
                    new Color[]{Theme.withAlpha(theme.accent, a1), Theme.withAlpha(theme.accent, 0)}
            ));
            g2.fillRect(0, 0, w, h);

            Color cool = theme.dark ? new Color(0x3B, 0x82, 0xF6) : new Color(0x60, 0xA5, 0xFA);
            g2.setPaint(new RadialGradientPaint(
                    w * 0.88f, h * 0.86f, Math.max(260f, w * 0.42f),
                    new float[]{0f, 1f},
                    new Color[]{Theme.withAlpha(cool, a2), Theme.withAlpha(cool, 0)}
            ));
            g2.fillRect(0, 0, w, h);

            // Subtle rounded outer frame rim for undecorated window
            g2.setColor(theme.borderStrong());
            g2.setStroke(new BasicStroke(1f));
            g2.drawRect(0, 0, w - 1, h - 1);
            g2.dispose();
        }
    }

    /** Translucent frosted card with top specular inset highlight and optional accent glow border. */
    public static class GlassCard extends JPanel {
        protected final Theme theme;
        protected int radius = 16;
        protected boolean highlighted = false;
        protected boolean elevated = false;
        protected boolean hoverable = false;
        private boolean hovered = false;

        public GlassCard(Theme theme) {
            this(theme, 16);
        }

        public GlassCard(Theme theme, int radius) {
            this.theme = theme;
            this.radius = radius;
            setOpaque(false);
            addMouseListener(new MouseAdapter() {
                @Override public void mouseEntered(MouseEvent e) {
                    if (hoverable) { hovered = true; repaint(); }
                }
                @Override public void mouseExited(MouseEvent e) {
                    if (hoverable) { hovered = false; repaint(); }
                }
            });
        }

        public GlassCard highlighted(boolean h) {
            this.highlighted = h;
            repaint();
            return this;
        }

        public GlassCard elevated(boolean e) {
            this.elevated = e;
            repaint();
            return this;
        }

        public GlassCard hoverable(boolean h) {
            this.hoverable = h;
            return this;
        }

        @Override
        protected void paintComponent(Graphics g) {
            Graphics2D g2 = (Graphics2D) g.create();
            Theme.enableQuality(g2);
            int w = getWidth();
            int h = getHeight();
            RoundRectangle2D shape = new RoundRectangle2D.Float(1f, 1f, w - 2f, h - 2f, radius, radius);

            Color fill = elevated ? theme.bgCardElevated() : theme.bgCard();
            g2.setColor(fill);
            g2.fill(shape);

            if (highlighted || hovered) {
                Paint glow = new GradientPaint(
                        0, 0, Theme.withAlpha(theme.accent, theme.dark ? (highlighted ? 36 : 22) : (highlighted ? 24 : 14)),
                        0, h * 0.55f, new Color(0, 0, 0, 0)
                );
                g2.setPaint(glow);
                g2.fill(shape);
            }

            // Top specular highlight line
            g2.setPaint(new GradientPaint(
                    radius, 2f, new Color(255, 255, 255, 0),
                    w * 0.5f, 2f, new Color(255, 255, 255, theme.dark ? 44 : 130)
            ));
            g2.setStroke(new BasicStroke(1f));
            g2.drawLine(radius, 2, Math.max(radius, w - radius), 2);

            Color border = highlighted
                    ? Theme.withAlpha(theme.accent, 145)
                    : hovered ? Theme.withAlpha(theme.accent, 95) : theme.borderSubtle();
            g2.setColor(border);
            g2.draw(shape);
            g2.dispose();
            super.paintComponent(g);
        }
    }

    /** Pill Liquid Glass button inspired by 21st.dev/@designali-in/components/liquid-glass-button. */
    public static final class LiquidGlassButton extends JButton {
        public enum Style { GLASS, PRIMARY, GHOST, DANGER }

        private final Theme theme;
        private Style style;
        private float hoverAmt = 0f;
        private boolean hovered = false;
        private boolean pressed = false;
        private Timer anim;

        public LiquidGlassButton(Theme theme, String text, Style style) {
            super(text);
            this.theme = theme;
            this.style = style;
            setOpaque(false);
            setContentAreaFilled(false);
            setBorderPainted(false);
            setFocusPainted(false);
            setCursor(Cursor.getPredefinedCursor(Cursor.HAND_CURSOR));
            setFont(theme.bold(12.5f));
            setMargin(new Insets(7, 16, 7, 16));

            addMouseListener(new MouseAdapter() {
                @Override public void mouseEntered(MouseEvent e) { hovered = true; animateTo(1f); }
                @Override public void mouseExited(MouseEvent e) { hovered = false; pressed = false; animateTo(0f); }
                @Override public void mousePressed(MouseEvent e) { pressed = true; repaint(); }
                @Override public void mouseReleased(MouseEvent e) { pressed = false; repaint(); }
            });
        }

        public void setStyle(Style s) {
            this.style = s;
            repaint();
        }

        public void refreshTheme() {
            setFont(theme.bold(12.5f));
            repaint();
        }

        private void animateTo(float target) {
            if ("reduced".equals(theme.motionMode)) {
                hoverAmt = target;
                repaint();
                return;
            }
            if (anim != null) anim.stop();
            anim = new Timer(16, e -> {
                float d = target - hoverAmt;
                hoverAmt += d * 0.28f;
                if (Math.abs(d) < 0.03f) {
                    hoverAmt = target;
                    anim.stop();
                }
                repaint();
            });
            anim.start();
        }

        @Override
        public Dimension getPreferredSize() {
            String txt = getText() == null ? "" : getText();
            if (txt.isEmpty() && getIcon() != null) {
                return new Dimension(34, 34);
            }
            FontMetrics fm = getFontMetrics(theme.bold(12.5f));
            int iconW = getIcon() != null ? (getIcon().getIconWidth() + 6) : 0;
            int w = Math.max(txt.isEmpty() ? 32 : 76, fm.stringWidth(txt) + iconW + 30);
            int h = Math.max(32, fm.getHeight() + 12);
            return new Dimension(w, h);
        }

        @Override
        protected void paintComponent(Graphics g) {
            Graphics2D g2 = (Graphics2D) g.create();
            Theme.enableQuality(g2);
            int w = getWidth();
            int h = getHeight();
            float scaleOffset = pressed ? 1f : 0f;
            RoundRectangle2D pill = new RoundRectangle2D.Float(
                    1f + scaleOffset, 1f + scaleOffset,
                    w - 2f - scaleOffset * 2f, h - 2f - scaleOffset * 2f,
                    h, h
            );

            boolean dis = !isEnabled();
            if (dis) g2.setComposite(AlphaComposite.getInstance(AlphaComposite.SRC_OVER, 0.45f));

            switch (style) {
                case PRIMARY -> {
                    // Ambient outer neon glow on hover
                    if (hoverAmt > 0.02f && !dis) {
                        g2.setColor(Theme.withAlpha(theme.accent, Math.round(45 * hoverAmt * (0.4f + 0.6f * theme.glowFactor()))));
                        g2.fill(new RoundRectangle2D.Float(0, 0, w, h, h, h));
                    }
                    Color c1 = brighten(theme.accent, 0.16f + 0.12f * hoverAmt);
                    Color c2 = darken(theme.accent, 0.14f);
                    g2.setPaint(new GradientPaint(0, 0, c1, 0, h, c2));
                    g2.fill(pill);
                    // Specular liquid top sheen
                    Shape clip = g2.getClip();
                    g2.clip(pill);
                    g2.setPaint(new GradientPaint(0, 0, new Color(255, 255, 255, 95), 0, h * 0.5f, new Color(255, 255, 255, 0)));
                    g2.fillRect(0, 0, w, h / 2);
                    g2.setClip(clip);
                    g2.setColor(new Color(255, 255, 255, 90));
                    g2.setStroke(new BasicStroke(1.1f));
                    g2.draw(pill);
                }
                case DANGER -> {
                    Color d = theme.danger();
                    g2.setPaint(new GradientPaint(0, 0, Theme.withAlpha(d, Math.round(42 + 44 * hoverAmt)),
                            0, h, Theme.withAlpha(d, Math.round(24 + 28 * hoverAmt))));
                    g2.fill(pill);
                    g2.setColor(Theme.withAlpha(d, Math.round(115 + 75 * hoverAmt)));
                    g2.setStroke(new BasicStroke(1f));
                    g2.draw(pill);
                }
                case GHOST -> {
                    if (hoverAmt > 0.01f) {
                        g2.setColor(Theme.withAlpha(theme.dark ? Color.WHITE : new Color(15, 23, 42),
                                Math.round((theme.dark ? 22 : 16) * hoverAmt)));
                        g2.fill(pill);
                    }
                    g2.setColor(Theme.withAlpha(theme.borderSubtle(), Math.round(120 * hoverAmt)));
                    g2.setStroke(new BasicStroke(1f));
                    g2.draw(pill);
                }
                default -> { // Liquid Glass frosted pill
                    Color top = theme.dark
                            ? new Color(255, 255, 255, Math.round(24 + 20 * hoverAmt))
                            : new Color(255, 255, 255, Math.round(215 + 30 * hoverAmt));
                    Color bot = theme.dark
                            ? new Color(255, 255, 255, Math.round(8 + 10 * hoverAmt))
                            : new Color(226, 232, 240, 175);
                    g2.setPaint(new GradientPaint(0, 0, top, 0, h, bot));
                    g2.fill(pill);
                    // Subtle dual specular rim
                    g2.setColor(hovered
                            ? Theme.withAlpha(theme.accent, 145)
                            : (theme.dark ? new Color(255, 255, 255, 52) : new Color(15, 23, 42, 42)));
                    g2.setStroke(new BasicStroke(1.05f));
                    g2.draw(pill);
                    Shape clip = g2.getClip();
                    g2.clip(pill);
                    g2.setPaint(new GradientPaint(0, 1, new Color(255, 255, 255, theme.dark ? 45 : 150),
                            0, h * 0.45f, new Color(255, 255, 255, 0)));
                    g2.fillRect(0, 1, w, h / 2);
                    g2.setClip(clip);
                }
            }

            Color fg = switch (style) {
                case PRIMARY -> Color.WHITE;
                case DANGER -> theme.dark ? new Color(0xFC, 0xA5, 0xA5) : theme.danger();
                default -> theme.textPrimary();
            };
            g2.setFont(theme.bold(12.5f));
            g2.setColor(fg);
            FontMetrics fm = g2.getFontMetrics();
            String txt = getText() == null ? "" : getText();
            int tw = fm.stringWidth(txt);
            int ty = (h + fm.getAscent() - fm.getDescent()) / 2 + Math.round(scaleOffset) - (theme.arabic ? 1 : 0);
            int tx = (w - tw) / 2;
            if (getIcon() != null) {
                int iw = getIcon().getIconWidth();
                int gap = txt.isEmpty() ? 0 : 6;
                int total = iw + gap + tw;
                int sx = (w - total) / 2;
                int ix = theme.arabic ? (sx + tw + gap) : sx;
                tx = theme.arabic ? sx : (sx + iw + gap);
                getIcon().paintIcon(this, g2, ix, (h - getIcon().getIconHeight()) / 2 + Math.round(scaleOffset));
            }
            if (!txt.isEmpty()) g2.drawString(txt, tx, ty);
            g2.dispose();
        }
    }

    /** Animated glowing pill toggle switch. */
    public static final class NeonToggleSwitch extends JComponent {
        private final Theme theme;
        private boolean selected;
        private float pos;
        private Timer anim;
        private Consumer<Boolean> onToggle;

        public NeonToggleSwitch(Theme theme, boolean initial, Consumer<Boolean> onToggle) {
            this.theme = theme;
            this.selected = initial;
            this.pos = initial ? 1f : 0f;
            this.onToggle = onToggle;
            setOpaque(false);
            setCursor(Cursor.getPredefinedCursor(Cursor.HAND_CURSOR));
            setPreferredSize(new Dimension(46, 26));
            setMinimumSize(new Dimension(46, 26));
            setMaximumSize(new Dimension(46, 26));
            addMouseListener(new MouseAdapter() {
                @Override public void mousePressed(MouseEvent e) {
                    if (!isEnabled()) return;
                    selected = !selected;
                    animateTo(selected ? 1f : 0f);
                    if (NeonToggleSwitch.this.onToggle != null) {
                        NeonToggleSwitch.this.onToggle.accept(selected);
                    }
                }
            });
        }

        public boolean isSelected() { return selected; }

        public void setSelected(boolean s, boolean animate) {
            this.selected = s;
            if (!animate || "reduced".equals(theme.motionMode)) {
                this.pos = s ? 1f : 0f;
                repaint();
            } else {
                animateTo(s ? 1f : 0f);
            }
        }

        private void animateTo(float target) {
            if ("reduced".equals(theme.motionMode)) {
                pos = target;
                repaint();
                return;
            }
            if (anim != null) anim.stop();
            anim = new Timer(16, e -> {
                float d = target - pos;
                pos += d * 0.30f;
                if (Math.abs(d) < 0.02f) {
                    pos = target;
                    anim.stop();
                }
                repaint();
            });
            anim.start();
        }

        @Override
        protected void paintComponent(Graphics g) {
            Graphics2D g2 = (Graphics2D) g.create();
            Theme.enableQuality(g2);
            int w = getWidth();
            int h = getHeight();
            int pad = 2;
            int trackH = h - pad * 2;
            RoundRectangle2D track = new RoundRectangle2D.Float(pad, pad, w - pad * 2, trackH, trackH, trackH);

            Color offBg = theme.dark ? new Color(30, 41, 59, 230) : new Color(203, 213, 225, 255);
            Color bg = blend(offBg, theme.accent, pos);
            if (!isEnabled()) g2.setComposite(AlphaComposite.getInstance(AlphaComposite.SRC_OVER, 0.45f));

            if (pos > 0.1f) {
                g2.setColor(Theme.withAlpha(theme.accent, Math.round(58 * pos * (0.3f + 0.7f * theme.glowFactor()))));
                g2.fill(new RoundRectangle2D.Float(0, 0, w, h, h, h));
            }
            g2.setColor(bg);
            g2.fill(track);
            g2.setColor(pos > 0.5f ? Theme.withAlpha(Color.WHITE, 90) : theme.borderStrong());
            g2.setStroke(new BasicStroke(1f));
            g2.draw(track);

            int knob = trackH - 6;
            float leftX = pad + 3;
            float rightX = w - pad - 3 - knob;
            float kx = theme.arabic ? (rightX - (rightX - leftX) * pos) : (leftX + (rightX - leftX) * pos);
            g2.setColor(Color.WHITE);
            g2.fillOval(Math.round(kx), pad + 3, knob, knob);
            g2.dispose();
        }
    }

    /** Custom glowing slider with smooth dragging. */
    public static final class NeonSlider extends JComponent {
        private final Theme theme;
        private int min;
        private int max;
        private int value;
        private final IntConsumer onChange;
        private final IntConsumer onRelease;

        public NeonSlider(Theme theme, int min, int max, int value, IntConsumer onChange) {
            this(theme, min, max, value, onChange, null);
        }

        public NeonSlider(Theme theme, int min, int max, int value, IntConsumer onChange, IntConsumer onRelease) {
            this.theme = theme;
            this.min = min;
            this.max = max;
            this.value = clamp(value);
            this.onChange = onChange;
            this.onRelease = onRelease;
            setOpaque(false);
            setCursor(Cursor.getPredefinedCursor(Cursor.HAND_CURSOR));
            setPreferredSize(new Dimension(180, 26));
            MouseAdapter ma = new MouseAdapter() {
                @Override public void mousePressed(MouseEvent e) { updateFromX(e.getX(), false); }
                @Override public void mouseDragged(MouseEvent e) { updateFromX(e.getX(), false); }
                @Override public void mouseReleased(MouseEvent e) { updateFromX(e.getX(), true); }
            };
            addMouseListener(ma);
            addMouseMotionListener(ma);
        }

        public int getValue() { return value; }

        public void setValue(int v) {
            this.value = clamp(v);
            repaint();
        }

        private int clamp(int v) { return Math.max(min, Math.min(max, v)); }

        private void updateFromX(int x, boolean release) {
            if (!isEnabled()) return;
            int pad = 10;
            int usable = Math.max(1, getWidth() - pad * 2);
            float t = Math.max(0f, Math.min(1f, (x - pad) / (float) usable));
            if (theme.arabic) t = 1f - t;
            int next = Math.round(min + t * (max - min));
            boolean changed = next != value;
            value = next;
            repaint();
            if (changed && onChange != null) onChange.accept(value);
            if (release && onRelease != null) onRelease.accept(value);
        }

        @Override
        protected void paintComponent(Graphics g) {
            Graphics2D g2 = (Graphics2D) g.create();
            Theme.enableQuality(g2);
            int w = getWidth();
            int h = getHeight();
            int pad = 10;
            int trackY = h / 2 - 3;
            int trackW = Math.max(10, w - pad * 2);
            float t = (value - min) / (float) Math.max(1, max - min);

            g2.setColor(theme.dark ? new Color(255, 255, 255, 28) : new Color(15, 23, 42, 26));
            g2.fillRoundRect(pad, trackY, trackW, 6, 6, 6);

            int fillW = Math.round(trackW * t);
            int fillX = theme.arabic ? (pad + trackW - fillW) : pad;
            g2.setColor(theme.accent);
            g2.fillRoundRect(fillX, trackY, fillW, 6, 6, 6);

            int thumbX = theme.arabic ? fillX : (pad + fillW);
            g2.setColor(Theme.withAlpha(theme.accent, Math.round(90 * (0.3f + 0.7f * theme.glowFactor()))));
            g2.fillOval(thumbX - 11, h / 2 - 11, 22, 22);
            g2.setColor(Color.WHITE);
            g2.fillOval(thumbX - 7, h / 2 - 7, 14, 14);
            g2.setColor(theme.accent);
            g2.setStroke(new BasicStroke(2f));
            g2.drawOval(thumbX - 7, h / 2 - 7, 14, 14);
            g2.dispose();
        }
    }

    /** Segmented pill selector with smooth sliding highlight. */
    public static final class SegmentedControl extends JComponent {
        private final Theme theme;
        private String[] ids;
        private String[] labels;
        private int selected = 0;
        private final Consumer<String> onSelect;

        public SegmentedControl(Theme theme, String[] ids, String[] labels, Consumer<String> onSelect) {
            this.theme = theme;
            this.ids = ids;
            this.labels = labels;
            this.onSelect = onSelect;
            setOpaque(false);
            setCursor(Cursor.getPredefinedCursor(Cursor.HAND_CURSOR));
            setPreferredSize(new Dimension(Math.max(180, ids.length * 98), 36));
            addMouseListener(new MouseAdapter() {
                @Override public void mousePressed(MouseEvent e) {
                    int n = SegmentedControl.this.ids.length;
                    if (n == 0) return;
                    int slotW = Math.max(1, (getWidth() - 6) / n);
                    int d = Math.max(0, Math.min(n - 1, (e.getX() - 3) / slotW));
                    int idx = theme.arabic ? (n - 1 - d) : d;
                    if (idx != selected) {
                        selected = idx;
                        repaint();
                        if (onSelect != null) onSelect.accept(SegmentedControl.this.ids[idx]);
                    }
                }
            });
        }

        public void setOptions(String[] ids, String[] labels, String activeId) {
            this.ids = ids;
            this.labels = labels;
            setSelectedId(activeId);
            setPreferredSize(new Dimension(Math.max(180, ids.length * 102), 36));
            revalidate();
            repaint();
        }

        public void setSelectedId(String id) {
            for (int i = 0; i < ids.length; i++) {
                if (ids[i].equals(id)) {
                    selected = i;
                    break;
                }
            }
            repaint();
        }

        @Override
        protected void paintComponent(Graphics g) {
            if (ids.length == 0) return;
            Graphics2D g2 = (Graphics2D) g.create();
            Theme.enableQuality(g2);
            int w = getWidth();
            int h = getHeight();
            RoundRectangle2D outer = new RoundRectangle2D.Float(1, 1, w - 2, h - 2, h, h);
            g2.setColor(theme.dark ? new Color(6, 13, 26, 220) : new Color(226, 232, 240, 210));
            g2.fill(outer);
            g2.setColor(theme.borderSubtle());
            g2.draw(outer);

            int pad = 3;
            int n = ids.length;
            int sw = (w - pad * 2) / n;
            int d = theme.arabic ? (n - 1 - selected) : selected;
            int sx = pad + d * sw;
            int actW = (d == n - 1) ? (w - pad - sx) : sw;
            RoundRectangle2D pill = new RoundRectangle2D.Float(sx, pad, actW, h - pad * 2, h - pad * 2, h - pad * 2);
            g2.setColor(theme.dark ? Theme.withAlpha(theme.accent, 48) : Color.WHITE);
            g2.fill(pill);
            g2.setColor(Theme.withAlpha(theme.accent, theme.dark ? 150 : 120));
            g2.draw(pill);

            g2.setFont(theme.bold(12f));
            FontMetrics fm = g2.getFontMetrics();
            for (int i = 0; i < n; i++) {
                int dd = theme.arabic ? (n - 1 - i) : i;
                int x = pad + dd * sw;
                int cw = (dd == n - 1) ? (w - pad - x) : sw;
                boolean act = i == selected;
                g2.setColor(act ? (theme.dark ? Color.WHITE : theme.accent.darker()) : theme.textSecondary());
                String txt = labels[i];
                int tx = x + (cw - fm.stringWidth(txt)) / 2;
                int ty = (h + fm.getAscent() - fm.getDescent()) / 2 - (theme.arabic ? 1 : 0);
                g2.drawString(txt, tx, ty);
            }
            g2.dispose();
        }
    }

    /** Row of circular accent swatches with glowing ring around the active color. */
    public static final class ColorSwatchRow extends JPanel {
        private final Theme theme;
        private String activeHex;
        private final Consumer<String> onPick;

        public ColorSwatchRow(Theme theme, String[] presets, String activeHex, Consumer<String> onPick) {
            this.theme = theme;
            this.activeHex = activeHex == null ? "#FF5900" : activeHex.toUpperCase();
            this.onPick = onPick;
            setOpaque(false);
            setLayout(new FlowLayout(FlowLayout.LEADING, 6, 2));
            for (String hex : presets) {
                JComponent dot = new JComponent() {
                    @Override public Dimension getPreferredSize() { return new Dimension(24, 24); }
                    @Override protected void paintComponent(Graphics g) {
                        Graphics2D g2 = (Graphics2D) g.create();
                        Theme.enableQuality(g2);
                        Color c = Theme.parseHex(hex, theme.accent);
                        boolean act = hex.equalsIgnoreCase(ColorSwatchRow.this.activeHex);
                        if (act) {
                            g2.setColor(Theme.withAlpha(c, 95));
                            g2.fillOval(0, 0, 24, 24);
                            g2.setColor(Color.WHITE);
                            g2.setStroke(new BasicStroke(1.8f));
                            g2.drawOval(2, 2, 19, 19);
                        }
                        g2.setColor(c);
                        g2.fillOval(4, 4, 16, 16);
                        g2.dispose();
                    }
                };
                dot.setCursor(Cursor.getPredefinedCursor(Cursor.HAND_CURSOR));
                dot.setToolTipText(hex);
                dot.addMouseListener(new MouseAdapter() {
                    @Override public void mousePressed(MouseEvent e) {
                        setActiveHex(hex);
                        if (onPick != null) onPick.accept(hex);
                    }
                });
                add(dot);
            }
        }

        public void setActiveHex(String hex) {
            this.activeHex = hex == null ? "#FF5900" : hex.toUpperCase();
            repaint();
        }
    }

    /** Sleek styled text input matching Brex Obsidian surfaces. */
    public static JTextField createTextField(Theme theme, String text, int columns) {
        JTextField tf = new JTextField(text, columns);
        tf.setFont(theme.font(13f));
        tf.setForeground(theme.textPrimary());
        tf.setCaretColor(theme.accent);
        tf.setBackground(theme.bgInput());
        tf.setBorder(BorderFactory.createCompoundBorder(
                BorderFactory.createLineBorder(theme.borderStrong(), 1, true),
                new EmptyBorder(5, 10, 5, 10)
        ));
        return tf;
    }

    /** Styled dropdown matching Brex Obsidian/Light theme with vector chevron arrow. */
    public static <T> JComboBox<T> createComboBox(Theme theme, T[] items) {
        JComboBox<T> cb = new JComboBox<>(items);
        cb.setOpaque(false);
        cb.setFont(theme.font(13f));
        cb.setBackground(theme.bgInput());
        cb.setForeground(theme.textPrimary());
        cb.setBorder(BorderFactory.createLineBorder(theme.borderStrong(), 1, true));
        cb.setUI(new BasicComboBoxUI() {
            @Override protected JButton createArrowButton() {
                JButton b = new JButton() {
                    @Override protected void paintComponent(Graphics g) {
                        Graphics2D g2 = (Graphics2D) g.create();
                        Theme.enableQuality(g2);
                        g2.setColor(theme.bgInput());
                        g2.fillRect(0, 0, getWidth(), getHeight());
                        int cx = getWidth() / 2;
                        int cy = getHeight() / 2;
                        g2.setColor(theme.textSecondary());
                        g2.setStroke(new BasicStroke(1.8f, BasicStroke.CAP_ROUND, BasicStroke.JOIN_ROUND));
                        g2.drawLine(cx - 4, cy - 2, cx, cy + 2);
                        g2.drawLine(cx, cy + 2, cx + 4, cy - 2);
                        g2.dispose();
                    }
                };
                b.setOpaque(false);
                b.setContentAreaFilled(false);
                b.setBorderPainted(false);
                b.setFocusPainted(false);
                b.setPreferredSize(new Dimension(28, 28));
                return b;
            }
            @Override public void paintCurrentValueBackground(Graphics g, Rectangle bounds, boolean hasFocus) {
                g.setColor(theme.bgInput());
                g.fillRect(bounds.x, bounds.y, bounds.width, bounds.height);
            }
            @Override public void paintCurrentValue(Graphics g, Rectangle bounds, boolean hasFocus) {
                Graphics2D g2 = (Graphics2D) g.create();
                Theme.enableQuality(g2);
                g2.setColor(theme.bgInput());
                g2.fillRect(bounds.x, bounds.y, bounds.width, bounds.height);
                Object sel = comboBox.getSelectedItem();
                String txt = sel == null ? "" : String.valueOf(sel);
                g2.setFont(theme.font(13f));
                g2.setColor(theme.textPrimary());
                FontMetrics fm = g2.getFontMetrics();
                int tx = theme.arabic
                        ? bounds.x + bounds.width - fm.stringWidth(txt) - 10
                        : bounds.x + 10;
                int ty = bounds.y + (bounds.height + fm.getAscent() - fm.getDescent()) / 2;
                g2.drawString(txt, tx, ty);
                g2.dispose();
            }
        });
        cb.setRenderer(new DefaultListCellRenderer() {
            @Override public Component getListCellRendererComponent(JList<?> list, Object value, int index, boolean isSelected, boolean cellHasFocus) {
                JLabel l = (JLabel) super.getListCellRendererComponent(list, value, index, isSelected, cellHasFocus);
                l.setOpaque(true);
                l.setFont(theme.font(13f));
                l.setBorder(new EmptyBorder(5, 10, 5, 10));
                l.setBackground(isSelected ? Theme.withAlpha(theme.accent, 210) : theme.bgInput());
                l.setForeground(isSelected ? Color.WHITE : theme.textPrimary());
                return l;
            }
        });
        return cb;
    }

    /** Panel that always matches JScrollPane viewport width so RTL/LTR layouts never clip or collapse. */
    public static final class ScrollablePanel extends JPanel implements Scrollable {
        public ScrollablePanel(LayoutManager layout) {
            super(layout);
            setOpaque(false);
        }
        @Override public Dimension getPreferredScrollableViewportSize() { return getPreferredSize(); }
        @Override public int getScrollableUnitIncrement(Rectangle vr, int o, int d) { return 24; }
        @Override public int getScrollableBlockIncrement(Rectangle vr, int o, int d) { return 96; }
        @Override public boolean getScrollableTracksViewportWidth() { return true; }
        @Override public boolean getScrollableTracksViewportHeight() { return false; }
    }

    /** Slim translucent glass scrollbar wrapper. */
    public static JScrollPane wrapScroll(Theme theme, JComponent inner) {
        JScrollPane sp = new JScrollPane(inner);
        sp.setOpaque(false);
        sp.getViewport().setOpaque(false);
        sp.setBorder(null);
        sp.getVerticalScrollBar().setUnitIncrement(24);
        sp.getVerticalScrollBar().setOpaque(false);
        sp.getVerticalScrollBar().setPreferredSize(new Dimension(8, 0));
        sp.getVerticalScrollBar().setUI(new BasicScrollBarUI() {
            @Override protected void configureScrollBarColors() {
                this.thumbColor = theme.dark ? new Color(255, 255, 255, 62) : new Color(15, 23, 42, 62);
                this.trackColor = new Color(0, 0, 0, 0);
            }
            @Override protected JButton createDecreaseButton(int o) { return zeroButton(); }
            @Override protected JButton createIncreaseButton(int o) { return zeroButton(); }
            private JButton zeroButton() {
                JButton b = new JButton();
                b.setPreferredSize(new Dimension(0, 0));
                b.setMinimumSize(new Dimension(0, 0));
                b.setMaximumSize(new Dimension(0, 0));
                return b;
            }
            @Override protected void paintTrack(Graphics g, JComponent c, Rectangle r) {}
            @Override protected void paintThumb(Graphics g, JComponent c, Rectangle r) {
                if (r.isEmpty() || !c.isEnabled()) return;
                Graphics2D g2 = (Graphics2D) g.create();
                Theme.enableQuality(g2);
                g2.setColor(theme.dark ? new Color(255, 255, 255, isThumbRollover() ? 115 : 58)
                        : new Color(15, 23, 42, isThumbRollover() ? 115 : 52));
                g2.fillRoundRect(r.x + 1, r.y + 2, r.width - 2, r.height - 4, 8, 8);
                g2.dispose();
            }
        });
        sp.setHorizontalScrollBarPolicy(ScrollPaneConstants.HORIZONTAL_SCROLLBAR_NEVER);
        return sp;
    }

    public static JLabel label(Theme theme, String text, float size, boolean bold, Color color) {
        JLabel l = new JLabel(text);
        l.setFont(bold ? theme.bold(size) : theme.font(size));
        l.setForeground(color);
        l.setHorizontalAlignment(SwingConstants.LEADING);
        return l;
    }

    public static JComponent badge(Theme theme, String text, Color accent) {
        JComponent c = new JComponent() {
            @Override public Dimension getPreferredSize() {
                FontMetrics fm = getFontMetrics(theme.bold(11f));
                return new Dimension(fm.stringWidth(text) + 20, 24);
            }
            @Override protected void paintComponent(Graphics g) {
                Graphics2D g2 = (Graphics2D) g.create();
                Theme.enableQuality(g2);
                RoundRectangle2D r = new RoundRectangle2D.Float(1, 1, getWidth() - 2, getHeight() - 2, getHeight(), getHeight());
                g2.setColor(Theme.withAlpha(accent, theme.dark ? 38 : 26));
                g2.fill(r);
                g2.setColor(Theme.withAlpha(accent, 130));
                g2.draw(r);
                g2.setFont(theme.bold(11f));
                g2.setColor(theme.dark ? brighten(accent, 0.25f) : accent.darker());
                FontMetrics fm = g2.getFontMetrics();
                g2.drawString(text, (getWidth() - fm.stringWidth(text)) / 2,
                        (getHeight() + fm.getAscent() - fm.getDescent()) / 2 - (theme.arabic ? 1 : 0));
                g2.dispose();
            }
        };
        c.setOpaque(false);
        return c;
    }

    public static Color brighten(Color c, float amount) {
        return new Color(
                Math.min(255, Math.round(c.getRed() + (255 - c.getRed()) * amount)),
                Math.min(255, Math.round(c.getGreen() + (255 - c.getGreen()) * amount)),
                Math.min(255, Math.round(c.getBlue() + (255 - c.getBlue()) * amount))
        );
    }

    public static Color darken(Color c, float amount) {
        return new Color(
                Math.max(0, Math.round(c.getRed() * (1f - amount))),
                Math.max(0, Math.round(c.getGreen() * (1f - amount))),
                Math.max(0, Math.round(c.getBlue() * (1f - amount)))
        );
    }

    public static Color blend(Color a, Color b, float t) {
        float u = 1f - t;
        return new Color(
                Math.round(a.getRed() * u + b.getRed() * t),
                Math.round(a.getGreen() * u + b.getGreen() * t),
                Math.round(a.getBlue() * u + b.getBlue() * t),
                Math.round(a.getAlpha() * u + b.getAlpha() * t)
        );
    }

    /** Crisp vector icon helper for topbar & controls. */
    public static Icon icon(String kind, int size, Color color) {
        return new Icon() {
            @Override public int getIconWidth() { return size; }
            @Override public int getIconHeight() { return size; }
            @Override public void paintIcon(Component c, Graphics g, int x, int y) {
                Graphics2D g2 = (Graphics2D) g.create();
                Theme.enableQuality(g2);
                g2.translate(x, y);
                g2.setColor(color);
                g2.setStroke(new BasicStroke(1.6f, BasicStroke.CAP_ROUND, BasicStroke.JOIN_ROUND));
                int m = size / 2;
                switch (kind) {
                    case "sun" -> {
                        g2.drawOval(m - 3, m - 3, 6, 6);
                        for (int i = 0; i < 8; i++) {
                            double a = i * Math.PI / 4.0;
                            g2.drawLine(m + (int) Math.round(Math.cos(a) * 5), m + (int) Math.round(Math.sin(a) * 5),
                                    m + (int) Math.round(Math.cos(a) * 7), m + (int) Math.round(Math.sin(a) * 7));
                        }
                    }
                    case "moon" -> g2.drawArc(3, 3, size - 6, size - 6, 40, 250);
                    case "globe" -> {
                        g2.drawOval(2, 2, size - 4, size - 4);
                        g2.drawOval(m - 3, 2, 6, size - 4);
                        g2.drawLine(2, m, size - 2, m);
                    }
                    case "eye" -> {
                        g2.drawArc(1, m - 4, size - 2, 12, 20, 140);
                        g2.drawArc(1, m - 8, size - 2, 12, 200, 140);
                        g2.fillOval(m - 2, m - 2, 4, 4);
                    }
                    case "min" -> g2.drawLine(3, m + 2, size - 3, m + 2);
                    case "max" -> g2.drawRoundRect(3, 3, size - 6, size - 6, 2, 2);
                    case "close" -> {
                        g2.drawLine(4, 4, size - 4, size - 4);
                        g2.drawLine(size - 4, 4, 4, size - 4);
                    }
                    case "plus" -> {
                        g2.drawLine(m, 3, m, size - 3);
                        g2.drawLine(3, m, size - 3, m);
                    }
                    case "undo" -> {
                        g2.drawArc(4, 5, size - 8, size - 8, 0, 180);
                        g2.drawLine(4, 5, 2, 9);
                        g2.drawLine(4, 5, 8, 9);
                    }
                    case "redo" -> {
                        g2.drawArc(4, 5, size - 8, size - 8, 0, 180);
                        g2.drawLine(size - 4, 5, size - 2, 9);
                        g2.drawLine(size - 4, 5, size - 8, 9);
                    }
                    case "bell" -> {
                        Path2D p = new Path2D.Float();
                        p.moveTo(4, size - 5);
                        p.lineTo(size - 4, size - 5);
                        p.lineTo(size - 5, m);
                        p.quadTo(m, 1, 5, m);
                        p.closePath();
                        g2.draw(p);
                        g2.fillOval(m - 1, size - 4, 3, 3);
                    }
                    case "download" -> {
                        g2.drawLine(m, 2, m, size - 6);
                        g2.drawLine(m - 4, size - 9, m, size - 5);
                        g2.drawLine(m + 4, size - 9, m, size - 5);
                        g2.drawLine(3, size - 3, size - 3, size - 3);
                    }
                    case "refresh" -> {
                        g2.drawArc(3, 3, size - 6, size - 6, 40, 270);
                        g2.drawLine(size - 3, 3, size - 3, 7);
                        g2.drawLine(size - 7, 7, size - 3, 7);
                    }
                    case "folder" -> {
                        GeneralPath p = new GeneralPath();
                        p.moveTo(2, 5);
                        p.lineTo(6, 5);
                        p.lineTo(8, 7);
                        p.lineTo(size - 2, 7);
                        p.lineTo(size - 2, size - 3);
                        p.lineTo(2, size - 3);
                        p.closePath();
                        g2.draw(p);
                    }
                    case "logo" -> {
                        // Hexagonal Ouzen Prism emblem
                        Polygon hex = new Polygon();
                        for (int i = 0; i < 6; i++) {
                            double a = Math.PI / 6.0 + i * Math.PI / 3.0;
                            hex.addPoint(m + (int) Math.round(Math.cos(a) * (m - 1)),
                                    m + (int) Math.round(Math.sin(a) * (m - 1)));
                        }
                        g2.setColor(Theme.withAlpha(color, 40));
                        g2.fillPolygon(hex);
                        g2.setColor(color);
                        g2.drawPolygon(hex);
                        g2.drawOval(m - 3, m - 3, 6, 6);
                    }
                    default -> g2.drawOval(3, 3, size - 6, size - 6);
                }
                g2.dispose();
            }
        };
    }

    /** Paints live miniature previews of all 12 Ouzen desktop widget kinds. */
    public static final class WidgetPreviewPainter {
        private WidgetPreviewPainter() {}

        public static void paint(
                Graphics2D g2,
                Rectangle box,
                String kind,
                String title,
                Theme theme,
                Map<String, Object> telemetry,
                String widgetAccentHex,
                boolean showChrome) {
            Theme.enableQuality(g2);
            Color wAcc = Theme.parseHex(widgetAccentHex, theme.accent);
            if (showChrome) {
                RoundRectangle2D card = new RoundRectangle2D.Float(box.x, box.y, box.width, box.height, 14, 14);
                g2.setColor(theme.dark ? new Color(10, 20, 36, 224) : new Color(255, 255, 255, 232));
                g2.fill(card);
                g2.setPaint(new GradientPaint(box.x, box.y, Theme.withAlpha(wAcc, theme.dark ? 45 : 22),
                        box.x, box.y + box.height * 0.65f, new Color(0, 0, 0, 0)));
                g2.fill(card);
                g2.setColor(Theme.withAlpha(wAcc, 105));
                g2.setStroke(new BasicStroke(1f));
                g2.draw(card);
            }

            int x = box.x + 12;
            int y = box.y + 10;
            int w = Math.max(40, box.width - 24);
            int h = Math.max(30, box.height - 20);
            boolean ar = theme.arabic;

            String timeStr = MiniJson.str(telemetry, "time", "13:45");
            String dateStr = MiniJson.str(telemetry, ar ? "dateAr" : "dateEn", ar ? "الأحد، 27 ديسمبر" : "Sun, Dec 27");
            int cpu = MiniJson.intVal(telemetry, "cpu", 18);
            int ram = MiniJson.intVal(telemetry, "ram", 38);
            int bat = MiniJson.intVal(telemetry, "battery", 100);
            int disk = MiniJson.intVal(telemetry, "diskUsedPct", 44);
            String nextPrayer = MiniJson.str(telemetry, "nextPrayer", ar ? "العصر" : "Asr");
            String nextIn = MiniJson.str(telemetry, "nextPrayerIn", "01:24:10");

            g2.setFont(theme.bold(10.5f));
            g2.setColor(Theme.withAlpha(wAcc, 220));
            g2.drawString(title, x, y + 10);

            int cy = y + 24;
            int ch = Math.max(20, h - 22);
            switch (kind) {
                case "digital_clock" -> {
                    g2.setFont(theme.bold(Math.min(34f, ch * 0.62f)));
                    g2.setColor(theme.textPrimary());
                    g2.drawString(timeStr, x, cy + ch * 0.58f);
                    g2.setFont(theme.font(11f));
                    g2.setColor(theme.textSecondary());
                    g2.drawString(dateStr, x, cy + ch * 0.90f);
                }
                case "prayer_times" -> {
                    g2.setFont(theme.bold(18f));
                    g2.setColor(theme.textPrimary());
                    g2.drawString(nextPrayer + "  " + nextIn, x, cy + 20);
                    String[] ps = ar ? new String[]{"فجر", "ظهر", "عصر", "مغرب", "عشاء"}
                            : new String[]{"Fajr", "Dhuhr", "Asr", "Magh", "Isha"};
                    int pw = w / 5;
                    g2.setFont(theme.font(9.5f));
                    for (int i = 0; i < 5; i++) {
                        boolean act = (i == 2);
                        g2.setColor(act ? wAcc : theme.textMuted());
                        g2.drawString(ps[i], x + i * pw, cy + ch - 4);
                    }
                }
                case "weekly_calendar" -> {
                    String[] days = ar ? new String[]{"ح", "ن", "ث", "ر", "خ", "ج", "س"}
                            : new String[]{"S", "M", "T", "W", "T", "F", "S"};
                    int cell = Math.max(16, w / 7);
                    g2.setFont(theme.bold(10f));
                    for (int i = 0; i < 7; i++) {
                        int dx = x + i * cell;
                        if (i == 0) {
                            g2.setColor(Theme.withAlpha(wAcc, 210));
                            g2.fillRoundRect(dx, cy + 4, cell - 4, Math.min(34, ch - 6), 8, 8);
                            g2.setColor(Color.WHITE);
                        } else {
                            g2.setColor(theme.textSecondary());
                        }
                        g2.drawString(days[i], dx + 5, cy + 22);
                    }
                }
                case "world_clock" -> {
                    g2.setFont(theme.bold(13f));
                    g2.setColor(theme.textPrimary());
                    g2.drawString((ar ? "القدس " : "Jerusalem ") + timeStr, x, cy + 16);
                    g2.setFont(theme.font(11.5f));
                    g2.setColor(theme.textSecondary());
                    g2.drawString((ar ? "لندن  11:45" : "London    11:45"), x, cy + 36);
                }
                case "system_monitor" -> {
                    drawMetricBar(g2, theme, x, cy + 6, w, "CPU", cpu, wAcc);
                    drawMetricBar(g2, theme, x, cy + 30, w, "RAM", ram, new Color(0x3B, 0x82, 0xF6));
                }
                case "battery" -> {
                    g2.setFont(theme.bold(22f));
                    g2.setColor(theme.textPrimary());
                    g2.drawString(bat + "%", x, cy + 22);
                    drawMetricBar(g2, theme, x, cy + 30, w, ar ? "الطاقة" : "AC", bat, theme.success());
                }
                case "storage" -> {
                    g2.setFont(theme.bold(17f));
                    g2.setColor(theme.textPrimary());
                    g2.drawString(I18n.bidi("C: ") + disk + "%", x, cy + 18);
                    drawMetricBar(g2, theme, x, cy + 28, w, ar ? "مستخدم" : "Used", disk, wAcc);
                }
                case "weather" -> {
                    g2.setColor(new Color(0xF5, 0x9E, 0x0B));
                    g2.fillOval(x + 2, cy + 4, 24, 24);
                    g2.setFont(theme.bold(22f));
                    g2.setColor(theme.textPrimary());
                    g2.drawString("22°C", x + 36, cy + 24);
                    g2.setFont(theme.font(11f));
                    g2.setColor(theme.textSecondary());
                    g2.drawString(ar ? "صافٍ • القدس" : "Clear • Jerusalem", x, cy + 42);
                }
                case "quick_notes" -> {
                    g2.setFont(theme.font(11f));
                    g2.setColor(theme.textSecondary());
                    g2.drawString(ar ? "• مراجعة إصدار أوزن 4.0" : "• Review Ouzen 4.0", x, cy + 14);
                    g2.drawString(ar ? "• تجربة إعدادات Smooth" : "• Tune Smooth settings", x, cy + 32);
                }
                case "focus_timer" -> {
                    g2.setFont(theme.bold(24f));
                    g2.setColor(theme.textPrimary());
                    g2.drawString("25:00", x, cy + 26);
                    g2.setColor(Theme.withAlpha(wAcc, 190));
                    g2.fillRoundRect(x, cy + 34, Math.round(w * 0.65f), 5, 5, 5);
                }
                case "media_player" -> {
                    g2.setColor(Theme.withAlpha(wAcc, 55));
                    g2.fillRoundRect(x, cy + 2, 30, 30, 8, 8);
                    g2.setFont(theme.bold(12f));
                    g2.setColor(theme.textPrimary());
                    g2.drawString(ar ? "موسيقى سطح المكتب" : "Now Playing", x + 38, cy + 16);
                    g2.setFont(theme.font(10.5f));
                    g2.setColor(theme.textSecondary());
                    g2.drawString("◀  ❚❚  ▶", x + 38, cy + 32);
                }
                default -> { // todo_list
                    g2.setFont(theme.font(11f));
                    g2.setColor(theme.textPrimary());
                    g2.drawString("✓ " + (ar ? "تنظيف سطح المكتب" : "Organize desktop"), x, cy + 14);
                    g2.setColor(theme.textSecondary());
                    g2.drawString("○ " + (ar ? "فحص التحديثات" : "Check updates"), x, cy + 32);
                }
            }
        }

        private static void drawMetricBar(Graphics2D g2, Theme theme, int x, int y, int w, String label, int pct, Color c) {
            g2.setFont(theme.bold(10.5f));
            g2.setColor(theme.textSecondary());
            g2.drawString(label, x, y + 8);
            g2.setColor(theme.textPrimary());
            g2.drawString(pct + "%", x + w - 28, y + 8);
            g2.setColor(theme.dark ? new Color(255, 255, 255, 25) : new Color(15, 23, 42, 22));
            g2.fillRoundRect(x, y + 12, w, 5, 5, 5);
            g2.setColor(c);
            g2.fillRoundRect(x, y + 12, Math.round(w * (Math.max(0, Math.min(100, pct)) / 100f)), 5, 5, 5);
        }
    }
}
