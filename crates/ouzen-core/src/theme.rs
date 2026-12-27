use crate::json::Json;

#[derive(Debug, Clone, Copy, PartialEq, Eq, Default)]
pub enum ThemeMode {
    #[default]
    Dark,
    Light,
}

impl ThemeMode {
    pub fn as_str(self) -> &'static str {
        match self {
            Self::Dark => "dark",
            Self::Light => "light",
        }
    }

    pub fn from_str(s: &str) -> Self {
        if s.eq_ignore_ascii_case("light") {
            Self::Light
        } else {
            Self::Dark
        }
    }

    pub fn is_light(self) -> bool {
        self == Self::Light
    }
}

#[derive(Debug, Clone, Copy, PartialEq, Eq, Default)]
pub enum Language {
    #[default]
    Ar,
    En,
}

impl Language {
    pub fn as_str(self) -> &'static str {
        match self {
            Self::Ar => "ar",
            Self::En => "en",
        }
    }

    pub fn from_str(s: &str) -> Self {
        if s.eq_ignore_ascii_case("en") {
            Self::En
        } else {
            Self::Ar
        }
    }

    pub fn is_ar(self) -> bool {
        self == Self::Ar
    }
}

#[derive(Debug, Clone, Copy, PartialEq, Eq, Default)]
pub enum MotionMode {
    #[default]
    Smooth,
    Snappy,
    Reduced,
}

impl MotionMode {
    pub fn as_str(self) -> &'static str {
        match self {
            Self::Smooth => "smooth",
            Self::Snappy => "snappy",
            Self::Reduced => "reduced",
        }
    }

    pub fn from_str(s: &str) -> Self {
        match s.trim().to_ascii_lowercase().as_str() {
            "snappy" => Self::Snappy,
            "reduced" => Self::Reduced,
            _ => Self::Smooth,
        }
    }

    pub fn is_reduced(self) -> bool {
        self == Self::Reduced
    }
}

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub struct BrexPalette {
    pub background: &'static str,
    pub band: &'static str,
    pub surface: &'static str,
    pub elevated: &'static str,
    pub border: &'static str,
    pub text: &'static str,
    pub muted: &'static str,
    pub accent: &'static str,
    pub accent_hover: &'static str,
    pub on_accent: &'static str,
    pub glow_color: &'static str,
    pub glow_intensity: u32,
}

pub const BREX_DARK: BrexPalette = BrexPalette {
    background: "#000710",
    band: "#000000",
    surface: "#0B1018",
    elevated: "#15191E",
    border: "#42578A",
    text: "#FCFCFD",
    muted: "#8B8D98",
    accent: "#FF5900",
    accent_hover: "#FF6A18",
    on_accent: "#FFFFFF",
    glow_color: "#FF5900",
    glow_intensity: 55,
};

pub const BREX_LIGHT: BrexPalette = BrexPalette {
    background: "#FCFCFD",
    band: "#FFFFFF",
    surface: "#F9F9FB",
    elevated: "#F3F3F7",
    border: "#CBD5E1",
    text: "#15191E",
    muted: "#60646C",
    accent: "#FF5900",
    accent_hover: "#FF6A18",
    on_accent: "#FFFFFF",
    glow_color: "#FF5900",
    glow_intensity: 28,
};

pub const ACCENT_SWATCHES: &[&str] = &[
    "#FF5900", "#FF7A2F", "#42578A", "#3B82F6", "#10B981", "#FCFCFD",
];

pub fn palette(mode: ThemeMode) -> &'static BrexPalette {
    match mode {
        ThemeMode::Dark => &BREX_DARK,
        ThemeMode::Light => &BREX_LIGHT,
    }
}

pub fn valid_hex_color(s: &str) -> bool {
    let b = s.as_bytes();
    b.len() == 7 && b[0] == b'#' && b[1..].iter().all(u8::is_ascii_hexdigit)
}

