"""Unit tests for Ouzen Desktop v3.0.0 Python backend package."""

from __future__ import annotations

import json
import os
import subprocess
import sys
import tempfile
import tomllib
import unittest
from pathlib import Path

from ouzen_py import backup, diagnostics, smooth_config, widget_scripts


class OuzenPyTests(unittest.TestCase):
    def test_smooth_config_preserves_unknown_keys_and_validates(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            cfg = Path(tmp) / "Smooth" / "config.toml"
            cfg.parent.mkdir(parents=True)
            cfg.write_text(
                '[custom_section]\nhello = "world"\n\n[bar]\nedge = "top"\n',
                encoding="utf-8",
            )
            loaded = smooth_config.read_config(cfg)
            self.assertEqual(loaded["bar"]["edge"], "top")
            self.assertFalse(loaded["bar"]["show_desktop"])

            updated = smooth_config.save_config(
                {
                    "look": {"theme": "light", "accent": "#FF5900", "tint": 1.8},
                    "bar": {"edge": "bottom", "show_desktop": True, "hide": "invalid"},
                    "home": {"focus_minutes": 45},
                },
                cfg,
            )
            self.assertEqual(updated["look"]["theme"], "light")
            self.assertAlmostEqual(updated["look"]["tint"], 0.95)
            self.assertTrue(updated["bar"]["show_desktop"])
            self.assertEqual(updated["bar"]["hide"], "never")
            self.assertEqual(updated["home"]["focus_minutes"], 45)

            raw = tomllib.loads(cfg.read_text(encoding="utf-8"))
            self.assertEqual(raw["custom_section"]["hello"], "world")
            self.assertIn("show-desktop", raw["bar"]["order"])

    def test_backup_create_list_restore_and_reject_traversal(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            data_dir = Path(tmp) / "OuzenDesktop"
            sample = {"version": 3, "accentColor": "#42578A", "widgets": [{"id": "w1"}]}
            meta = backup.create_backup(sample, data_dir=data_dir)
            self.assertEqual(meta["widgetCount"], 1)
            listed = backup.list_backups(data_dir=data_dir)
            self.assertEqual(len(listed), 1)
            self.assertEqual(listed[0]["name"], meta["name"])

            restored = backup.restore_backup(meta["name"], data_dir=data_dir)
            self.assertEqual(restored["state"]["accentColor"], "#42578A")

            with self.assertRaises(ValueError):
                backup.restore_backup("../evil.json", data_dir=data_dir)

    def test_diagnostics_and_widget_scripts(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            app_dir = Path(tmp) / "app"
            data_dir = Path(tmp) / "data"
            (app_dir / "OrganizerEngine").mkdir(parents=True)
            (app_dir / "SmoothEngine").mkdir(parents=True)
            data_dir.mkdir(parents=True)
            (data_dir / "state.json").write_text(
                json.dumps({"version": 3, "widgets": [{}, {}]}), encoding="utf-8"
            )
            diag = diagnostics.collect_diagnostics(app_dir=app_dir, data_dir=data_dir)
            self.assertTrue(diag["state"]["valid"])
            self.assertEqual(diag["state"]["widgetCount"], 2)
            self.assertFalse(diag["smooth"]["exePresent"])

        summary = widget_scripts.widget_summary(
            [{"enabled": True, "locked": True}, {"enabled": False}], lang="ar"
        )
        self.assertEqual(summary["total"], 2)
        self.assertEqual(summary["enabled"], 1)
        self.assertEqual(summary["locked"], 1)

    def test_service_json_rpc_roundtrip(self) -> None:
        env = dict(os.environ)
        env["PYTHONPATH"] = str(Path(__file__).resolve().parent.parent)
        requests = [
            {"id": 1, "cmd": "ping", "params": {}},
            {"id": 2, "cmd": "clean_notes", "params": {"lines": "a\n\nb\n  c  "}},
            {"id": 3, "cmd": "shutdown", "params": {}},
        ]
        stdin_data = "\n".join(json.dumps(r) for r in requests) + "\n"
        proc = subprocess.run(
            [sys.executable, "-u", "-m", "ouzen_py.service"],
            input=stdin_data,
            text=True,
            capture_output=True,
            env=env,
            check=True,
            timeout=10,
        )
        lines = [json.loads(line) for line in proc.stdout.strip().splitlines()]
        self.assertEqual(len(lines), 3)
        self.assertTrue(lines[0]["ok"])
        self.assertEqual(lines[0]["result"]["version"], "3.0.0")
        self.assertEqual(lines[1]["result"]["lines"], "a\nb\nc")
        self.assertTrue(lines[2]["result"]["bye"])


if __name__ == "__main__":
    unittest.main()
