//! Exact Rust port of Ouzen.Desktop.Widgets/PrayerTimes.hpp.
//! Implements published USNO / NOAA solar coordinate and altitude equations.
//! Approximate astronomical times; no network or timezone database required.

use std::f64::consts::PI;

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub struct Date {
    pub year: i32,
    pub month: i32,
    pub day: i32,
}

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Method {
    Mwl,
    Egyptian,
    Isna,
    Karachi,
}

impl Method {
    pub fn from_code(s: &str) -> Self {
        match s.trim().to_ascii_lowercase().as_str() {
            "egyptian" => Self::Egyptian,
            "isna" => Self::Isna,
            "karachi" => Self::Karachi,
            _ => Self::Mwl,
        }
    }

    pub fn code(self) -> &'static str {
        match self {
            Self::Mwl => "mwl",
            Self::Egyptian => "egyptian",
            Self::Isna => "isna",
            Self::Karachi => "karachi",
        }
    }

    fn angles(self) -> (f64, f64) {
        match self {
            Self::Mwl => (18.0, 17.0),
            Self::Egyptian => (19.5, 17.5),
            Self::Isna => (15.0, 15.0),
            Self::Karachi => (18.0, 18.0),
        }
    }
}

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum AsrSchool {
    Standard,
    Hanafi,
}

impl AsrSchool {
    pub fn from_code(s: &str) -> Self {
        if s.trim().eq_ignore_ascii_case("hanafi") {
            Self::Hanafi
        } else {
            Self::Standard
        }
    }

    pub fn code(self) -> &'static str {
        match self {
            Self::Standard => "standard",
            Self::Hanafi => "hanafi",
        }
    }
}

#[derive(Debug, Clone, Copy, PartialEq, Eq, Default)]
pub struct Times {
    pub valid: bool,
    pub fajr: Option<i32>,
    pub sunrise: Option<i32>,
    pub dhuhr: Option<i32>,
    pub asr: Option<i32>,
    pub maghrib: Option<i32>,
    pub isha: Option<i32>,
}

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum PrayerName {
    Fajr,
    Dhuhr,
    Asr,
    Maghrib,
    Isha,
}

impl PrayerName {
    pub const fn index(self) -> usize {
        match self {
            Self::Fajr => 0,
            Self::Dhuhr => 1,
            Self::Asr => 2,
            Self::Maghrib => 3,
            Self::Isha => 4,
        }
    }

    pub fn label(self, ar: bool) -> &'static str {
        match (self, ar) {
            (Self::Fajr, true) => "الفجر",
            (Self::Dhuhr, true) => "الظهر",
            (Self::Asr, true) => "العصر",
            (Self::Maghrib, true) => "المغرب",
            (Self::Isha, true) => "العشاء",
            (Self::Fajr, false) => "Fajr",
            (Self::Dhuhr, false) => "Dhuhr",
            (Self::Asr, false) => "Asr",
            (Self::Maghrib, false) => "Maghrib",
            (Self::Isha, false) => "Isha",
        }
    }
}

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub struct NextPrayer {
    pub name: PrayerName,
    pub minutes: i32,
}

#[derive(Debug, Clone, Copy)]
pub struct CityPreset {
    pub id: &'static str,
    pub name_ar: &'static str,
    pub name_en: &'static str,
    pub lat: f64,
    pub lon: f64,
    pub utc_offset: i32,
}

pub const CITY_PRESETS: &[CityPreset] = &[
    CityPreset {
        id: "jerusalem",
        name_ar: "القدس",
        name_en: "Jerusalem",
        lat: 31.7683,
        lon: 35.2137,
        utc_offset: 120,
    },
    CityPreset {
        id: "makkah",
        name_ar: "مكة المكرمة",
        name_en: "Makkah",
        lat: 21.4225,
        lon: 39.8262,
        utc_offset: 180,
    },
    CityPreset {
        id: "riyadh",
        name_ar: "الرياض",
        name_en: "Riyadh",
        lat: 24.7136,
        lon: 46.6753,
        utc_offset: 180,
    },
    CityPreset {
        id: "cairo",
        name_ar: "القاهرة",
        name_en: "Cairo",
        lat: 30.0444,
        lon: 31.2357,
        utc_offset: 120,
    },
    CityPreset {
        id: "amman",
        name_ar: "عمّان",
        name_en: "Amman",
        lat: 31.9539,
        lon: 35.9106,
        utc_offset: 180,
    },
    CityPreset {
        id: "dubai",
        name_ar: "دبي",
        name_en: "Dubai",
        lat: 25.2048,
        lon: 55.2708,
        utc_offset: 240,
    },
    CityPreset {
        id: "istanbul",
        name_ar: "إسطنبول",
        name_en: "Istanbul",
        lat: 41.0082,
        lon: 28.9784,
        utc_offset: 180,
    },
    CityPreset {
        id: "london",
        name_ar: "لندن",
        name_en: "London",
        lat: 51.5074,
        lon: -0.1278,
        utc_offset: 0,
    },
];

