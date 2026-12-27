use crate::json::{self, Json};
use crate::theme::{self, Language, MotionMode, ThemeMode};
use crate::widgets::{default_widgets, WidgetInstance};
use std::fs;
use std::path::Path;

pub const ALLOWED_TABS: &[&str] = &["widgets", "smooth", "pecofence", "settings"];

#[derive(Debug, Clone, PartialEq, Eq)]
pub struct AppState {
    pub version: u32,
    pub language: Language,
    pub theme: ThemeMode,
    pub accent_color: String,
    pub neon_intensity: u32,
    pub motion_mode: MotionMode,
    pub start_with_windows: bool,
    pub close_to_tray: bool,
    pub snap_grid: i32,
    pub pecofence_startup: bool,
    pub smooth_startup: bool,
    pub smooth_safe_mode: bool,
    pub auto_check_updates: bool,
    pub widgets_visible: bool,
    pub active_tab: String,
    pub widgets: Vec<WidgetInstance>,
}

impl Default for AppState {
    fn default() -> Self {
        Self {
            version: 4,
            language: Language::Ar,
            theme: ThemeMode::Dark,
            accent_color: "#FF5900".to_string(),
            neon_intensity: 55,
            motion_mode: MotionMode::Smooth,
            start_with_windows: false,
            close_to_tray: true,
            snap_grid: 16,
            pecofence_startup: false,
            smooth_startup: false,
            smooth_safe_mode: true,
            auto_check_updates: true,
            widgets_visible: true,
            active_tab: "widgets".to_string(),
            widgets: default_widgets(true),
        }
    }
}

pub fn sanitize_snap_grid(v: i32) -> i32 {
    match v {
        0 | 8 | 16 | 24 => v,
        _ => 16,
    }
}

impl AppState {
    pub fn to_json(&self) -> Json {
        let mut obj = Json::object();
        obj.set("version", Json::Number(self.version as f64));
        obj.set("language", Json::String(self.language.as_str().to_string()));
        obj.set("theme", Json::String(self.theme.as_str().to_string()));
        obj.set("accentColor", Json::String(self.accent_color.clone()));
        obj.set("neonIntensity", Json::Number(self.neon_intensity.min(100) as f64));
        obj.set("motionMode", Json::String(self.motion_mode.as_str().to_string()));
        obj.set("startWithWindows", Json::Bool(self.start_with_windows));
        obj.set("closeToTray", Json::Bool(self.close_to_tray));
        obj.set("snapGrid", Json::Number(sanitize_snap_grid(self.snap_grid) as f64));
        obj.set("pecofenceStartup", Json::Bool(self.pecofence_startup));
        obj.set("smoothStartup", Json::Bool(self.smooth_startup));
        obj.set("smoothSafeMode", Json::Bool(self.smooth_safe_mode));
        obj.set("autoCheckUpdates", Json::Bool(self.auto_check_updates));
        obj.set("widgetsVisible", Json::Bool(self.widgets_visible));
        obj.set("activeTab", Json::String(self.active_tab.clone()));
        obj.set(
            "widgets",
            Json::Array(self.widgets.iter().map(WidgetInstance::to_json).collect()),
        );
        obj
    }

    pub fn from_json(val: &Json) -> Self {
        let mut state = Self::default();
        if let Some(v) = val.get_u32("version") {
            state.version = v.max(4);
        }
        if let Some(l) = val.get_str("language") {
            state.language = Language::from_str(l);
        }
        if let Some(t) = val.get_str("theme") {
            state.theme = ThemeMode::from_str(t);
        }
        if let Some(acc) = val.get_str("accentColor") {
            if theme::valid_hex_color(acc) {
                state.accent_color = acc.to_ascii_uppercase();
            }
        }
        if let Some(n) = val.get_u32("neonIntensity") {
            state.neon_intensity = n.min(100);
        }
        if let Some(m) = val.get_str("motionMode") {
            state.motion_mode = MotionMode::from_str(m);
        }
        if let Some(b) = val.get_bool("startWithWindows") {
            state.start_with_windows = b;
        }
        if let Some(b) = val.get_bool("closeToTray") {
            state.close_to_tray = b;
        }
        if let Some(g) = val.get_i32("snapGrid") {
            state.snap_grid = sanitize_snap_grid(g);
        }
        if let Some(b) = val.get_bool("pecofenceStartup") {
            state.pecofence_startup = b;
        }
        if let Some(b) = val.get_bool("smoothStartup") {
            state.smooth_startup = b;
        }
        if let Some(b) = val.get_bool("smoothSafeMode") {
            state.smooth_safe_mode = b;
        }
        if let Some(b) = val.get_bool("autoCheckUpdates") {
            state.auto_check_updates = b;
        }
        if let Some(b) = val.get_bool("widgetsVisible") {
            state.widgets_visible = b;
        }
        if let Some(tab) = val.get_str("activeTab") {
            if ALLOWED_TABS.contains(&tab) {
                state.active_tab = tab.to_string();
            }
        }
        if let Some(arr) = val.get("widgets").and_then(Json::as_array) {
            state.widgets = arr.iter().filter_map(WidgetInstance::from_json).collect();
        }
        state
    }

