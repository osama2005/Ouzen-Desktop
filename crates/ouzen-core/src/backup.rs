//! Atomic timestamped JSON backup manager (pure Rust, replaces Python backup.py).

use crate::json::{self, Json};
use std::fs;
use std::path::{Path, PathBuf};
use std::time::{SystemTime, UNIX_EPOCH};

const MAX_BACKUPS: usize = 25;

pub fn backups_dir(data_dir: &Path) -> PathBuf {
    data_dir.join("backups")
}

pub fn is_valid_backup_name(name: &str) -> bool {
    if !name.starts_with("ouzen-backup-") || !name.ends_with(".json") {
        return false;
    }
    if name.contains("..") || name.contains('/') || name.contains('\\') {
        return false;
    }
    let middle = &name["ouzen-backup-".len()..name.len() - ".json".len()];
    !middle.is_empty()
        && middle
            .bytes()
            .all(|b| b.is_ascii_alphanumeric() || b == b'-' || b == b'_')
}

/// Howard Hinnant's civil-from-days UTC formatter -> `YYYYMMDDTHHMMSSZ`.
fn format_utc_stamp(epoch_secs: u64) -> String {
    let days = (epoch_secs / 86_400) as i64;
    let rem = epoch_secs % 86_400;
    let h = rem / 3_600;
    let m = (rem % 3_600) / 60;
    let s = rem % 60;

    let z = days + 719_468;
    let era = if z >= 0 { z } else { z - 146_096 } / 146_097;
    let doe = (z - era * 146_097) as u64;
    let yoe = (doe - doe / 1_460 + doe / 36_524 - doe / 146_096) / 365;
    let mut y = (yoe as i64) + era * 400;
    let doy = doe - (365 * yoe + yoe / 4 - yoe / 100);
    let mp = (5 * doy + 2) / 153;
    let d = doy - (153 * mp + 2) / 5 + 1;
    let mo = if mp < 10 { mp + 3 } else { mp - 9 };
    if mo <= 2 {
        y += 1;
    }
    format!("{y:04}{mo:02}{d:02}T{h:02}{m:02}{s:02}Z")
}

pub fn create_backup(data_dir: &Path, state_json: &Json) -> Result<Json, String> {
    if state_json.as_object().is_none() {
        return Err("Invalid state payload for backup".into());
    }
    let dir = backups_dir(data_dir);
    fs::create_dir_all(&dir).map_err(|e| format!("create_dir_all backups failed: {e}"))?;

    let secs = SystemTime::now()
        .duration_since(UNIX_EPOCH)
        .map(|d| d.as_secs())
        .unwrap_or(0);
    let stamp = format_utc_stamp(secs);
    let mut name = format!("ouzen-backup-{stamp}.json");
    let mut idx = 1u32;
    while dir.join(&name).exists() {
        name = format!("ouzen-backup-{stamp}_{idx}.json");
        idx += 1;
    }
    let dest = dir.join(&name);
    let tmp = dest.with_extension("json.tmp");
    let body = state_json.to_json_pretty();
    fs::write(&tmp, body.as_bytes()).map_err(|e| format!("write backup temp failed: {e}"))?;
    if dest.exists() {
        let _ = fs::remove_file(&dest);
    }
    fs::rename(&tmp, &dest).map_err(|e| format!("rename backup failed: {e}"))?;

    // Prune older backups beyond MAX_BACKUPS
    if let Ok(read) = fs::read_dir(&dir) {
        let mut entries: Vec<(SystemTime, PathBuf)> = read
            .filter_map(Result::ok)
            .filter_map(|e| {
                let p = e.path();
                let fname = p.file_name()?.to_str()?;
                if !is_valid_backup_name(fname) {
                    return None;
                }
                let mt = e.metadata().ok()?.modified().unwrap_or(UNIX_EPOCH);
                Some((mt, p))
            })
            .collect();
        entries.sort_by(|a, b| b.0.cmp(&a.0));
        for (_, stale) in entries.into_iter().skip(MAX_BACKUPS) {
            let _ = fs::remove_file(stale);
        }
    }

    let size = fs::metadata(&dest).map(|m| m.len()).unwrap_or(0);
    let widget_count = state_json
        .get("widgets")
        .and_then(Json::as_array)
        .map(|a| a.len())
        .unwrap_or(0);
    let version = state_json.get_u32("version").unwrap_or(4);

    let mut out = Json::object();
    out.set("name", Json::String(name));
    out.set("path", Json::String(dest.to_string_lossy().to_string()));
    out.set("size", Json::Number(size as f64));
    out.set("version", Json::Number(version as f64));
    out.set("widgetCount", Json::Number(widget_count as f64));
    Ok(out)
}

