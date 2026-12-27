//! Smooth (fursonek/smooth v0.6.0) status model and exact FNV-1a single-instance
//! mutex name matching fursonek/smooth/crates/shell/src/guard.rs.

use crate::json::Json;

pub const SMOOTH_MIN_WIN11_BUILD: u32 = 22000;
pub const SMOOTH_VERSION: &str = "0.6.0";
pub const SMOOTH_COMMIT: &str = "f8599a83c7216d11eca02cb884f4af203839281f";

#[derive(Debug, Clone, Default, PartialEq, Eq)]
pub struct SmoothStatus {
    pub available: bool,
    pub running: bool,
    pub trial_mode: bool,
    pub win11_supported: bool,
    pub os_build: u32,
    pub exe_path: String,
    pub config_path: String,
    pub last_message: String,
}

impl SmoothStatus {
    pub fn to_json(&self) -> Json {
        let mut obj = Json::object();
        obj.set("available", Json::Bool(self.available));
        obj.set("running", Json::Bool(self.running));
        obj.set("trialMode", Json::Bool(self.trial_mode));
        obj.set("win11Supported", Json::Bool(self.win11_supported));
        obj.set("osBuild", Json::Number(self.os_build as f64));
        obj.set("exePath", Json::String(self.exe_path.clone()));
        obj.set("configPath", Json::String(self.config_path.clone()));
        obj.set("lastMessage", Json::String(self.last_message.clone()));
        obj.set("version", Json::String(SMOOTH_VERSION.to_string()));
        obj
    }
}

/// Computes the exact FNV-1a 64-bit mutex name used by fursonek/smooth guard.rs.
pub fn smooth_mutex_name(data_dir_lower: &str) -> String {
    let id = data_dir_lower
        .as_bytes()
        .iter()
        .fold(0xcbf2_9ce4_8422_2325u64, |h, &b| {
            (h ^ (b as u64)).wrapping_mul(0x0100_0000_01b3)
        });
    format!("Local\\SmoothShell-{id:016x}")
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn mutex_name_matches_smooth_fnv1a() {
        let name = smooth_mutex_name(r"c:\users\demo\appdata\local\smooth");
        assert!(name.starts_with("Local\\SmoothShell-"));
        assert_eq!(name.len(), "Local\\SmoothShell-".len() + 16);
        assert_eq!(name, smooth_mutex_name(r"c:\users\demo\appdata\local\smooth"));
        assert_ne!(name, smooth_mutex_name(r"c:\users\other\appdata\local\smooth"));
    }

    #[test]
    fn smooth_status_serializes_fields() {
        let s = SmoothStatus {
            available: true,
            running: true,
            trial_mode: true,
            win11_supported: true,
            os_build: 26100,
            exe_path: r"C:\App\SmoothEngine\smooth.exe".into(),
            config_path: r"C:\Smooth\config.toml".into(),
            last_message: "Running".into(),
        };
        let j = s.to_json();
        assert_eq!(j.get_bool("available"), Some(true));
        assert_eq!(j.get_bool("trialMode"), Some(true));
        assert_eq!(j.get_u32("osBuild"), Some(26100));
        assert_eq!(j.get_str("version"), Some(SMOOTH_VERSION));
    }
}
