//! Live system telemetry for desktop widgets and UI previews.

use ouzen_core::json::Json;
use ouzen_core::prayer::{self, AsrSchool, Date, Method};
use ouzen_core::widgets::WidgetInstance;

#[derive(Debug, Clone)]
pub struct TelemetrySnapshot {
    pub cpu_pct: u32,
    pub ram_pct: u32,
    pub ram_used_gb: f32,
    pub ram_total_gb: f32,
    pub battery_pct: u32,
    pub ac_power: bool,
    pub has_battery: bool,
    pub disk_used_pct: u32,
    pub disk_free_gb: u32,
    pub disk_total_gb: u32,
    pub year: i32,
    pub month: u32,
    pub day: u32,
    pub weekday: u32, // 0 = Sunday .. 6 = Saturday
    pub hour: u32,
    pub minute: u32,
    pub second: u32,
    pub next_prayer_ar: String,
    pub next_prayer_en: String,
    pub next_prayer_in: String,
    pub next_prayer_index: usize,
}

impl Default for TelemetrySnapshot {
    fn default() -> Self {
        Self {
            cpu_pct: 18,
            ram_pct: 38,
            ram_used_gb: 6.1,
            ram_total_gb: 16.0,
            battery_pct: 100,
            ac_power: true,
            has_battery: false,
            disk_used_pct: 44,
            disk_free_gb: 140,
            disk_total_gb: 256,
            year: 2026,
            month: 10,
            day: 24,
            weekday: 6,
            hour: 13,
            minute: 45,
            second: 0,
            next_prayer_ar: "العصر".into(),
            next_prayer_en: "Asr".into(),
            next_prayer_in: "01:24:10".into(),
            next_prayer_index: 2,
        }
    }
}

impl TelemetrySnapshot {
    pub fn time_hhmm(&self, format24: bool) -> String {
        if format24 {
            format!("{:02}:{:02}", self.hour, self.minute)
        } else {
            let h = self.hour % 12;
            let h12 = if h == 0 { 12 } else { h };
            format!("{:02}:{:02}", h12, self.minute)
        }
    }

    pub fn date_ar(&self) -> String {
        const DAYS: [&str; 7] = [
            "الأحد",
            "الاثنين",
            "الثلاثاء",
            "الأربعاء",
            "الخميس",
            "الجمعة",
            "السبت",
        ];
        const MONTHS: [&str; 12] = [
            "يناير",
            "فبراير",
            "مارس",
            "أبريل",
            "مايو",
            "يونيو",
            "يوليو",
            "أغسطس",
            "سبتمبر",
            "أكتوبر",
            "نوفمبر",
            "ديسمبر",
        ];
        let d = DAYS[(self.weekday as usize) % 7];
        let m = MONTHS[((self.month.saturating_sub(1)) as usize) % 12];
        format!("{d}، {} {m}", self.day)
    }

    pub fn date_en(&self) -> String {
        const DAYS: [&str; 7] = ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"];
        const MONTHS: [&str; 12] = [
            "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec",
        ];
        let d = DAYS[(self.weekday as usize) % 7];
        let m = MONTHS[((self.month.saturating_sub(1)) as usize) % 12];
        format!("{d}, {m} {}", self.day)
    }

    pub fn to_json(&self, ar: bool) -> Json {
        let mut obj = Json::object();
        obj.set("cpu", Json::Number(self.cpu_pct as f64));
        obj.set("ram", Json::Number(self.ram_pct as f64));
        obj.set("battery", Json::Number(self.battery_pct as f64));
        obj.set("ac", Json::Bool(self.ac_power));
        obj.set("hasBattery", Json::Bool(self.has_battery));
        obj.set("diskUsedPct", Json::Number(self.disk_used_pct as f64));
        obj.set("diskFreeGb", Json::Number(self.disk_free_gb as f64));
        obj.set("diskTotalGb", Json::Number(self.disk_total_gb as f64));
        obj.set("ramUsedGb", Json::Number(self.ram_used_gb as f64));
        obj.set("ramTotalGb", Json::Number(self.ram_total_gb as f64));
        obj.set("time", Json::String(self.time_hhmm(true)));
        obj.set("sec", Json::String(format!("{:02}", self.second)));
        obj.set("dateAr", Json::String(self.date_ar()));
        obj.set("dateEn", Json::String(self.date_en()));
        obj.set(
            "nextPrayer",
            Json::String(if ar {
                self.next_prayer_ar.clone()
            } else {
                self.next_prayer_en.clone()
            }),
        );
        obj.set("nextPrayerIn", Json::String(self.next_prayer_in.clone()));
        obj.set("nextPrayerIndex", Json::Number(self.next_prayer_index as f64));
        obj
    }

