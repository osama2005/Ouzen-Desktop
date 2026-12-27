//! Zero-dependency TOML reader/writer for %LOCALAPPDATA%\Smooth\config.toml.
//! Replaces Python smooth_config.py, preserves unknown sections/keys, and always
//! enforces `general.welcomed = true` so Smooth never pops up its own wizard.

use crate::json::Json;
use std::collections::BTreeMap;
use std::fs;
use std::path::{Path, PathBuf};

pub const DEFAULT_ORDER: &[&str] = &[
    "status", "pill", "apps", "memory", "cpu", "disk", "network", "tray",
];

pub const TOGGLEABLE_ISLANDS: &[&str] = &[
    "memory",
    "cpu",
    "disk",
    "network",
    "ai",
    "github",
    "screen-time",
    "wallpaper",
    "tray",
    "show-desktop",
];

#[derive(Debug, Clone, PartialEq)]
enum TomlVal {
    Bool(bool),
    Int(i64),
    Float(f64),
    Str(String),
    Arr(Vec<TomlVal>),
    Raw(String),
}

impl TomlVal {
    fn to_toml(&self) -> String {
        match self {
            TomlVal::Bool(b) => if *b { "true".into() } else { "false".into() },
            TomlVal::Int(i) => i.to_string(),
            TomlVal::Float(f) => format!("{:.2}", if f.is_finite() { *f } else { 0.72 }),
            TomlVal::Str(s) => format!("\"{}\"", escape_toml_str(s)),
            TomlVal::Arr(items) => {
                let parts: Vec<String> = items.iter().map(TomlVal::to_toml).collect();
                format!("[{}]", parts.join(", "))
            }
            TomlVal::Raw(r) => r.clone(),
        }
    }

    fn to_json(&self) -> Json {
        match self {
            TomlVal::Bool(b) => Json::Bool(*b),
            TomlVal::Int(i) => Json::Number(*i as f64),
            TomlVal::Float(f) => Json::Number(*f),
            TomlVal::Str(s) => Json::String(s.clone()),
            TomlVal::Arr(items) => Json::Array(items.iter().map(TomlVal::to_json).collect()),
            TomlVal::Raw(r) => Json::String(r.clone()),
        }
    }

    fn as_bool(&self, fallback: bool) -> bool {
        match self {
            TomlVal::Bool(b) => *b,
            _ => fallback,
        }
    }

    fn as_str(&self) -> Option<&str> {
        match self {
            TomlVal::Str(s) => Some(s.as_str()),
            _ => None,
        }
    }

    fn as_f64(&self, fallback: f64) -> f64 {
        match self {
            TomlVal::Float(f) => *f,
            TomlVal::Int(i) => *i as f64,
            _ => fallback,
        }
    }

    fn as_i64(&self, fallback: i64) -> i64 {
        match self {
            TomlVal::Int(i) => *i,
            TomlVal::Float(f) => *f as i64,
            _ => fallback,
        }
    }

    fn as_str_vec(&self) -> Vec<String> {
        match self {
            TomlVal::Arr(items) => items
                .iter()
                .filter_map(|v| v.as_str().map(str::to_string))
                .collect(),
            _ => Vec::new(),
        }
    }
}

pub fn default_config_path() -> PathBuf {
    if let Some(p) = std::env::var_os("OUZEN_SMOOTH_CONFIG") {
        return PathBuf::from(p);
    }
    if let Some(local) = std::env::var_os("LOCALAPPDATA") {
        return PathBuf::from(local).join("Smooth").join("config.toml");
    }
    PathBuf::from("Smooth").join("config.toml")
}

fn escape_toml_str(s: &str) -> String {
    let mut out = String::with_capacity(s.len());
    for ch in s.chars() {
        match ch {
            '\\' => out.push_str("\\\\"),
            '"' => out.push_str("\\\""),
            '\n' => out.push_str("\\n"),
            '\r' => out.push_str("\\r"),
            '\t' => out.push_str("\\t"),
            c => out.push(c),
        }
    }
    out
}