pub fn find_city(id: &str) -> Option<&'static CityPreset> {
    CITY_PRESETS.iter().find(|c| c.id == id)
}

pub const fn is_leap(y: i32) -> bool {
    y % 4 == 0 && (y % 100 != 0 || y % 400 == 0)
}

pub const fn month_length(y: i32, m: i32) -> i32 {
    const LENGTHS: [i32; 12] = [31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31];
    if m >= 1 && m <= 12 {
        LENGTHS[(m - 1) as usize] + if m == 2 && is_leap(y) { 1 } else { 0 }
    } else {
        0
    }
}

pub const fn valid_date(d: Date) -> bool {
    d.year >= 1900
        && d.year <= 2100
        && d.month >= 1
        && d.month <= 12
        && d.day >= 1
        && d.day <= month_length(d.year, d.month)
}

pub fn shift_date(mut d: Date, mut days: i32) -> Option<Date> {
    if !valid_date(d) || !(-73415..=73415).contains(&days) {
        return None;
    }
    while days > 0 {
        d.day += 1;
        if d.day > month_length(d.year, d.month) {
            d.day = 1;
            d.month += 1;
            if d.month > 12 {
                d.month = 1;
                d.year += 1;
            }
        }
        if !valid_date(d) {
            return None;
        }
        days -= 1;
    }
    while days < 0 {
        d.day -= 1;
        if d.day < 1 {
            d.month -= 1;
            if d.month < 1 {
                d.month = 12;
                d.year -= 1;
            }
            d.day = month_length(d.year, d.month);
        }
        if !valid_date(d) {
            return None;
        }
        days += 1;
    }
    Some(d)
}

pub const fn clock_minute(minute: i32) -> i32 {
    let m = minute % 1440;
    if m < 0 {
        m + 1440
    } else {
        m
    }
}

pub const fn day_offset(minute: i32) -> i32 {
    minute / 1440 - if minute % 1440 < 0 { 1 } else { 0 }
}

pub fn format_minute_hhmm(minute: i32) -> String {
    let m = clock_minute(minute);
    format!("{:02}:{:02}", m / 60, m % 60)
}

fn ieee_remainder(x: f64, y: f64) -> f64 {
    x - (x / y).round() * y
}

fn radians(deg: f64) -> f64 {
    deg * PI / 180.0
}

fn degrees(rad: f64) -> f64 {
    rad * 180.0 / PI
}

struct Solar {
    equation_minutes: f64,
    declination: f64,
}

fn julian_midnight(d: Date) -> f64 {
    let a = (14 - d.month) / 12;
    let y = d.year + 4800 - a;
    let m = d.month + 12 * a - 3;
    (d.day + (153 * m + 2) / 5 + 365 * y + y / 4 - y / 100 + y / 400 - 32045) as f64 - 0.5
}

fn solar_at(jd: f64) -> Solar {
    let t = jd - 2_451_545.0;
    let anomaly = radians(ieee_remainder(357.529 + 0.985_600_28 * t, 360.0));
    let mean_lon = ieee_remainder(280.459 + 0.985_647_36 * t, 360.0);
    let ecliptic = radians(mean_lon + 1.915 * anomaly.sin() + 0.020 * (2.0 * anomaly).sin());
    let obliquity = radians(23.439 - 0.000_000_36 * t);
    let ra = degrees((ecliptic.sin() * obliquity.cos()).atan2(ecliptic.cos()));
    Solar {
        equation_minutes: 4.0 * ieee_remainder(mean_lon - ra, 360.0),
        declination: (obliquity.sin() * ecliptic.sin()).asin(),
    }
}

