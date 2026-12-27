"""Persistent newline-delimited JSON-RPC stdio worker for Ouzen Desktop v3.0.0."""

from __future__ import annotations

import json
import sys
import traceback
from typing import Any

from . import __version__, backup, diagnostics, smooth_config, widget_scripts


def handle_request(cmd: str, params: dict[str, Any]) -> Any:
    if cmd == "ping":
        return {"ok": True, "version": __version__, "python": sys.version.split()[0]}
    if cmd == "diagnostics":
        return diagnostics.collect_diagnostics()
    if cmd == "smooth_get_config":
        return smooth_config.read_config()
    if cmd == "smooth_save_config":
        return smooth_config.save_config(params)
    if cmd == "backup_create":
        state_obj = params.get("state")
        return backup.create_backup(state_obj if isinstance(state_obj, dict) else None)
    if cmd == "backup_list":
        return {"backups": backup.list_backups()}
    if cmd == "backup_restore":
        return backup.restore_backup(str(params.get("name", "")))
    if cmd == "widget_summary":
        widgets = params.get("widgets", [])
        lang = str(params.get("lang", "ar"))
        return widget_scripts.widget_summary(widgets if isinstance(widgets, list) else [], lang)
    if cmd == "clean_notes":
        return {"lines": widget_scripts.clean_note_lines(str(params.get("lines", "")))}
    raise ValueError(f"Unknown command: {cmd}")


def main() -> int:
    # Ensure strict UTF-8 line communication on Windows pipes
    if hasattr(sys.stdin, "reconfigure"):
        sys.stdin.reconfigure(encoding="utf-8", errors="replace")
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8", newline="\n")

    for line in sys.stdin:
        text = line.strip()
        if not text:
            continue
        req_id: Any = None
        try:
            req = json.loads(text)
            req_id = req.get("id")
            cmd = str(req.get("cmd", ""))
            params = req.get("params")
            if not isinstance(params, dict):
                params = {}
            if cmd == "shutdown":
                reply = {"id": req_id, "ok": True, "result": {"bye": True}}
                sys.stdout.write(json.dumps(reply, ensure_ascii=False) + "\n")
                sys.stdout.flush()
                return 0
            result = handle_request(cmd, params)
            reply = {"id": req_id, "ok": True, "result": result}
        except Exception as exc:  # noqa: BLE001
            reply = {
                "id": req_id,
                "ok": False,
                "error": f"{type(exc).__name__}: {exc}",
                "trace": traceback.format_exc(limit=2),
            }
        sys.stdout.write(json.dumps(reply, ensure_ascii=False) + "\n")
        sys.stdout.flush()
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
