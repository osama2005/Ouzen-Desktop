use crate::json::Json;

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub struct Rect {
    pub x: i32,
    pub y: i32,
    pub width: i32,
    pub height: i32,
}

impl Default for Rect {
    fn default() -> Self {
        Self {
            x: 0,
            y: 0,
            width: 1920,
            height: 1040,
        }
    }
}

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum WidgetCategory {
    Clock,
    System,
    Productivity,
}

impl WidgetCategory {
    pub fn as_str(self) -> &'static str {
        match self {
            Self::Clock => "clock",
            Self::System => "system",
            Self::Productivity => "productivity",
        }
    }
}

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum WidgetKind {
    DigitalClock,
    PrayerTimes,
    WeeklyCalendar,
    WorldClock,
    SystemMonitor,
    Battery,
    Storage,
    Weather,
    QuickNotes,
    FocusTimer,
    MediaPlayer,
    TodoList,
}

impl WidgetKind {
    pub const ALL: &'static [WidgetKind] = &[
        Self::DigitalClock,
        Self::PrayerTimes,
        Self::WeeklyCalendar,
        Self::WorldClock,
        Self::SystemMonitor,
        Self::Battery,
        Self::Storage,
        Self::Weather,
        Self::QuickNotes,
        Self::FocusTimer,
        Self::MediaPlayer,
        Self::TodoList,
    ];

    pub fn code(self) -> &'static str {
        match self {
            Self::DigitalClock => "digital_clock",
            Self::PrayerTimes => "prayer_times",
            Self::WeeklyCalendar => "weekly_calendar",
            Self::WorldClock => "world_clock",
            Self::SystemMonitor => "system_monitor",
            Self::Battery => "battery",
            Self::Storage => "storage",
            Self::Weather => "weather",
            Self::QuickNotes => "quick_notes",
            Self::FocusTimer => "focus_timer",
            Self::MediaPlayer => "media_player",
            Self::TodoList => "todo_list",
        }
    }

    pub fn from_code(code: &str) -> Option<Self> {
        Self::ALL.iter().copied().find(|k| k.code() == code)
    }

    pub fn category(self) -> WidgetCategory {
        match self {
            Self::DigitalClock | Self::PrayerTimes | Self::WeeklyCalendar | Self::WorldClock => {
                WidgetCategory::Clock
            }
            Self::SystemMonitor | Self::Battery | Self::Storage | Self::Weather => {
                WidgetCategory::System
            }
            Self::QuickNotes | Self::FocusTimer | Self::MediaPlayer | Self::TodoList => {
                WidgetCategory::Productivity
            }
        }
    }

    pub fn title(self, ar: bool) -> &'static str {
        match (self, ar) {
            (Self::DigitalClock, true) => "الساعة الرقمية",
            (Self::PrayerTimes, true) => "أوقات الصلاة",
            (Self::WeeklyCalendar, true) => "التقويم الأسبوعي",
            (Self::WorldClock, true) => "الساعة العالمية",
            (Self::SystemMonitor, true) => "المعالج والذاكرة",
            (Self::Battery, true) => "البطارية والطاقة",
            (Self::Storage, true) => "مساحة القرص",
            (Self::Weather, true) => "الطقس",
            (Self::QuickNotes, true) => "ملاحظات سريعة",
            (Self::FocusTimer, true) => "مؤقت التركيز",
            (Self::MediaPlayer, true) => "مشغل الموسيقى",
            (Self::TodoList, true) => "قائمة المهام",
            (Self::DigitalClock, false) => "Digital Clock",
            (Self::PrayerTimes, false) => "Prayer Times",
            (Self::WeeklyCalendar, false) => "Weekly Calendar",
            (Self::WorldClock, false) => "World Clock",
            (Self::SystemMonitor, false) => "CPU & RAM",
            (Self::Battery, false) => "Battery & Power",
            (Self::Storage, false) => "Disk Storage",
            (Self::Weather, false) => "Weather",
            (Self::QuickNotes, false) => "Quick Notes",
            (Self::FocusTimer, false) => "Focus Timer",
            (Self::MediaPlayer, false) => "Media Control",
            (Self::TodoList, false) => "To-Do List",
        }
    }

    pub fn default_size(self) -> (i32, i32) {
        match self {
            Self::DigitalClock => (310, 132),
            Self::PrayerTimes => (340, 176),
            Self::WeeklyCalendar => (340, 152),
            Self::WorldClock => (280, 136),
            Self::SystemMonitor => (290, 156),
            Self::Battery => (250, 126),
            Self::Storage => (280, 136),
            Self::Weather => (270, 140),
            Self::QuickNotes => (300, 184),
            Self::FocusTimer => (250, 188),
            Self::MediaPlayer => (310, 146),
            Self::TodoList => (300, 192),
        }
    }

    pub fn default_config(self) -> Vec<(String, String)> {
        let pairs: &[(&str, &str)] = match self {
            Self::DigitalClock => &[("format24", "true"), ("showSeconds", "true")],
            Self::PrayerTimes => &[
                ("city", "jerusalem"),
                ("lat", "31.7683"),
                ("lon", "35.2137"),
                ("utcOffset", "120"),
                ("method", "mwl"),
                ("asr", "standard"),
            ],
            Self::WeeklyCalendar => &[("weekStart", "saturday")],
            Self::WorldClock => &[("city", "Riyadh"), ("utcOffset", "180")],
            Self::SystemMonitor => &[("showBars", "true")],
            Self::Battery => &[("showEstimate", "true")],
            Self::Storage => &[("drive", "C:")],
            Self::Weather => &[
                ("city", "القدس"),
                ("tempC", "22"),
                ("condition", "partly_cloudy"),
                ("unit", "C"),
            ],
            Self::QuickNotes => &[
                ("title", "ملاحظات سريعة"),
                ("lines", "مراجعة المهام اليومية\nتنظيم سطح المكتب\nمتابعة المشروع"),
            ],
            Self::FocusTimer => &[
                ("minutes", "25"),
                ("remainingSec", "1500"),
                ("running", "false"),
            ],
            Self::MediaPlayer => &[
                ("track", "ألحان هادئة"),
                ("artist", "Ouzen Ambient"),
                ("playing", "false"),
            ],
            Self::TodoList => &[(
                "items",
                "0:إنهاء تصميم الواجهة|1:تفعيل بيكو فنس|0:تحديث المشروع",
            )],
        };
        pairs
            .iter()
            .map(|(k, v)| ((*k).to_string(), (*v).to_string()))
            .collect()
    }
}

