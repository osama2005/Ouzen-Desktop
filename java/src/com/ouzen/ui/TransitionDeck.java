package com.ouzen.ui;

import javax.swing.*;
import java.awt.*;
import java.awt.image.BufferedImage;
import java.util.LinkedHashMap;
import java.util.Map;

/**
 * Directional slide + alpha cross-fade deck powered by offscreen BufferedImage snapshots
 * so nested Brex glass views transition smoothly at 60fps.
 */
public final class TransitionDeck extends JPanel {
    private final Theme theme;
    private final Map<String, JComponent> views = new LinkedHashMap<>();
    private final Map<String, Integer> order = new LinkedHashMap<>();
    private String currentKey;
    private BufferedImage fromImg;
    private BufferedImage toImg;
    private float progress = 1f;
    private int direction = 1;
    private long startMs;
    private int durationMs;
    private Timer timer;
    private final CardLayout layout = new CardLayout();

    public TransitionDeck(Theme theme) {
        this.theme = theme;
        setOpaque(false);
        setLayout(layout);
    }

    public void addView(String key, JComponent comp) {
        order.put(key, views.size());
        views.put(key, comp);
        add(comp, key);
        if (currentKey == null) {
            currentKey = key;
            layout.show(this, key);
        }
    }

    public String currentKey() {
        return currentKey;
    }

    public void showView(String key, boolean animate) {
        if (key == null || !views.containsKey(key) || key.equals(currentKey)) return;
        int dur = animate ? theme.transitionDurationMs() : 0;
        int w = getWidth();
        int h = getHeight();
        if (dur <= 0 || w < 20 || h < 20 || !isShowing()) {
            currentKey = key;
            layout.show(this, key);
            stopTimer();
            revalidate();
            repaint();
            return;
        }

        int oldIdx = order.getOrDefault(currentKey, 0);
        int newIdx = order.getOrDefault(key, 0);
        direction = (newIdx >= oldIdx ? 1 : -1) * (theme.arabic ? -1 : 1);

        fromImg = snapshot(views.get(currentKey), w, h);
        currentKey = key;
        layout.show(this, key);
        doLayout();
        JComponent next = views.get(key);
        next.setSize(w, h);
        next.validate();
        toImg = snapshot(next, w, h);

        durationMs = dur;
        startMs = System.currentTimeMillis();
        progress = 0f;
        stopTimer();
        timer = new Timer(16, e -> {
            float t = (System.currentTimeMillis() - startMs) / (float) durationMs;
            if (t >= 1f) {
                progress = 1f;
                fromImg = null;
                toImg = null;
                stopTimer();
            } else {
                // Cubic ease-out
                float inv = 1f - t;
                progress = 1f - inv * inv * inv;
            }
            repaint();
        });
        timer.start();
    }

    private void stopTimer() {
        if (timer != null) {
            timer.stop();
            timer = null;
        }
    }

    private static BufferedImage snapshot(JComponent comp, int w, int h) {
        BufferedImage img = new BufferedImage(w, h, BufferedImage.TYPE_INT_ARGB);
        Graphics2D g2 = img.createGraphics();
        comp.printAll(g2);
        g2.dispose();
        return img;
    }

    @Override
    public void paint(Graphics g) {
        if (progress < 1f && fromImg != null && toImg != null) {
            Graphics2D g2 = (Graphics2D) g.create();
            int travel = 36;
            int outOffset = Math.round(-direction * travel * progress);
            int inOffset = Math.round(direction * travel * (1f - progress));

            g2.setComposite(AlphaComposite.getInstance(AlphaComposite.SRC_OVER, 1f - progress));
            g2.drawImage(fromImg, outOffset, 0, null);
            g2.setComposite(AlphaComposite.getInstance(AlphaComposite.SRC_OVER, progress));
            g2.drawImage(toImg, inOffset, 0, null);
            g2.dispose();
            return;
        }
        super.paint(g);
    }
}