pub fn list_backups(data_dir: &Path) -> Vec<Json> {
    let dir = backups_dir(data_dir);
    let Ok(read) = fs::read_dir(&dir) else {
        return Vec::new();
    };
    let mut entries: Vec<(SystemTime, String, PathBuf, u64)> = read
        .filter_map(Result::ok)
        .filter_map(|e| {
            let p = e.path();
            let fname = p.file_name()?.to_str()?.to_string();
            if !is_valid_backup_name(&fname) || !p.is_file() {
                return None;
            }
            let meta = e.metadata().ok()?;
            let mt = meta.modified().unwrap_or(UNIX_EPOCH);
            Some((mt, fname, p, meta.len()))
        })
        .collect();
    entries.sort_by(|a, b| b.0.cmp(&a.0));

    entries
        .into_iter()
        .take(MAX_BACKUPS)
        .filter_map(|(_, name, path, size)| {
            let raw = fs::read_to_string(&path).ok()?;
            let parsed = json::parse(&raw).ok()?;
            let version = parsed.get_u32("version").unwrap_or(0);
            let widget_count = parsed
                .get("widgets")
                .and_then(Json::as_array)
                .map(|a| a.len())
                .unwrap_or(0);
            let mut item = Json::object();
            item.set("name", Json::String(name));
            item.set("size", Json::Number(size as f64));
            item.set("version", Json::Number(version as f64));
            item.set("widgetCount", Json::Number(widget_count as f64));
            Some(item)
        })
        .collect()
}

pub fn restore_backup(data_dir: &Path, name: &str) -> Result<Json, String> {
    if !is_valid_backup_name(name) {
        return Err("Invalid backup filename".into());
    }
    let dir = backups_dir(data_dir);
    let target = dir.join(name);
    if !target.is_file() {
        return Err(format!("Backup not found: {name}"));
    }
    let raw = fs::read_to_string(&target).map_err(|e| format!("read backup failed: {e}"))?;
    let parsed = json::parse(&raw).map_err(|e| format!("invalid backup JSON: {e}"))?;
    if parsed.as_object().is_none() {
        return Err("Backup content is not a JSON object".into());
    }
    Ok(parsed)
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn backup_create_list_restore_and_reject_traversal() {
        let dir = std::env::temp_dir().join("ouzen-backup-v4-test");
        let _ = fs::remove_dir_all(&dir);
        let state = json::parse(r##"{"version":4,"accentColor":"#42578A","widgets":[{"id":"w1"}]}"##).unwrap();
        let meta = create_backup(&dir, &state).unwrap();
        let name = meta.get_str("name").unwrap().to_string();
        assert_eq!(meta.get_u32("widgetCount"), Some(1));

        let listed = list_backups(&dir);
        assert_eq!(listed.len(), 1);
        assert_eq!(listed[0].get_str("name"), Some(name.as_str()));

        let restored = restore_backup(&dir, &name).unwrap();
        assert_eq!(restored.get_str("accentColor"), Some("#42578A"));

        assert!(restore_backup(&dir, "../evil.json").is_err());
        assert!(restore_backup(&dir, "ouzen-backup-../x.json").is_err());
        assert!(restore_backup(&dir, "random.json").is_err());
        let _ = fs::remove_dir_all(&dir);
    }

    #[test]
    fn utc_formatter_produces_expected_stamp() {
        assert_eq!(format_utc_stamp(0), "19700101T000000Z");
        assert_eq!(format_utc_stamp(1_704_067_200), "20240101T000000Z");
    }
}
