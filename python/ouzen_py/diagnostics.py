"""System, runtime, and bundled-engine diagnostics for Ouzen Desktop v3.0.0."""

from __future__ import annotations

import json
import os
import platform
import sys
from pathlib import Path
from typing import Any


def _app_dir() -> Path:
    env_dir = os.environ.get("OUZEN_APP_DIR")
    if env_dir:
        return Path(env_dir)
    # Deployed layout: <app_dir>/python/ouzen_py/diagnostics.py
    return Path(__file__).resolve().parent.parent.parent


def _data_dir() -> Path:
    if os.environ.get("OUZEN_DATA_DIR"):
        return Path(os.environ["OUZEN_DATA_DIR"])
    local = os.environ.get("LOCALAPPDATA")
    if local:
        return Path(local) / "OuzenDesktop"
    return Path.home() / ".local" / "share" / "OuzenDesktop"


def _read_manifest_summary(path: Path) -> dict[str, Any]:
    if not path.is_file():
        return {"present": False, "fileCount": 0}
    try:
        data = json.loads(path.read_text(encoding="utf-8-sig"))
        files = data.get("files") if isinstance(data, dict) else None
        return {
            "present": True,
            "source": str(data.get("source", "")) if isinstance(data, dict) else "",
            "fileCount": len(files) if isinstance(files, list) else 0,
        }
    except (OSError, ValueError):
        return {"present": True, "invalid": True, "fileCount": 0}


def _tail_lines(path: Path, limit: int = 8) -> list[str]:
    if not path.is_file():
        return []
    try:
        lines = path.read_text(encoding="utf-8", errors="replace").splitlines()
        return lines[-limit:]
    except OSError:
        return []


def collect_diagnostics(
    app_dir: Path | None = None,
    data_dir: Path | None = None,
) -> dict[str, Any]:
    app = app_dir if app_dir is not None else _app_dir()
    data = data_dir if data_dir is not None else _data_dir()
    local_app = Path(os.environ.get("LOCALAPPDATA", str(data.parent)))

    org_dir = app / "OrganizerEngine"
    smooth_dir = app / "SmoothEngine"
    py_embed = app / "PythonEngine" / "python.exe"
    state_file = data / "state.json"
    backups_dir = data / "backups"
    peco_log = local_app / "OuzenOrganizer" / "pecofence.log"

    state_ok = False
    state_version = 0
    widget_count = 0
    if state_file.is_file():
        try:
            raw = json.loads(state_file.read_text(encoding="utf-8"))
            state_ok = isinstance(raw, dict)
            state_version = int(raw.get("version", 0))
            widgets = raw.get("widgets", [])
            widget_count = len(widgets) if isinstance(widgets, list) else 0
        except (OSError, ValueError, TypeError):
            state_ok = False

    backup_count = 0
    if backups_dir.is_dir():
        backup_count = sum(1 for p in backups_dir.glob("ouzen-backup-*.json") if p.is_file())

    return {
        "pythonVersion": f"{sys.version_info.major}.{sys.version_info.minor}.{sys.version_info.micro}",
        "pythonExecutable": sys.executable,
        "bundledPython": py_embed.is_file(),
        "platform": platform.platform(),
        "osRelease": platform.release(),
        "appDir": str(app),
        "dataDir": str(data),
        "pecofence": {
            "exePresent": (org_dir / "pecofence.exe").is_file(),
            "manifest": _read_manifest_summary(org_dir / "ouzen-engine-manifest.json"),
            "logPath": str(peco_log),
            "logTail": _tail_lines(peco_log, 6),
        },
        "smooth": {
            "exePresent": (smooth_dir / "smooth.exe").is_file(),
            "manifest": _read_manifest_summary(smooth_dir / "ouzen-smooth-manifest.json"),
            "configPath": str(local_app / "Smooth" / "config.toml"),
            "configExists": (local_app / "Smooth" / "config.toml").is_file(),
        },
        "state": {
            "path": str(state_file),
            "exists": state_file.is_file(),
            "valid": state_ok,
            "version": state_version,
            "widgetCount": widget_count,
            "backupCount": backup_count,
        },
    }
