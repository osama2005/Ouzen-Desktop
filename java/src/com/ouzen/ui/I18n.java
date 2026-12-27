package com.ouzen.ui;

/**
 * Bilingual AR/EN dictionary with Unicode bidi isolation helper (`\u2066...\u2069`).
 */
public final class I18n {
    private I18n() {}

    public static String t(boolean ar, String arText, String enText) {
        return ar ? arText : enText;
    }

    /** Isolates LTR tokens (versions, paths like C:, coordinates, URLs) inside RTL Arabic strings. */
    public static String bidi(String ltr) {
        return "\u2066" + ltr + "\u2069";
    }

    public static String tabWidgets(boolean ar) { return ar ? "الودجت" : "Widgets"; }
    public static String tabSmooth(boolean ar) { return ar ? "Smooth" : "Smooth"; }
    public static String tabPeco(boolean ar) { return ar ? "بيكو فنس" : "PecoFence"; }
    public static String tabSettings(boolean ar) { return ar ? "الإعدادات" : "Settings"; }

    public static String subGallery(boolean ar) { return ar ? "معرض الودجت" : "Gallery"; }
    public static String subEditor(boolean ar) { return ar ? "المحرر والتخطيط" : "Editor & Layout"; }

    public static String appTitle(boolean ar) { return ar ? "أوزن ديسكتوب" : "Ouzen Desktop"; }
    public static String editionBadge(boolean ar) { return ar ? "راست + جافا 21" : "Rust + Java 21"; }

    public static String formatBytes(long bytes) {
        if (bytes < 1024) return bytes + " B";
        if (bytes < 1024 * 1024) return String.format("%.1f KB", bytes / 1024.0);
        return String.format("%.1f MB", bytes / (1024.0 * 1024.0));
    }
}