fn unescape_toml_str(s: &str) -> String {
    let mut out = String::with_capacity(s.len());
    let mut chars = s.chars();
    while let Some(c) = chars.next() {
        if c == '\\' {
            match chars.next() {
                Some('n') => out.push('\n'),
                Some('r') => out.push('\r'),
                Some('t') => out.push('\t'),
                Some('\\') => out.push('\\'),
                Some('"') => out.push('"'),
                Some(other) => {
                    out.push('\\');
                    out.push(other);
                }
                None => out.push('\\'),
            }
        } else {
            out.push(c);
        }
    }
    out
}

fn strip_comment(line: &str) -> &str {
    let mut in_dq = false;
    let mut in_sq = false;
    let mut esc = false;
    for (i, ch) in line.char_indices() {
        if esc {
            esc = false;
            continue;
        }
        if in_dq && ch == '\\' {
            esc = true;
            continue;
        }
        if ch == '"' && !in_sq {
            in_dq = !in_dq;
        } else if ch == '\'' && !in_dq {
            in_sq = !in_sq;
        } else if ch == '#' && !in_dq && !in_sq {
            return &line[..i];
        }
    }
    line
}

fn parse_toml_val(raw: &str) -> TomlVal {
    let s = raw.trim();
    if s == "true" {
        return TomlVal::Bool(true);
    }
    if s == "false" {
        return TomlVal::Bool(false);
    }
    if s.len() >= 2 && s.starts_with('"') && s.ends_with('"') {
        return TomlVal::Str(unescape_toml_str(&s[1..s.len() - 1]));
    }
    if s.len() >= 2 && s.starts_with('\'') && s.ends_with('\'') {
        return TomlVal::Str(s[1..s.len() - 1].to_string());
    }
    if s.starts_with('[') && s.ends_with(']') {
        let inner = s[1..s.len() - 1].trim();
        if inner.is_empty() {
            return TomlVal::Arr(Vec::new());
        }
        let mut items = Vec::new();
        let mut cur = String::new();
        let mut in_dq = false;
        let mut in_sq = false;
        let mut esc = false;
        let mut depth = 0i32;
        for ch in inner.chars() {
            if esc {
                cur.push(ch);
                esc = false;
                continue;
            }
            if in_dq && ch == '\\' {
                cur.push(ch);
                esc = true;
                continue;
            }
            if ch == '"' && !in_sq {
                in_dq = !in_dq;
                cur.push(ch);
            } else if ch == '\'' && !in_dq {
                in_sq = !in_sq;
                cur.push(ch);
            } else if !in_dq && !in_sq && ch == '[' {
                depth += 1;
                cur.push(ch);
            } else if !in_dq && !in_sq && ch == ']' {
                depth -= 1;
                cur.push(ch);
            } else if !in_dq && !in_sq && depth == 0 && ch == ',' {
                let t = cur.trim();
                if !t.is_empty() {
                    items.push(parse_toml_val(t));
                }
                cur.clear();
            } else {
                cur.push(ch);
            }
        }
        let t = cur.trim();
        if !t.is_empty() {
            items.push(parse_toml_val(t));
        }
        return TomlVal::Arr(items);
    }
    if let Ok(i) = s.parse::<i64>() {
        return TomlVal::Int(i);
    }
    if let Ok(f) = s.parse::<f64>() {
        return TomlVal::Float(f);
    }
    TomlVal::Raw(s.to_string())
}

fn parse_toml_doc(text: &str) -> BTreeMap<String, BTreeMap<String, TomlVal>> {
    let mut doc: BTreeMap<String, BTreeMap<String, TomlVal>> = BTreeMap::new();
    let mut section = String::new();
    for line in text.lines() {
        let clean = strip_comment(line).trim();
        if clean.is_empty() {
            continue;
        }
        if clean.starts_with('[') && clean.ends_with(']') {
            section = clean[1..clean.len() - 1].trim().to_string();
            doc.entry(section.clone()).or_default();
            continue;
        }
        if let Some(eq) = clean.find('=') {
            let key = clean[..eq].trim().trim_matches('"').to_string();
            let val = clean[eq + 1..].trim();
            if !key.is_empty() {
                doc.entry(section.clone())
                    .or_default()
                    .insert(key, parse_toml_val(val));
            }
        }
    }
    doc
}

