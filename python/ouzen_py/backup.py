"""Timestamped backup creation, listing, validation, and restore for Ouzen state."""

from __future__ import annotations

import datetime as dt
import json
import os
import re
from pathlib import Path
from typing import Any

NAME_RE = re.compile(r"^ouzen-backup-[0-9TZ_-]+\.json$")


def _data_dir() -> Path:
    if os.environ.get("OUZEN_DATA_DIR"):
        return Path(os.environ["OUZEN_DATA_DIR"])
    local = os.environ.get("LOCALAPPDATA")
    if local:
        return Path(local) / "OuzenDesktop"
    return Path.home() / ".local" / "share" / "OuzenDesktop"


def _backups_dir(data_dir: Path) -> Path:
    return data_dir / "backups"


def create_backup(
    state_obj: dict[str, Any] | None = None,
    data_dir: Path | None = None,
) -> dict[str, Any]:
    root = data_dir if data_dir is not None else _data_dir()
    bdir = _backups_dir(root)
    bdir.mkdir(parents=True, exist_ok=True)

    payload: dict[str, Any]
    if state_obj is not None:
        payload = state_obj
    else:
        state_path = root / "state.json"
        if not state_path.is_file():
            raise FileNotFoundError("state.json does not exist yet")
        payload = json.loads(state_path.read_text(encoding="utf-8"))

    if not isinstance(payload, dict):
        raise ValueError("Invalid state payload for backup")

    now = dt.datetime.now(dt.timezone.utc)
    stamp = now.strftime("%Y%m%dT%H%M%SZ")
    name = f"ouzen-backup-{stamp}.json"
    idx = 1
    while (bdir / name).exists():
        name = f"ouzen-backup-{stamp}_{idx}.json"
        idx += 1
    dest = bdir / name
    tmp = dest.with_suffix(".json.tmp")
    text = json.dumps(payload, ensure_ascii=False, indent=2)
    tmp.write_text(text, encoding="utf-8")
    os.replace(tmp, dest)

    # Keep newest 25 backups cleanly
    existing = sorted(bdir.glob("ouzen-backup-*.json"), key=lambda p: p.stat().st_mtime, reverse=True)
    for stale in existing[25:]:
        try:
            stale.unlink()
        except OSError:
            pass

    return {
        "name": name,
        "path": str(dest),
        "size": dest.stat().st_size,
        "createdAt": now.isoformat(),
        "widgetCount": len(payload.get("widgets", [])) if isinstance(payload.get("widgets"), list) else 0,
    }


def list_backups(data_dir: Path | None = None) -> list[dict[str, Any]]:
    root = data_dir if data_dir is not None else _data_dir()
    bdir = _backups_dir(root)
    if not bdir.is_dir():
        return []
    out: list[dict[str, Any]] = []
    files = sorted(bdir.glob("ouzen-backup-*.json"), key=lambda p: p.stat().st_mtime, reverse=True)
    for fp in files[:25]:
        if not NAME_RE.match(fp.name):
            continue
        try:
            raw = json.loads(fp.read_text(encoding="utf-8"))
            st = fp.stat()
            out.append(
                {
                    "name": fp.name,
                    "size": st.st_size,
                    "createdAt": dt.datetime.fromtimestamp(st.st_mtime, tz=dt.timezone.utc).isoformat(),
                    "version": int(raw.get("version", 2)) if isinstance(raw, dict) else 0,
                    "widgetCount": len(raw.get("widgets", [])) if isinstance(raw, dict) and isinstance(raw.get("widgets"), list) else 0,
                }
            )
        except (OSError, ValueError, TypeError):
            continue
    return out


def restore_backup(name: str, data_dir: Path | None = None) -> dict[str, Any]:
    if not NAME_RE.match(name):
        raise ValueError("Invalid backup filename")
    root = data_dir if data_dir is not None else _data_dir()
    target = (_backups_dir(root) / name).resolve()
    bdir = _backups_dir(root).resolve()
    if bdir not in target.parents or not target.is_file():
        raise FileNotFoundError(f"Backup not found: {name}")
    payload = json.loads(target.read_text(encoding="utf-8"))
    if not isinstance(payload, dict):
        raise ValueError("Backup content is not a JSON object")
    return {"name": name, "state": payload}
