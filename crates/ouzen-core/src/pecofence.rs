use crate::json::{self, Json};

pub const PECOFENCE_CONTROL_CLASS: &str = "OuzenDesktop.OrganizerEngine.Control";
pub const PECOFENCE_INLINE_HOST_NAME: &str = "OuzenDesktop.Organizer.InlineHost";
pub const PECOFENCE_INLINE_SETTINGS_CLASS: &str = "OuzenDesktop.Organizer.InlineSettings";
pub const PECOFENCE_INLINE_SMART_CLASS: &str = "OuzenDesktop.Organizer.InlineSmartEditor";
pub const PECOFENCE_SKIN_TAG: usize = 0x4F55_5A53; // "OUZS"

#[derive(Debug, Clone, Default, PartialEq, Eq)]
pub struct PecoFenceStatus {
    pub available: bool,
    pub active: bool,
    pub ready: bool,
    pub stopping: bool,
    pub conflict: bool,
    pub pid: u32,
    pub activation_snapshot: String,
    pub activation_message: String,
    pub activation_success: bool,
}

impl PecoFenceStatus {
    pub fn to_json(&self) -> Json {
        let mut obj = Json::object();
        obj.set("available", Json::Bool(self.available));
        obj.set("active", Json::Bool(self.active));
        obj.set("ready", Json::Bool(self.ready));
        obj.set("stopping", Json::Bool(self.stopping));
        obj.set("conflict", Json::Bool(self.conflict));
        obj.set("pid", Json::Number(self.pid as f64));
        obj.set(
            "activationSnapshot",
            Json::String(self.activation_snapshot.clone()),
        );
        obj.set(
            "activationMessage",
            Json::String(self.activation_message.clone()),
        );
        obj.set("activationSuccess", Json::Bool(self.activation_success));
        obj
    }
}

#[derive(Debug, Clone, PartialEq, Eq)]
pub struct ActivateOutcome {
    pub success: bool,
    pub moved: i32,
    pub snapshot_id: String,
    pub message: String,
}

pub fn is_valid_uuid(s: &str) -> bool {
    let bytes = s.as_bytes();
    if bytes.len() != 36 {
        return false;
    }
    for (i, &b) in bytes.iter().enumerate() {
        if matches!(i, 8 | 13 | 18 | 23) {
            if b != b'-' {
                return false;
            }
        } else if !b.is_ascii_hexdigit() {
            return false;
        }
    }
    true
}

pub fn parse_activate_reply(stdout: &str, ar: bool) -> ActivateOutcome {
    let Ok(val) = json::parse(stdout) else {
        return ActivateOutcome {
            success: false,
            moved: 0,
            snapshot_id: String::new(),
            message: if ar {
                "تعذّر تأكيد الترتيب التلقائي. راجع المنظّم ونسخه الاحتياطية قبل إعادة المحاولة."
            } else {
                "Automatic arrangement could not be confirmed. Review the organizer and its snapshots before retrying."
            }
            .to_string(),
        };
    };
    let moved = val.get_i32("moved").unwrap_or(-1);
    let snapshot_raw = val.get_str("snapshotId").unwrap_or("");
    let warning = val.get_str("warning").unwrap_or("");
    if moved < 0 {
        return ActivateOutcome {
            success: false,
            moved: 0,
            snapshot_id: String::new(),
            message: if ar {
                "استجابة تفعيل غير صالحة من محرك بيكو فنس."
            } else {
                "Invalid activation reply from PecoFence engine."
            }
            .to_string(),
        };
    }
    let snapshot_id = if moved > 0 && is_valid_uuid(snapshot_raw) {
        snapshot_raw.to_string()
    } else {
        String::new()
    };
    if !warning.is_empty() || (moved > 0 && snapshot_id.is_empty()) {
        return ActivateOutcome {
            success: false,
            moved,
            snapshot_id,
            message: if ar {
                "قد يكون ترتيب الأيقونات تغيّر، لكن تعذّر تأكيد الحفظ. راجع التخطيط والنسخ الاحتياطية."
            } else {
                "Organization may have changed but its save could not be confirmed. Check Layout and backups."
            }
            .to_string(),
        };
    }
    let message = if moved > 0 {
        if ar {
            format!("رُتّبت {moved} أيقونة تلقائيًا. حُفظ التخطيط السابق.")
        } else {
            format!("Automatically arranged {moved} icons. Previous layout saved.")
        }
    } else if ar {
        "لا توجد أيقونات مؤهلة للترتيب؛ بقيت اللوحات الحالية كما هي.".to_string()
    } else {
        "No eligible inbox icons to arrange; existing groups were kept.".to_string()
    };
    ActivateOutcome {
        success: true,
        moved,
        snapshot_id,
        message,
    }
}

pub fn parse_restore_reply(stdout: &str, expected_snapshot: &str, ar: bool) -> Result<String, String> {
    let val = json::parse(stdout).map_err(|_| {
        if ar {
            "تعذّر تأكيد الاستعادة. راجع التخطيط والنسخ الاحتياطية.".to_string()
        } else {
            "Restore could not be confirmed. Check Layout and backups.".to_string()
        }
    })?;
    let changed = val.get_bool("changed").unwrap_or(false);
    let restored = val.get_str("restored").unwrap_or("");
    let warning = val.get_str("warning").unwrap_or("");
    if !changed || !restored.eq_ignore_ascii_case(expected_snapshot) || !warning.is_empty() {
        return Err(if ar {
            "تعذّر تأكيد الاستعادة. راجع التخطيط والنسخ الاحتياطية.".to_string()
        } else {
            "Restore could not be confirmed. Check Layout and backups.".to_string()
        });
    }
    Ok(if ar {
        "أُعيد التخطيط السابق للترتيب التلقائي.".to_string()
    } else {
        "Layout before automatic organization restored.".to_string()
    })
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn parses_activate_outcomes() {
        let id = "123e4567-e89b-12d3-a456-426614174000";
        let ok = parse_activate_reply(&format!(r#"{{"moved":4,"snapshotId":"{id}"}}"#), false);
        assert!(ok.success);
        assert_eq!(ok.moved, 4);
        assert_eq!(ok.snapshot_id, id);

        let zero = parse_activate_reply(r#"{"moved":0}"#, true);
        assert!(zero.success);
        assert!(zero.snapshot_id.is_empty());

        let warn = parse_activate_reply(
            &format!(r#"{{"moved":2,"snapshotId":"{id}","warning":"disk"}}"#),
            false,
        );
        assert!(!warn.success);
        assert_eq!(warn.snapshot_id, id);
    }

    #[test]
    fn parses_restore_reply() {
        let id = "123e4567-e89b-12d3-a456-426614174000";
        assert!(parse_restore_reply(
            &format!(r#"{{"changed":true,"restored":"{id}"}}"#),
            id,
            false
        )
        .is_ok());
        assert!(parse_restore_reply(
            r#"{"changed":false,"restored":"other"}"#,
            id,
            true
        )
        .is_err());
    }
}