#[derive(Debug, Clone, PartialEq, Eq)]
pub struct WidgetInstance {
    pub id: String,
    pub kind: WidgetKind,
    pub title: String,
    pub x: i32,
    pub y: i32,
    pub width: i32,
    pub height: i32,
    pub scale: u32,
    pub opacity: u32,
    pub blur: u32,
    pub neon_intensity: u32,
    pub accent: String,
    pub enabled: bool,
    pub locked: bool,
    pub config: Vec<(String, String)>,
}

impl WidgetInstance {
    pub fn new(id: impl Into<String>, kind: WidgetKind, x: i32, y: i32, ar: bool) -> Self {
        let (width, height) = kind.default_size();
        Self {
            id: id.into(),
            kind,
            title: kind.title(ar).to_string(),
            x,
            y,
            width,
            height,
            scale: 100,
            opacity: 88,
            blur: 45,
            neon_intensity: 55,
            accent: "#FF5900".to_string(),
            enabled: true,
            locked: false,
            config: kind.default_config(),
        }
    }

    pub fn scaled_size(&self) -> (i32, i32) {
        let s = self.scale.clamp(50, 180) as f32 / 100.0;
        (
            ((self.width as f32) * s).round().max(120.0) as i32,
            ((self.height as f32) * s).round().max(80.0) as i32,
        )
    }

    pub fn config_str<'a>(&'a self, key: &str, default: &'a str) -> &'a str {
        self.config
            .iter()
            .find(|(k, _)| k == key)
            .map(|(_, v)| v.as_str())
            .unwrap_or(default)
    }

    pub fn config_bool(&self, key: &str, default: bool) -> bool {
        match self.config_str(key, "") {
            "true" | "1" => true,
            "false" | "0" => false,
            _ => default,
        }
    }

    pub fn config_i32(&self, key: &str, default: i32) -> i32 {
        self.config_str(key, "").parse().unwrap_or(default)
    }

    pub fn config_f64(&self, key: &str, default: f64) -> f64 {
        self.config_str(key, "").parse().unwrap_or(default)
    }

    pub fn set_config(&mut self, key: impl Into<String>, val: impl Into<String>) {
        let key = key.into();
        let val = val.into();
        if let Some(entry) = self.config.iter_mut().find(|(k, _)| k == &key) {
            entry.1 = val;
        } else {
            self.config.push((key, val));
        }
    }

    pub fn sanitize(&mut self) {
        self.scale = self.scale.clamp(50, 180);
        self.opacity = self.opacity.clamp(25, 100);
        self.blur = self.blur.clamp(0, 100);
        self.neon_intensity = self.neon_intensity.clamp(0, 100);
        let (dw, dh) = self.kind.default_size();
        self.width = self.width.clamp(120, 800);
        if self.width == 0 {
            self.width = dw;
        }
        self.height = self.height.clamp(80, 600);
        if self.height == 0 {
            self.height = dh;
        }
        if self.accent.len() != 7 || !self.accent.starts_with('#') {
            self.accent = "#FF5900".to_string();
        }
    }