fn dump_toml_doc(doc: &BTreeMap<String, BTreeMap<String, TomlVal>>) -> String {
    let mut out = String::new();
    if let Some(root) = doc.get("") {
        for (k, v) in root {
            out.push_str(&format!("{k} = {}\n", v.to_toml()));
        }
        if !root.is_empty() {
            out.push('\n');
        }
    }
    let priority = [
        "general", "look", "bar", "home", "search", "alerts", "games", "weather", "feeds",
    ];
    for name in priority {
        if let Some(sec) = doc.get(name) {
            write_section(&mut out, name, sec);
        }
    }
    for (name, sec) in doc {
        if name.is_empty() || priority.contains(&name.as_str()) {
            continue;
        }
        write_section(&mut out, name, sec);
    }
    out
}

fn write_section(out: &mut String, name: &str, sec: &BTreeMap<String, TomlVal>) {
    if sec.is_empty() {
        return;
    }
    out.push_str(&format!("[{name}]\n"));
    for (k, v) in sec {
        out.push_str(&format!("{k} = {}\n", v.to_toml()));
    }
    out.push('\n');
}

fn apply_defaults(doc: &mut BTreeMap<String, BTreeMap<String, TomlVal>>) {
    let def_str = |m: &mut BTreeMap<String, TomlVal>, k: &str, v: &str| {
        m.entry(k.to_string()).or_insert_with(|| TomlVal::Str(v.to_string()));
    };
    let def_bool = |m: &mut BTreeMap<String, TomlVal>, k: &str, v: bool| {
        m.entry(k.to_string()).or_insert(TomlVal::Bool(v));
    };
    let def_int = |m: &mut BTreeMap<String, TomlVal>, k: &str, v: i64| {
        m.entry(k.to_string()).or_insert(TomlVal::Int(v));
    };
    let def_float = |m: &mut BTreeMap<String, TomlVal>, k: &str, v: f64| {
        m.entry(k.to_string()).or_insert(TomlVal::Float(v));
    };

    let g = doc.entry("general".into()).or_default();
    def_str(g, "language", "auto");
    def_str(g, "name", "");
    def_str(g, "size", "normal");
    def_str(g, "clock", "auto");
    def_bool(g, "week_starts_monday", false);
    def_bool(g, "replace_taskbar", false);
    def_bool(g, "win_key", true);
    def_bool(g, "alt_tab", true);
    def_bool(g, "media_keys", true);
    def_bool(g, "clips_key", true);
    g.insert("welcomed".into(), TomlVal::Bool(true)); // Always skip Smooth's own wizard
    def_bool(g, "updates", false);

    let l = doc.entry("look".into()).or_default();
    def_str(l, "theme", "dark");
    def_str(l, "glass", "live");
    def_float(l, "tint", 0.72);
    def_str(l, "accent", "#FF5900");
    def_str(l, "style", "springy");
    def_str(l, "speed", "normal");
    def_bool(l, "marquee", true);
    def_bool(l, "album_colour", false);

    let b = doc.entry("bar".into()).or_default();
    def_str(b, "edge", "bottom");
    def_bool(b, "all_screens", true);
    def_str(b, "apps_on", "everywhere");
    def_bool(b, "floating_panels", true);
    def_str(b, "hide", "never");
    def_bool(b, "reserve_space", true);
    def_float(b, "icon_size", 26.0);
    def_bool(b, "magnify", true);
    def_bool(b, "middle_click_closes", false);
    def_bool(b, "labels", true);
    def_str(b, "disk", "free");
    b.entry("order".into()).or_insert_with(|| {
        TomlVal::Arr(DEFAULT_ORDER.iter().map(|s| TomlVal::Str((*s).into())).collect())
    });

    let h = doc.entry("home".into()).or_default();
    def_bool(h, "media", true);
    def_bool(h, "timer", true);
    def_bool(h, "stash", true);
    def_bool(h, "todo", true);
    def_bool(h, "notifications", true);
    def_bool(h, "calendar", true);
    def_int(h, "focus_minutes", 25);

    let s = doc.entry("search".into()).or_default();
    def_str(s, "engine", "google");
    def_bool(s, "files", true);
    def_bool(s, "recent", true);
    def_bool(s, "all_apps", true);

    let a = doc.entry("alerts".into()).or_default();
    def_bool(a, "do_not_disturb", false);
    def_bool(a, "in_pill", true);
    def_int(a, "seconds", 6);
    def_bool(a, "codes", true);
    def_bool(a, "shots", true);

    let gm = doc.entry("games".into()).or_default();
    def_bool(gm, "step_aside", true);

    let w = doc.entry("weather".into()).or_default();
    def_str(w, "units", "celsius");

    let f = doc.entry("feeds".into()).or_default();
    def_bool(f, "clipboard", true);
}