    pub fn update_prayer_from_widgets(&mut self, widgets: &[WidgetInstance]) {
        let (lat, lon, utc_offset, method, school) = widgets
            .iter()
            .find(|w| w.kind == ouzen_core::widgets::WidgetKind::PrayerTimes)
            .map(|w| {
                (
                    w.config_f64("lat", 31.7683),
                    w.config_f64("lon", 35.2137),
                    w.config_i32("utcOffset", 120),
                    Method::from_code(w.config_str("method", "mwl")),
                    AsrSchool::from_code(w.config_str("asr", "standard")),
                )
            })
            .unwrap_or((31.7683, 35.2137, 120, Method::Mwl, AsrSchool::Standard));

        let date = Date {
            year: self.year,
            month: self.month as i32,
            day: self.day as i32,
        };
        let now_min = (self.hour * 60 + self.minute) as i32;
        let (_, next) =
            prayer::next_prayer_for_date(date, now_min, lat, lon, utc_offset, method, school);
        if let Some(n) = next {
            self.next_prayer_ar = n.name.label(true).to_string();
            self.next_prayer_en = n.name.label(false).to_string();
            self.next_prayer_index = n.name.index();
            let total_sec = (n.minutes.max(0) * 60).saturating_sub(self.second as i32).max(0);
            let h = total_sec / 3600;
            let m = (total_sec % 3600) / 60;
            let s = total_sec % 60;
            self.next_prayer_in = format!("{h:02}:{m:02}:{s:02}");
        } else {
            self.next_prayer_ar = "—".into();
            self.next_prayer_en = "—".into();
            self.next_prayer_in = "--:--:--".into();
            self.next_prayer_index = 0;
        }
    }
}

#[cfg(windows)]
pub struct TelemetrySampler {
    prev_idle: u64,
    prev_kernel: u64,
    prev_user: u64,
}

#[cfg(windows)]
impl TelemetrySampler {
    pub fn new() -> Self {
        let (idle, kernel, user) = read_cpu_times();
        Self {
            prev_idle: idle,
            prev_kernel: kernel,
            prev_user: user,
        }
    }

