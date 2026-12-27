package com.ouzen.ui;

import javax.imageio.ImageIO;
import java.awt.*;
import java.awt.image.BufferedImage;
import java.io.File;
import java.io.InputStream;
import java.util.Locale;

/**
 * Brex Obsidian + Subtle Neon + Liquid Glass theme tokens and bundled Harmattan font loader.
 */
public final class Theme {
    public static final String[] ACCENT_PRESETS = {
            "#FF5900", // Brex Orange
            "#3B82F6", // Neon Blue
            "#10B981", // Emerald
            "#8B5CF6", // Violet
            "#EC4899", // Rose
            "#06B6D4", // Cyan
            "#F59E0B", // Amber
    };

    private static Font fontRegularBase;
    private static Font fontBoldBase;
    private static Font monoBase;
    private static BufferedImage logoImage;
    private static boolean assetsLoaded;

    public boolean dark = true;
    public boolean arabic = true;
    public String accentHex = "#FF5900";
    public Color accent = new Color(0xFF, 0x59, 0x00);
    public int neonIntensity = 55; // 0..100
    public String motionMode = "smooth"; // smooth | snappy | reduced

    public void apply(MapLikeGetter getter) {
        this.dark = !"light".equalsIgnoreCase(getter.str("theme", "dark"));
        this.arabic = !"en".equalsIgnoreCase(getter.str("language", "ar"));
        setAccent(getter.str("accentColor", "#FF5900"));
        this.neonIntensity = Math.max(0, Math.min(100, getter.intVal("neonIntensity", 55)));
        this.motionMode = getter.str("motionMode", "smooth").toLowerCase(Locale.ROOT);
    }

    public interface MapLikeGetter {
        String str(String key, String fallback);
        int intVal(String key, int fallback);
    }

    public void applyMap(java.util.Map<String, Object> state) {
        if (state == null) return;
        apply(new MapLikeGetter() {
            @Override public String str(String key, String fallback) { return MiniJson.str(state, key, fallback); }
            @Override public int intVal(String key, int fallback) { return MiniJson.intVal(state, key, fallback); }
        });
    }

    public void setAccent(String hex) {
        Color parsed = parseHex(hex, new Color(0xFF, 0x59, 0x00));
        this.accent = parsed;
        this.accentHex = String.format("#%02X%02X%02X", parsed.getRed(), parsed.getGreen(), parsed.getBlue());
    }