fn valid_choice(val: &str, allowed: &[&str]) -> bool {
    allowed.iter().any(|&a| a.eq_ignore_ascii_case(val))
}

fn apply_enum(m: &mut BTreeMap<String, TomlVal>, j: &Json, key: &str, allowed: &[&str]) {
    if let Some(s) = j.get_str(key) {
        if valid_choice(s, allowed) {
            m.insert(key.into(), TomlVal::Str(s.to_ascii_lowercase()));
        }
    }
}

fn apply_bool(m: &mut BTreeMap<String, TomlVal>, j: &Json, key: &str) {
    if let Some(b) = j.get_bool(key) {
        m.insert(key.into(), TomlVal::Bool(b));
    }
}

fn sanitize_updates(doc: &mut BTreeMap<String, BTreeMap<String, TomlVal>>, updates: &Json) {
    if let Some(g_in) = updates.get("general") {
        let g = doc.entry("general".into()).or_default();
        apply_enum(g, g_in, "language", &["auto", "ar", "en"]);
        if let Some(n) = g_in.get_str("name") {
            g.insert("name".into(), TomlVal::Str(n.trim().chars().take(48).collect()));
        }
        apply_enum(g, g_in, "size", &["small", "normal", "large", "larger"]);
        apply_enum(g, g_in, "clock", &["auto", "h24", "h12"]);
        apply_bool(g, g_in, "week_starts_monday");
        apply_bool(g, g_in, "replace_taskbar");
        apply_bool(g, g_in, "win_key");
        apply_bool(g, g_in, "alt_tab");
        apply_bool(g, g_in, "media_keys");
        apply_bool(g, g_in, "clips_key");
        apply_bool(g, g_in, "updates");
        g.insert("welcomed".into(), TomlVal::Bool(true));
    }

    if let Some(l_in) = updates.get("look") {
        let l = doc.entry("look".into()).or_default();
        apply_enum(l, l_in, "theme", &["dark", "light", "auto"]);
        apply_enum(l, l_in, "glass", &["live", "wallpaper", "solid"]);
        if let Some(t) = l_in.get_f64("tint") {
            l.insert("tint".into(), TomlVal::Float(t.clamp(0.30, 0.95)));
        }
        if let Some(acc) = l_in.get_str("accent") {
            let trimmed = acc.trim();
            if trimmed.is_empty() || trimmed.eq_ignore_ascii_case("windows") || crate::theme::valid_hex_color(trimmed) {
                let stored = if crate::theme::valid_hex_color(trimmed) {
                    trimmed.to_ascii_uppercase()
                } else {
                    trimmed.to_ascii_lowercase()
                };
                l.insert("accent".into(), TomlVal::Str(stored));
            }
        }
        apply_enum(l, l_in, "style", &["springy", "calm"]);
        apply_enum(l, l_in, "speed", &["relaxed", "normal", "snappy"]);
        apply_bool(l, l_in, "marquee");
        apply_bool(l, l_in, "album_colour");
    }

    if let Some(b_in) = updates.get("bar") {
        let b = doc.entry("bar".into()).or_default();
        apply_enum(b, b_in, "edge", &["bottom", "top"]);
        apply_bool(b, b_in, "all_screens");
        apply_enum(b, b_in, "apps_on", &["everywhere", "main-and-own", "own"]);
        apply_bool(b, b_in, "floating_panels");
        apply_enum(b, b_in, "hide", &["never", "covered", "always"]);
        apply_bool(b, b_in, "reserve_space");
        if let Some(sz) = b_in.get_f64("icon_size") {
            b.insert("icon_size".into(), TomlVal::Float(sz.clamp(16.0, 32.0).round()));
        }
        apply_bool(b, b_in, "magnify");
        apply_bool(b, b_in, "middle_click_closes");
        apply_bool(b, b_in, "labels");
        apply_enum(b, b_in, "disk", &["free", "activity"]);

        let mut order = b
            .get("order")
            .map(TomlVal::as_str_vec)
            .unwrap_or_else(|| DEFAULT_ORDER.iter().map(|s| (*s).to_string()).collect());
        if let Some(arr) = b_in.get("order").and_then(Json::as_array) {
            order = arr
                .iter()
                .filter_map(|v| v.as_str().map(str::to_string))
                .collect();
        }
        if let Some(islands_obj) = b_in.get("islands") {
            for &name in TOGGLEABLE_ISLANDS {
                if let Some(enabled) = islands_obj.get_bool(name) {
                    let has = order.iter().any(|x| x == name);
                    if enabled && !has {
                        order.push(name.to_string());
                    } else if !enabled && has {
                        order.retain(|x| x != name);
                    }
                }
            }
        }
        if let Some(show_desk) = b_in.get_bool("show_desktop") {
            let has = order.iter().any(|x| x == "show-desktop");
            if show_desk && !has {
                order.push("show-desktop".to_string());
            } else if !show_desk && has {
                order.retain(|x| x != "show-desktop");
            }
        }
        // Always ensure fixed islands stay present
        for (must, idx) in [("status", 0usize), ("pill", 1), ("apps", usize::MAX)] {
            if !order.iter().any(|x| x == must) {
                order.insert(idx.min(order.len()), must.to_string());
            }
        }
        b.insert(
            "order".into(),
            TomlVal::Arr(order.into_iter().map(TomlVal::Str).collect()),
        );
    }

    if let Some(h_in) = updates.get("home") {
        let h = doc.entry("home".into()).or_default();
        apply_bool(h, h_in, "media");
        apply_bool(h, h_in, "timer");
        apply_bool(h, h_in, "stash");
        apply_bool(h, h_in, "todo");
        apply_bool(h, h_in, "notifications");
        apply_bool(h, h_in, "calendar");
        if let Some(m) = h_in.get_i32("focus_minutes") {
            h.insert("focus_minutes".into(), TomlVal::Int((m.clamp(5, 180)) as i64));
        }
    }

    if let Some(s_in) = updates.get("search") {
        let s = doc.entry("search".into()).or_default();
        apply_enum(s, s_in, "engine", &["google", "duck-duck-go", "bing", "brave"]);
        apply_bool(s, s_in, "files");
        apply_bool(s, s_in, "recent");
        apply_bool(s, s_in, "all_apps");
    }

    if let Some(a_in) = updates.get("alerts") {
        let a = doc.entry("alerts".into()).or_default();
        apply_bool(a, a_in, "do_not_disturb");
        apply_bool(a, a_in, "in_pill");
        if let Some(sec) = a_in.get_i32("seconds") {
            a.insert("seconds".into(), TomlVal::Int((sec.clamp(2, 60)) as i64));
        }
        apply_bool(a, a_in, "codes");
        apply_bool(a, a_in, "shots");
    }

    if let Some(gm_in) = updates.get("games") {
        let gm = doc.entry("games".into()).or_default();
        apply_bool(gm, gm_in, "step_aside");
    }

    if let Some(w_in) = updates.get("weather") {
        let w = doc.entry("weather".into()).or_default();
        apply_enum(w, w_in, "units", &["celsius", "fahrenheit"]);
    }

    if let Some(f_in) = updates.get("feeds") {
        let f = doc.entry("feeds".into()).or_default();
        apply_bool(f, f_in, "clipboard");
    }
}

