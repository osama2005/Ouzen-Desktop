"""Read and write %LOCALAPPDATA%\\Smooth\\config.toml while preserving unknown keys."""

from __future__ import annotations

import os
import re
import tomllib
from pathlib import Path
from typing import Any

DEFAULT_ORDER = [
    "status",
    "pill",
    "apps",
    "memory",
    "cpu",
    "disk",
    "network",
    "tray",
]

DEFAULT_CONFIG: dict[str, dict[str, Any]] = {
    "general": {
        "language": "auto",
        "size": "normal",
        "replace_taskbar": False,
        "win_key": True,
        "alt_tab": True,
        "clips_key": True,
        "clock": "auto",
        "updates": False,
    },
    "look": {
        "theme": "dark",
        "glass": "live",
        "tint": 0.72,
        "accent": "#FF5900",
        "style": "springy",
        "speed": "normal",
    },
    "bar": {
        "edge": "bottom",
        "all_screens": True,
        "floating_panels": True,
        "hide": "never",
        "magnify": True,
        "labels": True,
        "reserve_space": True,
        "order": list(DEFAULT_ORDER),
    },
    "home": {
        "media": True,
        "timer": True,
        "todo": True,
        "notifications": True,
        "calendar": True,
        "focus_minutes": 25,
    },
}

ENUM_CHOICES = {
    ("general", "language"): {"auto", "ar", "en"},
    ("general", "size"): {"normal", "small", "large", "larger"},
    ("general", "clock"): {"auto", "h24", "h12"},
    ("look", "theme"): {"dark", "light", "auto"},
    ("look", "glass"): {"live", "wallpaper", "solid"},
    ("look", "style"): {"springy", "calm"},
    ("look", "speed"): {"normal", "relaxed", "snappy"},
    ("bar", "edge"): {"bottom", "top"},
    ("bar", "hide"): {"never", "covered", "always"},
}

HEX_RE = re.compile(r"^#[0-9A-Fa-f]{6}$")


def default_smooth_config_path() -> Path:
    if os.environ.get("OUZEN_SMOOTH_CONFIG"):
        return Path(os.environ["OUZEN_SMOOTH_CONFIG"])
    local = os.environ.get("LOCALAPPDATA")
    if local:
        return Path(local) / "Smooth" / "config.toml"
    return Path.home() / ".local" / "share" / "Smooth" / "config.toml"


def _fmt_toml_value(val: Any) -> str:
    if isinstance(val, bool):
        return "true" if val else "false"
    if isinstance(val, int):
        return str(val)
    if isinstance(val, float):
        return f"{val:.2f}"
    if isinstance(val, str):
        esc = val.replace("\\", "\\\\").replace('"', '\\"').replace("\n", "\\n").replace("\r", "\\r")
        return f'"{esc}"'
    if isinstance(val, list):
        return "[" + ", ".join(_fmt_toml_value(item) for item in val) + "]"
    return '""'


def _dump_toml(data: dict[str, Any]) -> str:
    lines: list[str] = []
    # Top-level scalars first if any exist
    for k, v in data.items():
        if not isinstance(v, dict):
            lines.append(f"{k} = {_fmt_toml_value(v)}")
    if lines:
        lines.append("")
    ordered_sections = ["general", "look", "bar", "home"]
    for sec in ordered_sections + [k for k in data.keys() if k not in ordered_sections]:
        sec_val = data.get(sec)
        if not isinstance(sec_val, dict):
            continue
        lines.append(f"[{sec}]")
        for k, v in sec_val.items():
            if isinstance(v, dict):
                continue
            lines.append(f"{k} = {_fmt_toml_value(v)}")
        lines.append("")
        for sub_k, sub_v in sec_val.items():
            if isinstance(sub_v, dict):
                lines.append(f"[{sec}.{sub_k}]")
                for kk, vv in sub_v.items():
                    lines.append(f"{kk} = {_fmt_toml_value(vv)}")
                lines.append("")
    return "\n".join(lines).rstrip() + "\n"


