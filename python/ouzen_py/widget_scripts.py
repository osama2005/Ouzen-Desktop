"""Smart widget helpers for Ouzen Desktop v3.0.0."""

from __future__ import annotations

import datetime as dt
from typing import Any


def widget_summary(widgets: list[dict[str, Any]], lang: str = "ar") -> dict[str, Any]:
    hour = dt.datetime.now().hour
    ar = lang != "en"
    if 5 <= hour < 12:
        greeting = "صباح الخير" if ar else "Good morning"
    elif 12 <= hour < 17:
        greeting = "مساء الخير" if ar else "Good afternoon"
    else:
        greeting = "مساء النور" if ar else "Good evening"

    enabled = [w for w in widgets if isinstance(w, dict) and w.get("enabled", True)]
    locked = [w for w in enabled if w.get("locked", False)]
    return {
        "greeting": greeting,
        "total": len(widgets),
        "enabled": len(enabled),
        "locked": len(locked),
    }


def clean_note_lines(raw_text: str) -> str:
    lines = [line.strip() for line in raw_text.replace("\r\n", "\n").split("\n")]
    kept = [line for line in lines if line]
    return "\n".join(kept[:12])