    pub fn to_json(&self) -> Json {
        let mut obj = Json::object();
        obj.set("id", Json::String(self.id.clone()));
        obj.set("kind", Json::String(self.kind.code().to_string()));
        obj.set("title", Json::String(self.title.clone()));
        obj.set("x", Json::Number(self.x as f64));
        obj.set("y", Json::Number(self.y as f64));
        obj.set("width", Json::Number(self.width as f64));
        obj.set("height", Json::Number(self.height as f64));
        obj.set("scale", Json::Number(self.scale as f64));
        obj.set("opacity", Json::Number(self.opacity as f64));
        obj.set("blur", Json::Number(self.blur as f64));
        obj.set("neonIntensity", Json::Number(self.neon_intensity as f64));
        obj.set("accent", Json::String(self.accent.clone()));
        obj.set("enabled", Json::Bool(self.enabled));
        obj.set("locked", Json::Bool(self.locked));
        let mut cfg = Json::object();
        for (k, v) in &self.config {
            cfg.set(k.clone(), Json::String(v.clone()));
        }
        obj.set("config", cfg);
        obj
    }

    pub fn from_json(val: &Json) -> Option<Self> {
        let kind = WidgetKind::from_code(val.get_str("kind")?)?;
        let (dw, dh) = kind.default_size();
        let id = val.get_str("id")?.to_string();
        let mut w = Self {
            id,
            kind,
            title: val
                .get_str("title")
                .unwrap_or_else(|| kind.title(true))
                .to_string(),
            x: val.get_i32("x").unwrap_or(64),
            y: val.get_i32("y").unwrap_or(64),
            width: val.get_i32("width").unwrap_or(dw),
            height: val.get_i32("height").unwrap_or(dh),
            scale: val.get_u32("scale").unwrap_or(100),
            opacity: val.get_u32("opacity").unwrap_or(88),
            blur: val.get_u32("blur").unwrap_or(45),
            neon_intensity: val.get_u32("neonIntensity").unwrap_or(55),
            accent: val.get_str("accent").unwrap_or("#FF5900").to_string(),
            enabled: val.get_bool("enabled").unwrap_or(true),
            locked: val.get_bool("locked").unwrap_or(false),
            config: kind.default_config(),
        };
        if let Some(entries) = val.get("config").and_then(Json::as_object) {
            for (k, v) in entries {
                let s = match v {
                    Json::String(s) => s.clone(),
                    Json::Bool(b) => b.to_string(),
                    Json::Number(n) => {
                        if n.fract() == 0.0 {
                            (*n as i64).to_string()
                        } else {
                            n.to_string()
                        }
                    }
                    _ => continue,
                };
                w.set_config(k.clone(), s);
            }
        }
        w.sanitize();
        Some(w)
    }
}

pub fn snap_coord(value: i32, grid: i32) -> i32 {
    if grid <= 1 {
        return value;
    }
    ((value as f64) / (grid as f64)).round() as i32 * grid
}

pub fn clamp_to_work_area(w: &mut WidgetInstance, work: Rect) {
    let (sw, sh) = w.scaled_size();
    let max_x = (work.x + work.width - sw).max(work.x);
    let max_y = (work.y + work.height - sh).max(work.y);
    w.x = w.x.clamp(work.x, max_x);
    w.y = w.y.clamp(work.y, max_y);
}

pub fn center_widget(w: &mut WidgetInstance, work: Rect) {
    let (sw, sh) = w.scaled_size();
    w.x = snap_coord(work.x + (work.width - sw) / 2, 16);
    w.y = snap_coord(work.y + (work.height - sh) / 2, 16);
    clamp_to_work_area(w, work);
}

fn overlaps(ax: i32, ay: i32, aw: i32, ah: i32, b: &WidgetInstance) -> bool {
    let (bw, bh) = b.scaled_size();
    let pad = 16;
    ax < b.x + bw + pad && ax + aw + pad > b.x && ay < b.y + bh + pad && ay + ah + pad > b.y
}