    pub fn load_or_default(path: &Path) -> Self {
        let Ok(raw) = fs::read_to_string(path) else {
            return Self::default();
        };
        let Ok(parsed) = json::parse(&raw) else {
            return Self::default();
        };
        Self::from_json(&parsed)
    }

    pub fn save_atomic(&self, path: &Path) -> Result<(), String> {
        if let Some(parent) = path.parent() {
            fs::create_dir_all(parent).map_err(|e| format!("create_dir_all failed: {e}"))?;
        }
        let tmp = path.with_extension("json.tmp");
        let content = self.to_json().to_json_pretty();
        fs::write(&tmp, content.as_bytes()).map_err(|e| format!("write temp state failed: {e}"))?;
        if path.exists() {
            let _ = fs::remove_file(path);
        }
        fs::rename(&tmp, path).map_err(|e| format!("rename state failed: {e}"))
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn state_v4_roundtrips_and_migrates_v2_v3() {
        let mut s = AppState::default();
        s.theme = ThemeMode::Light;
        s.language = Language::En;
        s.accent_color = "#3B82F6".into();
        s.neon_intensity = 75;
        s.motion_mode = MotionMode::Snappy;
        s.close_to_tray = false;
        s.snap_grid = 24;
        s.smooth_startup = true;
        s.smooth_safe_mode = false;
        s.auto_check_updates = false;
        s.active_tab = "smooth".into();
        s.pecofence_startup = true;
        s.widgets[0].opacity = 72;

        let encoded = s.to_json().to_json_pretty();
        let parsed = json::parse(&encoded).expect("valid state json");
        assert_eq!(AppState::from_json(&parsed), s);

        let v2_raw = r#"{"version":2,"language":"ar","theme":"dark","activeTab":"pecofence","pecofenceStartup":true,"widgets":[]}"#;
        let migrated_v2 = AppState::from_json(&json::parse(v2_raw).unwrap());
        assert_eq!(migrated_v2.version, 4);
        assert_eq!(migrated_v2.active_tab, "pecofence");
        assert!(migrated_v2.auto_check_updates);
        assert!(migrated_v2.smooth_safe_mode);

        let v3_raw = r##"{"version":3,"language":"en","theme":"light","activeTab":"settings","accentColor":"#10B981","snapGrid":8,"widgets":[]}"##;
        let migrated_v3 = AppState::from_json(&json::parse(v3_raw).unwrap());
        assert_eq!(migrated_v3.version, 4);
        assert_eq!(migrated_v3.accent_color, "#10B981");
        assert_eq!(migrated_v3.snap_grid, 8);
        assert!(migrated_v3.auto_check_updates);
        assert!(migrated_v3.smooth_safe_mode);
    }

    #[test]
    fn atomic_save_and_corrupt_fallback() {
        let dir = std::env::temp_dir().join("ouzen-core-state-v4-test");
        let _ = fs::remove_dir_all(&dir);
        let path = dir.join("state.json");

        let mut s = AppState::default();
        s.widgets_visible = false;
        s.active_tab = "settings".into();
        s.auto_check_updates = false;
        s.save_atomic(&path).expect("save should succeed");
        let loaded = AppState::load_or_default(&path);
        assert!(!loaded.widgets_visible);
        assert!(!loaded.auto_check_updates);
        assert_eq!(loaded.active_tab, "settings");

        fs::write(&path, b"{not valid json").unwrap();
        let recovered = AppState::load_or_default(&path);
        assert!(recovered.widgets_visible);
        assert!(recovered.auto_check_updates);
        let _ = fs::remove_dir_all(&dir);
    }
}