def _deep_merge_defaults(raw: dict[str, Any]) -> dict[str, Any]:
    merged: dict[str, Any] = {}
    for k, v in raw.items():
        if isinstance(v, dict):
            merged[k] = dict(v)
        else:
            merged[k] = v
    for sec, defaults in DEFAULT_CONFIG.items():
        target = merged.setdefault(sec, {})
        if not isinstance(target, dict):
            target = {}
            merged[sec] = target
        for key, dval in defaults.items():
            if key not in target:
                target[key] = list(dval) if isinstance(dval, list) else dval
    return merged


def _sanitize_section_updates(merged: dict[str, Any], updates: dict[str, Any]) -> None:
    for sec, fields in updates.items():
        if sec not in DEFAULT_CONFIG or not isinstance(fields, dict):
            continue
        target = merged.setdefault(sec, {})
        for key, val in fields.items():
            if sec == "bar" and key == "show_desktop":
                order = list(target.get("order", DEFAULT_ORDER))
                has_sd = "show-desktop" in order
                want_sd = bool(val)
                if want_sd and not has_sd:
                    order.append("show-desktop")
                elif not want_sd and has_sd:
                    order = [x for x in order if x != "show-desktop"]
                target["order"] = order
                continue
            if key not in DEFAULT_CONFIG[sec]:
                continue
            if (sec, key) in ENUM_CHOICES:
                sval = str(val).lower()
                if sval in ENUM_CHOICES[(sec, key)]:
                    target[key] = sval
            elif sec == "look" and key == "tint":
                try:
                    target[key] = max(0.30, min(0.95, float(val)))
                except (TypeError, ValueError):
                    pass
            elif sec == "look" and key == "accent":
                sval = str(val).strip()
                if sval == "" or HEX_RE.match(sval):
                    target[key] = sval.upper() if sval else ""
            elif sec == "home" and key == "focus_minutes":
                try:
                    target[key] = max(5, min(180, int(val)))
                except (TypeError, ValueError):
                    pass
            elif sec == "bar" and key == "order" and isinstance(val, list):
                target[key] = [str(item) for item in val]
            elif isinstance(DEFAULT_CONFIG[sec][key], bool):
                target[key] = bool(val)


def _public_view(merged: dict[str, Any], path: Path, existed: bool) -> dict[str, Any]:
    bar = merged.get("bar", {})
    order = bar.get("order", DEFAULT_ORDER) if isinstance(bar, dict) else DEFAULT_ORDER
    return {
        "path": str(path),
        "exists": existed,
        "general": {k: merged["general"][k] for k in DEFAULT_CONFIG["general"]},
        "look": {k: merged["look"][k] for k in DEFAULT_CONFIG["look"]},
        "bar": {
            **{k: merged["bar"][k] for k in DEFAULT_CONFIG["bar"]},
            "show_desktop": "show-desktop" in order,
        },
        "home": {k: merged["home"][k] for k in DEFAULT_CONFIG["home"]},
    }


def read_config(path: Path | None = None) -> dict[str, Any]:
    cfg_path = path if path is not None else default_smooth_config_path()
    existed = cfg_path.is_file()
    raw: dict[str, Any] = {}
    if existed:
        try:
            raw = tomllib.loads(cfg_path.read_text(encoding="utf-8"))
        except (OSError, tomllib.TOMLDecodeError):
            raw = {}
    merged = _deep_merge_defaults(raw)
    return _public_view(merged, cfg_path, existed)


def save_config(updates: dict[str, Any], path: Path | None = None) -> dict[str, Any]:
    cfg_path = path if path is not None else default_smooth_config_path()
    raw: dict[str, Any] = {}
    if cfg_path.is_file():
        try:
            raw = tomllib.loads(cfg_path.read_text(encoding="utf-8"))
        except (OSError, tomllib.TOMLDecodeError):
            raw = {}
    merged = _deep_merge_defaults(raw)
    _sanitize_section_updates(merged, updates)
    cfg_path.parent.mkdir(parents=True, exist_ok=True)
    tmp = cfg_path.with_suffix(".toml.tmp")
    tmp.write_text(_dump_toml(merged), encoding="utf-8")
    os.replace(tmp, cfg_path)
    return _public_view(merged, cfg_path, True)