fn public_json(doc: &BTreeMap<String, BTreeMap<String, TomlVal>>, path: &Path, exists: bool) -> Json {
    let mut root = Json::object();
    root.set("path", Json::String(path.to_string_lossy().to_string()));
    root.set("exists", Json::Bool(exists));

    let sec_to_json = |name: &str, keys: &[&str]| -> Json {
        let mut obj = Json::object();
        if let Some(m) = doc.get(name) {
            for &k in keys {
                if let Some(v) = m.get(k) {
                    obj.set(k, v.to_json());
                }
            }
        }
        obj
    };

    root.set(
        "general",
        sec_to_json(
            "general",
            &[
                "language",
                "name",
                "size",
                "clock",
                "week_starts_monday",
                "replace_taskbar",
                "win_key",
                "alt_tab",
                "media_keys",
                "clips_key",
                "welcomed",
                "updates",
            ],
        ),
    );
    root.set(
        "look",
        sec_to_json(
            "look",
            &[
                "theme",
                "glass",
                "tint",
                "accent",
                "style",
                "speed",
                "marquee",
                "album_colour",
            ],
        ),
    );

    let mut bar = sec_to_json(
        "bar",
        &[
            "edge",
            "all_screens",
            "apps_on",
            "floating_panels",
            "hide",
            "reserve_space",
            "icon_size",
            "magnify",
            "middle_click_closes",
            "labels",
            "disk",
            "order",
        ],
    );
    let order = doc
        .get("bar")
        .and_then(|m| m.get("order"))
        .map(TomlVal::as_str_vec)
        .unwrap_or_default();
    bar.set(
        "show_desktop",
        Json::Bool(order.iter().any(|x| x == "show-desktop")),
    );
    let mut islands = Json::object();
    for &name in TOGGLEABLE_ISLANDS {
        islands.set(name, Json::Bool(order.iter().any(|x| x == name)));
    }
    bar.set("islands", islands);
    root.set("bar", bar);

    root.set(
        "home",
        sec_to_json(
            "home",
            &[
                "media",
                "timer",
                "stash",
                "todo",
                "notifications",
                "calendar",
                "focus_minutes",
            ],
        ),
    );
    root.set("search", sec_to_json("search", &["engine", "files", "recent", "all_apps"]));
    root.set(
        "alerts",
        sec_to_json("alerts", &["do_not_disturb", "in_pill", "seconds", "codes", "shots"]),
    );
    root.set("games", sec_to_json("games", &["step_aside"]));
    root.set("weather", sec_to_json("weather", &["units"]));
    root.set("feeds", sec_to_json("feeds", &["clipboard"]));

    // Silence unused-helper warnings in non-test builds
    let _ = doc.get("general").and_then(|m| m.get("welcomed")).map(|v| v.as_bool(true));
    let _ = doc.get("look").and_then(|m| m.get("tint")).map(|v| v.as_f64(0.72));
    let _ = doc.get("home").and_then(|m| m.get("focus_minutes")).map(|v| v.as_i64(25));

    root
}

