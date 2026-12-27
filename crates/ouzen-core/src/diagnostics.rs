//! System, bundled-engine, and Java 21 runtime diagnostics (pure Rust).

use crate::backup;
use crate::json::{self, Json};
use std::fs;
use std::path::Path;

fn manifest_summary(path: &Path) -> Json {
    let mut obj = Json::object();
    if !path.is_file() {
        obj.set("present", Json::Bool(false));
        obj.set("fileCount", Json::Number(0.0));
        return obj;
    }
    obj.set("present", Json::Bool(true));
    if let Ok(raw) = fs::read_to_string(path) {
        let trimmed = raw.trim_start_matches('\u{feff}');
        if let Ok(parsed) = json::parse(trimmed) {
            let count = parsed
                .get("files")
                .and_then(Json::as_array)
                .map(|a| a.len())
                .unwrap_or(0);
            obj.set("fileCount", Json::Number(count as f64));
            if let Some(src) = parsed.get_str("source") {
                obj.set("source", Json::String(src.to_string()));
            }
            return obj;
        }
    }
    obj.set("invalid", Json::Bool(true));
    obj.set("fileCount", Json::Number(0.0));
    obj
}

fn tail_lines(path: &Path, limit: usize) -> Vec<Json> {
    let Ok(raw) = fs::read_to_string(path) else {
        return Vec::new();
    };
    let lines: Vec<&str> = raw.lines().collect();
    let start = lines.len().saturating_sub(limit);
    lines[start..]
        .iter()
        .map(|s| Json::String((*s).to_string()))
        .collect()
}

pub fn collect(app_dir: &Path, data_dir: &Path, local_app_dir: &Path) -> Json {
    let org_dir = app_dir.join("OrganizerEngine");
    let smooth_dir = app_dir.join("SmoothEngine");
    let jvm_dll = app_dir.join("JavaRuntime").join("bin").join("server").join("jvm.dll");
    let ui_jar = app_dir.join("OuzenUI.jar");
    let state_file = data_dir.join("state.json");
    let peco_log = local_app_dir.join("OuzenOrganizer").join("pecofence.log");
    let smooth_cfg = local_app_dir.join("Smooth").join("config.toml");

    let mut state_valid = false;
    let mut state_version = 0u32;
    let mut widget_count = 0usize;
    if state_file.is_file() {
        if let Ok(raw) = fs::read_to_string(&state_file) {
            if let Ok(parsed) = json::parse(&raw) {
                state_valid = parsed.as_object().is_some();
                state_version = parsed.get_u32("version").unwrap_or(0);
                widget_count = parsed
                    .get("widgets")
                    .and_then(Json::as_array)
                    .map(|a| a.len())
                    .unwrap_or(0);
            }
        }
    }

    let backup_count = backup::list_backups(data_dir).len();

    let mut peco = Json::object();
    peco.set("exePresent", Json::Bool(org_dir.join("pecofence.exe").is_file()));
    peco.set("manifest", manifest_summary(&org_dir.join("ouzen-engine-manifest.json")));
    peco.set("logPath", Json::String(peco_log.to_string_lossy().to_string()));
    peco.set("logTail", Json::Array(tail_lines(&peco_log, 8)));

    let mut smooth = Json::object();
    smooth.set("exePresent", Json::Bool(smooth_dir.join("smooth.exe").is_file()));
    smooth.set("manifest", manifest_summary(&smooth_dir.join("ouzen-smooth-manifest.json")));
    smooth.set("configPath", Json::String(smooth_cfg.to_string_lossy().to_string()));
    smooth.set("configExists", Json::Bool(smooth_cfg.is_file()));

    let mut java = Json::object();
    java.set("bundled", Json::Bool(jvm_dll.is_file()));
    java.set("jarPresent", Json::Bool(ui_jar.is_file()));
    java.set("runtimePath", Json::String(jvm_dll.to_string_lossy().to_string()));

    let mut st = Json::object();
    st.set("path", Json::String(state_file.to_string_lossy().to_string()));
    st.set("exists", Json::Bool(state_file.is_file()));
    st.set("valid", Json::Bool(state_valid));
    st.set("version", Json::Number(state_version as f64));
    st.set("widgetCount", Json::Number(widget_count as f64));
    st.set("backupCount", Json::Number(backup_count as f64));

    let mut out = Json::object();
    out.set("appDir", Json::String(app_dir.to_string_lossy().to_string()));
    out.set("dataDir", Json::String(data_dir.to_string_lossy().to_string()));
    out.set("pecofence", peco);
    out.set("smooth", smooth);
    out.set("java", java);
    out.set("state", st);
    out
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn collects_engine_java_and_state_diagnostics() {
        let root = std::env::temp_dir().join("ouzen-diag-v4-test");
        let _ = fs::remove_dir_all(&root);
        let app = root.join("app");
        let data = root.join("data");
        fs::create_dir_all(app.join("OrganizerEngine")).unwrap();
        fs::create_dir_all(app.join("SmoothEngine")).unwrap();
        fs::create_dir_all(app.join("JavaRuntime").join("bin").join("server")).unwrap();
        fs::create_dir_all(&data).unwrap();
        fs::write(app.join("OuzenUI.jar"), b"jar").unwrap();
        fs::write(data.join("state.json"), r#"{"version":4,"widgets":[{},{}]}"#).unwrap();

        let d = collect(&app, &data, &root);
        assert_eq!(d.get("state").and_then(|s| s.get_bool("valid")), Some(true));
        assert_eq!(d.get("state").and_then(|s| s.get_u32("widgetCount")), Some(2));
        assert_eq!(d.get("java").and_then(|j| j.get_bool("jarPresent")), Some(true));
        assert_eq!(d.get("smooth").and_then(|s| s.get_bool("exePresent")), Some(false));
        let _ = fs::remove_dir_all(&root);
    }
}
