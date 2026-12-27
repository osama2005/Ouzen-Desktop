use crate::json::{self, Json};
use crate::theme::{Language, ThemeMode};
use crate::widgets::{default_widgets, WidgetInstance};
use std::fs;
use std::path::Path;

#[derive(Debug, Clone, PartialEq, Eq)]
pub struct AppState {
    pub version: u32,
    pub language: Language,
    pub theme: ThemeMode,
    pub start_with_windows: bool,
    pub pecofence_startup: bool,
    pub widgets_visible: bool,
    pub active_tab: String,
    pub widgets: Vec<WidgetInstance>,
}

impl Default for AppState {
    fn default() -> Self {
        Self {
            version: 2,
            language: Language::Ar,
            theme: ThemeMode::Dark,
            start_with_windows: false,
            pecofence_startup: false,
            widgets_visible: true,
            active_tab: "widgets".to_string(),
            widgets: default_widgets(true),
        }
    }
}

impl AppState {
    pub fn to_json(&self) -> Json {
        let mut obj = Json::object();
        obj.set("version", Json::Number(self.version as f64));
        obj.set("language", Json::String(self.language.as_str().to_string()));
        obj.set("theme", Json::String(self.theme.as_str().to_string()));
        obj.set("startWithWindows", Json::Bool(self.start_with_windows));
        obj.set("pecofenceStartup", Json::Bool(self.pecofence_startup));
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
            state.version = v.max(2);
        }
        if let Some(l) = val.get_str("language") {
            state.language = Language::from_str(l);
        }
        if let Some(t) = val.get_str("theme") {
            state.theme = ThemeMode::from_str(t);
        }
        if let Some(b) = val.get_bool("startWithWindows") {
            state.start_with_windows = b;
        }
        if let Some(b) = val.get_bool("pecofenceStartup") {
            state.pecofence_startup = b;
        }
        if let Some(b) = val.get_bool("widgetsVisible") {
            state.widgets_visible = b;
        }
        if let Some(tab) = val.get_str("activeTab") {
            if tab == "widgets" || tab == "pecofence" {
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
    fn state_roundtrips_json_and_restricts_tabs() {
        let mut s = AppState::default();
        s.theme = ThemeMode::Light;
        s.language = Language::En;
        s.active_tab = "pecofence".into();
        s.pecofence_startup = true;
        s.widgets[0].opacity = 72;

        let encoded = s.to_json().to_json_pretty();
        let parsed = json::parse(&encoded).expect("valid state json");
        let decoded = AppState::from_json(&parsed);
        assert_eq!(decoded, s);

        let mut bad = parsed;
        bad.set("activeTab", Json::String("wallpapers".into()));
        assert_eq!(AppState::from_json(&bad).active_tab, "widgets");
    }

    #[test]
    fn atomic_save_and_corrupt_fallback() {
        let dir = std::env::temp_dir().join("ouzen-core-state-test");
        let _ = fs::remove_dir_all(&dir);
        let path = dir.join("state.json");

        let mut s = AppState::default();
        s.widgets_visible = false;
        s.save_atomic(&path).expect("save should succeed");
        let loaded = AppState::load_or_default(&path);
        assert!(!loaded.widgets_visible);

        fs::write(&path, b"{not valid json").unwrap();
        let recovered = AppState::load_or_default(&path);
        assert!(recovered.widgets_visible);
        let _ = fs::remove_dir_all(&dir);
    }
}