    pub fn sample(&mut self, drive: &str, widgets: &[WidgetInstance]) -> TelemetrySnapshot {
        use windows::Win32::Storage::FileSystem::GetDiskFreeSpaceExW;
        use windows::Win32::System::Power::{GetSystemPowerStatus, SYSTEM_POWER_STATUS};
        use windows::Win32::System::SystemInformation::{
            GetLocalTime, GlobalMemoryStatusEx, MEMORYSTATUSEX,
        };
        use windows::core::PCWSTR;

        let mut snap = TelemetrySnapshot::default();

        // CPU delta
        let (idle, kernel, user) = read_cpu_times();
        let d_idle = idle.saturating_sub(self.prev_idle);
        let d_total = kernel
            .saturating_sub(self.prev_kernel)
            .saturating_add(user.saturating_sub(self.prev_user));
        if d_total > 0 {
            let busy = d_total.saturating_sub(d_idle);
            snap.cpu_pct = ((busy * 100) / d_total).min(100) as u32;
        }
        self.prev_idle = idle;
        self.prev_kernel = kernel;
        self.prev_user = user;

        // RAM
        unsafe {
            let mut mem = MEMORYSTATUSEX {
                dwLength: std::mem::size_of::<MEMORYSTATUSEX>() as u32,
                ..Default::default()
            };
            if GlobalMemoryStatusEx(&mut mem).is_ok() {
                snap.ram_pct = mem.dwMemoryLoad.min(100);
                let total = mem.ullTotalPhys as f64 / (1024.0 * 1024.0 * 1024.0);
                let used =
                    mem.ullTotalPhys.saturating_sub(mem.ullAvailPhys) as f64 / (1024.0 * 1024.0 * 1024.0);
                snap.ram_total_gb = total as f32;
                snap.ram_used_gb = used as f32;
            }
        }

        // Battery
        unsafe {
            let mut pwr = SYSTEM_POWER_STATUS::default();
            if GetSystemPowerStatus(&mut pwr).is_ok() {
                snap.ac_power = pwr.ACLineStatus == 1;
                snap.has_battery = pwr.BatteryFlag != 128 && pwr.BatteryFlag != 255;
                if pwr.BatteryLifePercent <= 100 {
                    snap.battery_pct = pwr.BatteryLifePercent as u32;
                }
            }
        }

        // Disk
        unsafe {
            let mut root = drive.trim().to_string();
            if root.len() == 1 {
                root.push(':');
            }
            if !root.ends_with('\\') {
                root.push('\\');
            }
            let wide: Vec<u16> = root.encode_utf16().chain(std::iter::once(0)).collect();
            let mut free_avail = 0u64;
            let mut total_bytes = 0u64;
            let mut total_free = 0u64;
            if GetDiskFreeSpaceExW(
                PCWSTR(wide.as_ptr()),
                Some(&mut free_avail as *mut u64),
                Some(&mut total_bytes as *mut u64),
                Some(&mut total_free as *mut u64),
            )
            .is_ok()
                && total_bytes > 0
            {
                let used = total_bytes.saturating_sub(total_free);
                snap.disk_used_pct = ((used * 100) / total_bytes).min(100) as u32;
                snap.disk_free_gb = (total_free / (1024 * 1024 * 1024)) as u32;
                snap.disk_total_gb = (total_bytes / (1024 * 1024 * 1024)) as u32;
            }
        }

        // Local clock
        unsafe {
            let st = GetLocalTime();
            snap.year = st.wYear as i32;
            snap.month = st.wMonth as u32;
            snap.day = st.wDay as u32;
            snap.weekday = st.wDayOfWeek as u32;
            snap.hour = st.wHour as u32;
            snap.minute = st.wMinute as u32;
            snap.second = st.wSecond as u32;
        }

        snap.update_prayer_from_widgets(widgets);
        snap
    }
}

#[cfg(windows)]
fn read_cpu_times() -> (u64, u64, u64) {
    use windows::Win32::Foundation::FILETIME;
    use windows::Win32::System::Threading::GetSystemTimes;

    let ft_to_u64 = |ft: FILETIME| ((ft.dwHighDateTime as u64) << 32) | (ft.dwLowDateTime as u64);
    unsafe {
        let mut idle = FILETIME::default();
        let mut kernel = FILETIME::default();
        let mut user = FILETIME::default();
        let _ = GetSystemTimes(
            Some(&mut idle as *mut FILETIME),
            Some(&mut kernel as *mut FILETIME),
            Some(&mut user as *mut FILETIME),
        );
        (ft_to_u64(idle), ft_to_u64(kernel), ft_to_u64(user))
    }
}

#[cfg(windows)]
pub fn os_build_number() -> u32 {
    use windows::core::w;
    use windows::Win32::System::Registry::{
        RegCloseKey, RegOpenKeyExW, RegQueryValueExW, HKEY, HKEY_LOCAL_MACHINE, KEY_READ,
        REG_VALUE_TYPE,
    };

    unsafe {
        let mut key = HKEY::default();
        if RegOpenKeyExW(
            HKEY_LOCAL_MACHINE,
            w!("SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion"),
            0,
            KEY_READ,
            &mut key,
        )
        .is_err()
        {
            return 0;
        }
        let mut buf = [0u16; 64];
        let mut byte_len = (buf.len() * 2) as u32;
        let mut val_type = REG_VALUE_TYPE::default();
        let status = RegQueryValueExW(
            key,
            w!("CurrentBuildNumber"),
            None,
            Some(&mut val_type),
            Some(buf.as_mut_ptr() as *mut u8),
            Some(&mut byte_len),
        );
        let _ = RegCloseKey(key);
        if status.is_err() || byte_len < 2 {
            return 0;
        }
        let units = ((byte_len as usize) / 2).min(buf.len());
        let text = String::from_utf16_lossy(&buf[..units]);
        text.trim_matches('\0').trim().parse::<u32>().unwrap_or(0)
    }
}