/// Builds the exact WM_COPYDATA (dwData = 0x4F555A53) skin JSON payload expected
/// by the embedded PecoFence engine, synced to Settings accent/glow/motion.
pub fn pecofence_skin_json(
    mode: ThemeMode,
    lang: Language,
    accent: &str,
    glow_intensity: u32,
    reduce_motion: bool,
) -> String {
    let p = palette(mode);
    let font = if lang.is_ar() { "Harmattan" } else { "Segoe UI" };
    let clean_accent = if valid_hex_color(accent) {
        accent
    } else {
        p.accent
    };
    let on_acc = if clean_accent.eq_ignore_ascii_case("#FCFCFD") {
        "#0B1018"
    } else {
        p.on_accent
    };
    let mut obj = Json::object();
    obj.set("light", Json::Bool(mode.is_light()));
    obj.set("background", Json::String(p.background.into()));
    obj.set("surface", Json::String(p.surface.into()));
    obj.set("elevated", Json::String(p.elevated.into()));
    obj.set("border", Json::String(p.border.into()));
    obj.set("text", Json::String(p.text.into()));
    obj.set("muted", Json::String(p.muted.into()));
    obj.set("accent", Json::String(clean_accent.into()));
    obj.set("primary", Json::String(clean_accent.into()));
    obj.set("onPrimary", Json::String(on_acc.into()));
    obj.set("onAccent", Json::String(on_acc.into()));
    obj.set("bodyFont", Json::String(font.into()));
    obj.set("headingFont", Json::String(font.into()));
    obj.set("scale", Json::Number(100.0));
    obj.set("radius", Json::Number(12.0));
    obj.set("reduceMotion", Json::Bool(reduce_motion));
    obj.set("contrast", Json::Bool(false));
    obj.set("glowColor", Json::String(clean_accent.into()));
    obj.set("glowIntensity", Json::Number(glow_intensity.min(100) as f64));
    obj.to_json_string()
}

pub fn parse_hex_rgb(hex: &str) -> (u8, u8, u8) {
    let clean = hex.trim().trim_start_matches('#');
    if clean.len() == 6 {
        if let (Ok(r), Ok(g), Ok(b)) = (
            u8::from_str_radix(&clean[0..2], 16),
            u8::from_str_radix(&clean[2..4], 16),
            u8::from_str_radix(&clean[4..6], 16),
        ) {
            return (r, g, b);
        }
    }
    (0xFF, 0x59, 0x00)
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::json;

    #[test]
    fn skin_payload_fits_copydata_limit_and_respects_custom_settings() {
        for mode in [ThemeMode::Dark, ThemeMode::Light] {
            for lang in [Language::Ar, Language::En] {
                let raw = pecofence_skin_json(mode, lang, "#3B82F6", 72, true);
                assert!(raw.len() <= 2048, "skin payload too large: {}", raw.len());
                let parsed = json::parse(&raw).expect("valid skin json");
                assert_eq!(parsed.get_bool("light"), Some(mode.is_light()));
                assert_eq!(parsed.get_str("accent"), Some("#3B82F6"));
                assert_eq!(parsed.get_str("glowColor"), Some("#3B82F6"));
                assert_eq!(parsed.get_u32("glowIntensity"), Some(72));
                assert_eq!(parsed.get_bool("reduceMotion"), Some(true));
                assert_eq!(
                    parsed.get_str("bodyFont"),
                    Some(if lang.is_ar() { "Harmattan" } else { "Segoe UI" })
                );
            }
        }
    }

    #[test]
    fn invalid_accent_falls_back_to_brex_orange() {
        let raw = pecofence_skin_json(ThemeMode::Dark, Language::En, "bad", 200, false);
        let parsed = json::parse(&raw).expect("valid skin");
        assert_eq!(parsed.get_str("accent"), Some("#FF5900"));
        assert_eq!(parsed.get_u32("glowIntensity"), Some(100));
    }

    #[test]
    fn parses_hex_rgb_with_fallback() {
        assert_eq!(parse_hex_rgb("#FF5900"), (255, 89, 0));
        assert_eq!(parse_hex_rgb("42578A"), (66, 87, 138));
        assert_eq!(parse_hex_rgb("bad"), (255, 89, 0));
    }
}