pub fn next_non_overlapping_pos(
    existing: &[WidgetInstance],
    width: i32,
    height: i32,
    work: Rect,
) -> (i32, i32) {
    let margin = 48;
    let step = 48;
    // Prefer right-hand column first for clean desktop layouts.
    let mut x = work.x + work.width - width - margin;
    while x >= work.x + margin {
        let mut y = work.y + margin;
        while y + height <= work.y + work.height - margin {
            let sx = snap_coord(x, 16);
            let sy = snap_coord(y, 16);
            if !existing
                .iter()
                .filter(|w| w.enabled)
                .any(|w| overlaps(sx, sy, width, height, w))
            {
                return (sx, sy);
            }
            y += step;
        }
        x -= (width + 32).max(160);
    }
    let idx = existing.len() as i32;
    let fx = snap_coord(work.x + margin + ((idx * 32) % 320), 16);
    let fy = snap_coord(work.y + margin + ((idx * 32) % 240), 16);
    (fx, fy)
}

pub fn default_widgets(ar: bool) -> Vec<WidgetInstance> {
    let mut w1 = WidgetInstance::new("w-clock-1", WidgetKind::DigitalClock, 1520, 48, ar);
    w1.neon_intensity = 60;
    let mut w2 = WidgetInstance::new("w-prayer-1", WidgetKind::PrayerTimes, 1490, 208, ar);
    w2.neon_intensity = 50;
    let mut w3 = WidgetInstance::new("w-system-1", WidgetKind::SystemMonitor, 1540, 416, ar);
    w3.neon_intensity = 55;
    vec![w1, w2, w3]
}

#[derive(Debug, Clone)]
pub struct UndoStack<T> {
    past: Vec<T>,
    future: Vec<T>,
    limit: usize,
}

impl<T: Clone> UndoStack<T> {
    pub fn new(limit: usize) -> Self {
        Self {
            past: Vec::new(),
            future: Vec::new(),
            limit: limit.max(1),
        }
    }

    pub fn push(&mut self, snapshot: T) {
        if self.past.len() >= self.limit {
            self.past.remove(0);
        }
        self.past.push(snapshot);
        self.future.clear();
    }

    pub fn undo(&mut self, current: T) -> Option<T> {
        let prev = self.past.pop()?;
        self.future.push(current);
        Some(prev)
    }

    pub fn redo(&mut self, current: T) -> Option<T> {
        let next = self.future.pop()?;
        self.past.push(current);
        Some(next)
    }

    pub fn can_undo(&self) -> bool {
        !self.past.is_empty()
    }

    pub fn can_redo(&self) -> bool {
        !self.future.is_empty()
    }

    pub fn clear(&mut self) {
        self.past.clear();
        self.future.clear();
    }
}

pub fn catalog_json(ar: bool) -> Json {
    let mut arr = Vec::new();
    for kind in WidgetKind::ALL {
        let (dw, dh) = kind.default_size();
        let mut obj = Json::object();
        obj.set("kind", Json::String(kind.code().to_string()));
        obj.set("category", Json::String(kind.category().as_str().to_string()));
        obj.set("titleAr", Json::String(kind.title(true).to_string()));
        obj.set("titleEn", Json::String(kind.title(false).to_string()));
        obj.set("title", Json::String(kind.title(ar).to_string()));
        obj.set("width", Json::Number(dw as f64));
        obj.set("height", Json::Number(dh as f64));
        arr.push(obj);
    }
    Json::Array(arr)
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn snap_clamp_and_center_work() {
        let work = Rect {
            x: 0,
            y: 0,
            width: 1920,
            height: 1040,
        };
        let mut w = WidgetInstance::new("test", WidgetKind::DigitalClock, 5000, -100, true);
        clamp_to_work_area(&mut w, work);
        assert_eq!(w.x, 1920 - 310);
        assert_eq!(w.y, 0);

        center_widget(&mut w, work);
        assert_eq!(w.x, snap_coord((1920 - 310) / 2, 16));
        assert_eq!(w.y, snap_coord((1040 - 132) / 2, 16));
    }

    #[test]
    fn non_overlapping_placement_avoids_existing_widgets() {
        let work = Rect {
            x: 0,
            y: 0,
            width: 1920,
            height: 1040,
        };
        let existing = default_widgets(true);
        let (x, y) = next_non_overlapping_pos(&existing, 300, 180, work);
        for w in &existing {
            assert!(!overlaps(x, y, 300, 180, w));
        }
    }

    #[test]
    fn undo_redo_stack_is_bounded_and_exact() {
        let mut stack = UndoStack::new(2);
        stack.push(1);
        stack.push(2);
        stack.push(3);
        assert_eq!(stack.undo(4), Some(3));
        assert_eq!(stack.undo(3), Some(2));
        assert_eq!(stack.undo(2), None);
        assert_eq!(stack.redo(2), Some(3));
        assert_eq!(stack.redo(3), Some(4));
        assert!(!stack.can_redo());
    }
}