    public static Color parseHex(String hex, Color fallback) {
        if (hex == null) return fallback;
        String clean = hex.trim();
        if (clean.startsWith("#")) clean = clean.substring(1);
        if (clean.length() != 6) return fallback;
        try {
            int rgb = Integer.parseInt(clean, 16);
            return new Color((rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
        } catch (NumberFormatException e) {
            return fallback;
        }
    }

    public static String toHex(Color c) {
        return String.format("#%02X%02X%02X", c.getRed(), c.getGreen(), c.getBlue());
    }

    public static Color withAlpha(Color c, int alpha) {
        return new Color(c.getRed(), c.getGreen(), c.getBlue(), Math.max(0, Math.min(255, alpha)));
    }

    public float glowFactor() {
        return neonIntensity / 100f;
    }

    public int transitionDurationMs() {
        return switch (motionMode) {
            case "reduced" -> 0;
            case "snappy" -> 150;
            default -> 260;
        };
    }

    public Color bgRoot() { return dark ? new Color(0x03, 0x09, 0x14) : new Color(0xF1, 0xF5, 0xF9); }
    public Color bgDeep() { return dark ? new Color(0x06, 0x0D, 0x1A) : new Color(0xE8, 0xEE, 0xF6); }
    public Color bgCard() { return dark ? new Color(0x0C, 0x17, 0x2A, 224) : new Color(0xFF, 0xFF, 0xFF, 238); }
    public Color bgCardElevated() { return dark ? new Color(0x11, 0x1F, 0x36, 235) : new Color(0xFF, 0xFF, 0xFF, 250); }
    public Color bgGlass() { return dark ? new Color(255, 255, 255, 16) : new Color(15, 23, 42, 12); }
    public Color bgGlassHover() { return dark ? new Color(255, 255, 255, 28) : new Color(15, 23, 42, 22); }
    public Color bgInput() { return dark ? new Color(0x07, 0x10, 0x1E, 230) : new Color(0xF8, 0xFA, 0xFC); }
    public Color borderSubtle() { return dark ? new Color(255, 255, 255, 24) : new Color(15, 23, 42, 26); }
    public Color borderStrong() { return dark ? new Color(255, 255, 255, 44) : new Color(15, 23, 42, 48); }
    public Color textPrimary() { return dark ? new Color(0xF1, 0xF5, 0xF9) : new Color(0x0F, 0x17, 0x2A); }
    public Color textSecondary() { return dark ? new Color(0x94, 0xA3, 0xB8) : new Color(0x47, 0x55, 0x69); }
    public Color textMuted() { return dark ? new Color(0x64, 0x74, 0x8B) : new Color(0x64, 0x74, 0x8B); }
    public Color success() { return dark ? new Color(0x10, 0xB9, 0x81) : new Color(0x05, 0x96, 0x69); }
    public Color danger() { return dark ? new Color(0xEF, 0x44, 0x44) : new Color(0xDC, 0x26, 0x26); }
    public Color warning() { return dark ? new Color(0xF5, 0x9E, 0x0B) : new Color(0xD9, 0x77, 0x06); }

    public Color accentGlow(int maxAlpha) {
        int a = Math.round(maxAlpha * (0.2f + 0.8f * glowFactor()));
        return withAlpha(accent, a);
    }

    public static synchronized void ensureAssetsLoaded() {
        if (assetsLoaded) return;
        assetsLoaded = true;
        fontRegularBase = loadFontResource("/Fonts/Harmattan-Regular.ttf", "Assets/Fonts/Harmattan-Regular.ttf", Font.PLAIN);
        fontBoldBase = loadFontResource("/Fonts/Harmattan-Bold.ttf", "Assets/Fonts/Harmattan-Bold.ttf", Font.BOLD);
        monoBase = new Font(Font.MONOSPACED, Font.PLAIN, 12);
        try (InputStream is = Theme.class.getResourceAsStream("/Ouzen.png")) {
            if (is != null) {
                logoImage = ImageIO.read(is);
            } else {
                File f = new File("Assets/Ouzen.png");
                if (f.isFile()) logoImage = ImageIO.read(f);
            }
        } catch (Exception ignored) {}
    }

    private static Font loadFontResource(String resource, String diskFallback, int style) {
        try (InputStream is = Theme.class.getResourceAsStream(resource)) {
            if (is != null) {
                Font f = Font.createFont(Font.TRUETYPE_FONT, is);
                GraphicsEnvironment.getLocalGraphicsEnvironment().registerFont(f);
                return f;
            }
        } catch (Exception ignored) {}
        try {
            File f = new File(diskFallback);
            if (f.isFile()) {
                Font font = Font.createFont(Font.TRUETYPE_FONT, f);
                GraphicsEnvironment.getLocalGraphicsEnvironment().registerFont(font);
                return font;
            }
        } catch (Exception ignored) {}
        return new Font("SansSerif", style, 14);
    }

    public Font font(float size) {
        ensureAssetsLoaded();
        // Harmattan renders Arabic gracefully slightly larger than Latin sans fonts
        float adj = arabic ? size + 2f : size;
        return fontRegularBase.deriveFont(Font.PLAIN, adj);
    }

    public Font bold(float size) {
        ensureAssetsLoaded();
        float adj = arabic ? size + 2f : size;
        return fontBoldBase.deriveFont(Font.BOLD, adj);
    }

    public Font mono(float size) {
        ensureAssetsLoaded();
        return monoBase.deriveFont(Font.PLAIN, size);
    }

    public static BufferedImage logo() {
        ensureAssetsLoaded();
        return logoImage;
    }

    public static void enableQuality(Graphics2D g2) {
        g2.setRenderingHint(RenderingHints.KEY_ANTIALIASING, RenderingHints.VALUE_ANTIALIAS_ON);
        g2.setRenderingHint(RenderingHints.KEY_TEXT_ANTIALIASING, RenderingHints.VALUE_TEXT_ANTIALIAS_ON);
        g2.setRenderingHint(RenderingHints.KEY_RENDERING, RenderingHints.VALUE_RENDER_QUALITY);
        g2.setRenderingHint(RenderingHints.KEY_FRACTIONALMETRICS, RenderingHints.VALUE_FRACTIONALMETRICS_ON);
        g2.setRenderingHint(RenderingHints.KEY_INTERPOLATION, RenderingHints.VALUE_INTERPOLATION_BICUBIC);
    }
}