pub fn read_config(path: Option<&Path>) -> Json {
    let owned = path.map(Path::to_path_buf).unwrap_or_else(default_config_path);
    let exists = owned.is_file();
    let mut doc = if exists {
        fs::read_to_string(&owned)
            .map(|t| parse_toml_doc(&t))
            .unwrap_or_default()
    } else {
        BTreeMap::new()
    };
    apply_defaults(&mut doc);
    public_json(&doc, &owned, exists)
}

pub fn save_config(updates: &Json, path: Option<&Path>) -> Result<Json, String> {
    let owned = path.map(Path::to_path_buf).unwrap_or_else(default_config_path);
    let mut doc = if owned.is_file() {
        fs::read_to_string(&owned)
            .map(|t| parse_toml_doc(&t))
            .unwrap_or_default()
    } else {
        BTreeMap::new()
    };
    apply_defaults(&mut doc);
    sanitize_updates(&mut doc, updates);
    if let Some(parent) = owned.parent() {
        fs::create_dir_all(parent).map_err(|e| format!("create_dir_all Smooth failed: {e}"))?;
    }
    let tmp = owned.with_extension("toml.tmp");
    let text = dump_toml_doc(&doc);
    fs::write(&tmp, text.as_bytes()).map_err(|e| format!("write Smooth config.toml failed: {e}"))?;
    if owned.exists() {
        let _ = fs::remove_file(&owned);
    }
    fs::rename(&tmp, &owned).map_err(|e| format!("rename Smooth config.toml failed: {e}"))?;
    Ok(public_json(&doc, &owned, true))
}