fn hour_angle(phi: f64, declination: f64, altitude: f64) -> Option<f64> {
    let denom = phi.cos() * declination.cos();
    if !denom.is_finite() || denom < 1e-12 {
        return None;
    }
    let cosine = (altitude.sin() - phi.sin() * declination.sin()) / denom;
    if !cosine.is_finite() || cosine <= -1.0 + 1e-10 || cosine >= 1.0 - 1e-10 {
        return None;
    }
    Some(degrees(cosine.acos()))
}

fn rounded(minute: Option<f64>) -> Option<i32> {
    let v = minute?;
    if !v.is_finite() || v < -720.1 || v > 2160.1 {
        return None;
    }
    Some(v.round() as i32)
}

pub fn calculate(
    date: Date,
    latitude: f64,
    longitude: f64,
    utc_offset_minutes: i32,
    method: Method,
    school: AsrSchool,
) -> Times {
    let mut result = Times::default();
    if !valid_date(date)
        || !latitude.is_finite()
        || !longitude.is_finite()
        || latitude.abs() >= 90.0
        || longitude.abs() > 180.0
        || !(-720..=840).contains(&utc_offset_minutes)
    {
        return result;
    }
    let (fajr_angle, isha_angle) = method.angles();
    let utc_midnight = julian_midnight(date) - (utc_offset_minutes as f64) / 1440.0;
    let at_minute = |minute: f64| solar_at(utc_midnight + minute / 1440.0);
    let nominal_noon = 720.0 + (utc_offset_minutes as f64) - 4.0 * longitude;

    let mut noon: Option<f64> = None;
    let mut base = 0.0;
    for k in -2..=2 {
        let cycle = nominal_noon + 1440.0 * (k as f64);
        let mut guess = cycle;
        for _ in 0..8 {
            guess = cycle - at_minute(guess).equation_minutes;
        }
        if (0.0..1440.0).contains(&guess) {
            if noon.is_some() {
                return result;
            }
            noon = Some(guess);
            base = cycle;
        }
    }
    let Some(noon_val) = noon else {
        return result;
    };
    result.valid = true;
    let phi = radians(latitude);

    let crossing = |altitude: f64, before: bool| -> Option<f64> {
        let mut guess = noon_val;
        for _ in 0..24 {
            let s = at_minute(guess);
            let h = hour_angle(phi, s.declination, altitude)?;
            let next = base - s.equation_minutes + if before { -4.0 } else { 4.0 } * h;
            if !next.is_finite() || (next - noon_val).abs() > 721.0 {
                return None;
            }
            if (next - guess).abs() < 0.005 {
                if if before {
                    next >= noon_val
                } else {
                    next <= noon_val
                } {
                    return None;
                }
                return Some(next);
            }
            guess = next;
        }
        None
    };

    let Some(rise) = crossing(radians(-0.833), true) else {
        return result;
    };
    let Some(set) = crossing(radians(-0.833), false) else {
        return result;
    };
    result.sunrise = rounded(Some(rise));
    result.maghrib = rounded(Some(set));
    result.dhuhr = rounded(Some(noon_val));

    if let Some(fajr) = crossing(radians(-fajr_angle), true) {
        if fajr < rise {
            result.fajr = rounded(Some(fajr));
        }
    }
    if let Some(isha) = crossing(radians(-isha_angle), false) {
        if isha > set {
            result.isha = rounded(Some(isha));
        }
    }
    let delta = (phi - at_minute(noon_val).declination).abs();
    if delta < PI / 2.0 {
        let factor = if school == AsrSchool::Hanafi {
            2.0
        } else {
            1.0
        };
        let target = (1.0 / (factor + delta.tan())).atan();
        if let Some(asr) = crossing(target, false) {
            if asr < set {
                result.asr = rounded(Some(asr));
            }
        }
    }
    result
}

pub fn complete(t: &Times) -> bool {
    if !t.valid {
        return false;
    }
    let events = [t.fajr, t.sunrise, t.dhuhr, t.asr, t.maghrib, t.isha];
    let mut previous = -721;
    for event in events {
        let Some(v) = event else {
            return false;
        };
        if v < previous || !(-720..=2160).contains(&v) {
            return false;
        }
        previous = v;
    }
    true
}