/// Ensures `general.welcomed = true` is persisted before launching Smooth.
pub fn ensure_welcomed(path: Option<&Path>) -> Result<(), String> {
    let _ = save_config(&Json::object(), path)?;
    Ok(())
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::json;

    #[test]
    fn preserves_unknown_keys_enforces_welcomed_and_toggles_islands() {
        let dir = std::env::temp_dir().join("ouzen-smooth-cfg-v4-test");
        let _ = fs::remove_dir_all(&dir);
        fs::create_dir_all(&dir).unwrap();
        let cfg = dir.join("config.toml");
        fs::write(
            &cfg,
            "[custom_extra]\nfoo = \"bar\"\n\n[general]\nwelcomed = false\n\n[bar]\nedge = \"top\"\norder = [\"status\", \"pill\", \"apps\"]\n",
        )
        .unwrap();

        let loaded = read_config(Some(&cfg));
        assert_eq!(loaded.get("bar").and_then(|b| b.get_str("edge")), Some("top"));
        assert_eq!(loaded.get("general").and_then(|g| g.get_bool("welcomed")), Some(true));

        let upd = json::parse(
            r##"{"look":{"theme":"light","tint":2.5,"accent":"#42578a"},"bar":{"edge":"bottom","icon_size":44,"islands":{"show-desktop":true,"cpu":true,"memory":false}},"search":{"engine":"brave"},"alerts":{"do_not_disturb":true,"seconds":99},"weather":{"units":"fahrenheit"}}"##,
        )
        .unwrap();
        let saved = save_config(&upd, Some(&cfg)).unwrap();
        assert_eq!(saved.get("look").and_then(|l| l.get_f64("tint")), Some(0.95));
        assert_eq!(saved.get("look").and_then(|l| l.get_str("accent")), Some("#42578A"));
        assert_eq!(saved.get("bar").and_then(|b| b.get_f64("icon_size")), Some(32.0));
        assert_eq!(saved.get("bar").and_then(|b| b.get_bool("show_desktop")), Some(true));
        assert_eq!(saved.get("alerts").and_then(|a| a.get_i32("seconds")), Some(60));
        assert_eq!(saved.get("search").and_then(|s| s.get_str("engine")), Some("brave"));
        assert_eq!(saved.get("weather").and_then(|w| w.get_str("units")), Some("fahrenheit"));

        let text = fs::read_to_string(&cfg).unwrap();
        assert!(text.contains("[custom_extra]"));
        assert!(text.contains("foo = \"bar\""));
        assert!(text.contains("welcomed = true"));
        assert!(text.contains("show-desktop"));
        let _ = fs::remove_dir_all(&dir);
    }
}