pub fn next_prayer(
    yesterday: &Times,
    today: &Times,
    tomorrow: &Times,
    now_minute: i32,
) -> Option<NextPrayer> {
    if !(0..1440).contains(&now_minute)
        || !complete(yesterday)
        || !complete(today)
        || !complete(tomorrow)
    {
        return None;
    }
    let schedules = [yesterday, today, tomorrow];
    let mut best: Option<NextPrayer> = None;
    for (i, t) in schedules.iter().enumerate() {
        let offset = (i as i32 - 1) * 1440;
        let events = [
            (PrayerName::Fajr, t.fajr?),
            (PrayerName::Dhuhr, t.dhuhr?),
            (PrayerName::Asr, t.asr?),
            (PrayerName::Maghrib, t.maghrib?),
            (PrayerName::Isha, t.isha?),
        ];
        for (name, minute) in events {
            let remaining = minute + offset - now_minute;
            if remaining >= 0 && best.map_or(true, |b| remaining < b.minutes) {
                best = Some(NextPrayer {
                    name,
                    minutes: remaining,
                });
            }
        }
    }
    best
}

pub fn next_prayer_for_date(
    date: Date,
    now_minute: i32,
    lat: f64,
    lon: f64,
    utc_offset: i32,
    method: Method,
    school: AsrSchool,
) -> (Times, Option<NextPrayer>) {
    let today = calculate(date, lat, lon, utc_offset, method, school);
    let next = (|| {
        let y = shift_date(date, -1)?;
        let tm = shift_date(date, 1)?;
        let yt = calculate(y, lat, lon, utc_offset, method, school);
        let tmt = calculate(tm, lat, lon, utc_offset, method, school);
        next_prayer(&yt, &today, &tmt, now_minute)
    })();
    (today, next)
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn jerusalem_and_riyadh_schedules_are_reasonable() {
        let date = Date {
            year: 2026,
            month: 10,
            day: 24,
        };
        let jer = calculate(date, 31.7683, 35.2137, 120, Method::Mwl, AsrSchool::Standard);
        assert!(complete(&jer), "jerusalem times incomplete: {:?}", jer);
        assert!((240..=360).contains(&jer.fajr.unwrap()));
        assert!((660..=750).contains(&jer.dhuhr.unwrap()));
        assert!((1000..=1140).contains(&jer.maghrib.unwrap()));

        let riy = calculate(date, 24.7136, 46.6753, 180, Method::Mwl, AsrSchool::Hanafi);
        assert!(complete(&riy));
        let riy_std = calculate(date, 24.7136, 46.6753, 180, Method::Mwl, AsrSchool::Standard);
        assert!(riy.asr.unwrap() > riy_std.asr.unwrap());
    }

    #[test]
    fn wraps_next_prayer_across_midnight() {
        let date = Date {
            year: 2026,
            month: 6,
            day: 15,
        };
        let (_, next) =
            next_prayer_for_date(date, 23 * 60 + 50, 21.4225, 39.8262, 180, Method::Mwl, AsrSchool::Standard);
        let next = next.expect("should find tomorrow's fajr");
        assert_eq!(next.name, PrayerName::Fajr);
        assert!(next.minutes > 180 && next.minutes < 420);
    }

    #[test]
    fn handles_polar_and_invalid_inputs_without_panicking() {
        let date = Date {
            year: 2026,
            month: 6,
            day: 21,
        };
        let polar = calculate(date, 75.0, 20.0, 120, Method::Mwl, AsrSchool::Standard);
        assert!(!complete(&polar));

        let bad = calculate(
            Date {
                year: 2026,
                month: 2,
                day: 30,
            },
            31.7,
            35.2,
            120,
            Method::Mwl,
            AsrSchool::Standard,
        );
        assert!(!bad.valid);
    }

    #[test]
    fn ieee_remainder_matches_cpp_semantics() {
        assert!((ieee_remainder(350.0, 360.0) - (-10.0)).abs() < 1e-9);
        assert!((ieee_remainder(-350.0, 360.0) - 10.0).abs() < 1e-9);
        assert!((ieee_remainder(180.0, 360.0).abs() - 180.0).abs() < 1e-9);
    }
}
