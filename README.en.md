# Ouzen Desktop · Rust + Python Edition

**Version 3.0.0 | Windows 10/11 (64-bit) · Rust + Python 3.12 Hybrid**

Smoother, richer, and modular. Powered by **Rust** for the native Windows shell and widgets plus a bundled **Python 3.12.10** worker for backups, diagnostics, and `Smooth` configuration — unified under a glowing **Tubelight Navbar** with 4 sections: **Widgets**, **Smooth**, **PecoFence**, and **Settings**.

[Windows release v3.0.0](https://github.com/osama2005/Ouzen-Desktop/releases/tag/v3.0.0) · [العربية](README.ar.md)

![Ouzen Desktop v3.0.0](docs/screens/v3.0.0/Widgets-Dark-EN.png)

## What's new in 3.0.0

- **Root-Cause PecoFence Activation Fix**: `ThirdParty/PecoFence/embedded.patch` still checked legacy process/window names (`Ouzen.Desktop.Core.exe` / `Ouzen.Desktop.UI.exe` / `WinUIDesktopWin32WindowClass`), causing `pecofence.exe` to exit silently when launched by `OuzenDesktop.exe`. Updated the patch to `OuzenDesktop.exe` and `top_level_windows()`, added startup error diagnostics, a **Logs** button, and 3x inline `open-ui` retry. Verified live on `Windows Server 2025`: `pecofence.exe` reached `READY` in `852ms`, attached its inline Settings child in `385ms`, organized 4 icons with a saved snapshot, and exited cleanly restoring desktop icons.
- **Rust + Python 3.12 Hybrid Architecture**: Keeps `ouzen-core` and `ouzen-app` in Rust while bundling the official embeddable **Python 3.12.10** runtime (`PythonEngine/`) and pure-stdlib `python/ouzen_py/` JSON-RPC stdio worker for diagnostics, timestamped state backups, and TOML config editing.
- **New `fursonek/smooth` (`v0.6.0` · `GPL-3.0`) Section**: Ships Smooth as a separate, unmodified executable (`SmoothEngine\smooth.exe`, Windows 11 Build 22000+) with an interactive live bar preview, **Safe Try (`--try`)**, **Start Full**, **Stop**, **Restore Taskbar**, **Sync Ouzen Accent**, and a 2×2 Python-powered editor for `%LOCALAPPDATA%\Smooth\config.toml` that preserves unknown keys.
- **Tubelight Navbar**: Floating 4-tab capsule (`Widgets` | `Smooth` | `PecoFence` | `Settings`) with a spring-sliding frosted indicator, glowing top tube-lamp bar, and 3-layer overhead light cone synced across RTL and LTR.
- **Zero-Thrash Smoothness & Directional Transitions**: Replaced 1-second full gallery DOM rebuilds with surgical in-place `data-live` updates, directional RTL/LTR view transitions, staggered card entrances, and configurable `Smooth` / `Snappy` / `Reduced` motion profiles.
- **Design Polish & Comprehensive Settings**: Customizable global accent color and neon intensity synced to PecoFence, RTL bidi fix for `C:`, dynamic astronomical active prayer dot, and 4 Settings cards: Appearance & Neon, System & Behavior (snap grid `Off`/`8`/`16`/`24`, close-to-tray, startup, language), Integrated Engines Diagnostics, and Python Backups & About.

## Sections

| Section | What you can do |
|---|---|
| Widgets | Browse 12 live widgets or drag and customize them on the live canvas with configurable snap grid (`Off`/`8`/`16`/`24`) and Undo/Redo. |
| Smooth | Manage `fursonek/smooth v0.6.0` (`GPL-3.0`) safely via `--try` or full mode, restore the Windows taskbar, and edit `config.toml` via Python. |
| PecoFence | Enable embedded PecoFence to organize desktop icons with snapshot restore, inline native settings, and quick log access. |
| Settings | Global theme/accent/neon/motion controls, startup/tray/language/snap-grid behavior, live diagnostics for all 3 engines, and Python-backed backups. |

## Actual screenshots

[Full Arabic and English gallery — 13 actual captures from 3.0.0](docs/screens/v3.0.0/README.md).

| Widgets Gallery (Dark) | Smooth v0.6.0 Integration |
|---|---|
| ![Widgets Dark](docs/screens/v3.0.0/Widgets-Dark-EN.png) | ![Smooth Dark](docs/screens/v3.0.0/Smooth-Dark-EN.png) |
| **Settings, Diagnostics & Backups** | **PecoFence (Before enabling)** |
| ![Settings Dark](docs/screens/v3.0.0/Settings-Dark-EN.png) | ![PecoFence](docs/screens/v3.0.0/PecoFence-Dark-EN.png) |

## Installation

- [EXE installer](https://github.com/osama2005/Ouzen-Desktop/releases/download/v3.0.0/OuzenDesktop-3.0.0-x64-Setup.exe) (`17,294,668` bytes)
- [Portable ZIP](https://github.com/osama2005/Ouzen-Desktop/releases/download/v3.0.0/OuzenDesktop-3.0.0-x64-Portable.zip)
- [Source ZIP](https://github.com/osama2005/Ouzen-Desktop/releases/download/v3.0.0/OuzenDesktop-3.0.0-Source.zip)
- [SHA256SUMS.txt](https://github.com/osama2005/Ouzen-Desktop/releases/download/v3.0.0/SHA256SUMS.txt)

If upgrading from `v2.0.0`, exit the previous version from the system tray first; `state.json` migrates cleanly from v2 to v3.

## Building from source

```powershell
# Requirements: Windows x64, Rust (MSVC), Python 3, NSIS
pwsh -File Build.ps1
```

## Verification

Version `3.0.0` was built on hosted `Windows Server 2025` via GitHub Actions (run `52103795595`, Build 26100), passing:
- **19 unit tests** in `ouzen-core` (JSON, astronomical Prayer Times + active prayer index, Brex theme/`MotionMode`/5-arg `WM_COPYDATA` skin payload, Smooth FNV-1a mutex & status, widget placement/snapping/undo-redo, v2-to-v3 state migration).
- **4 unit tests** in `python/ouzen_py` executed directly under the bundled **Python 3.12.10** runtime (`smooth_config`, backups & traversal rejection, diagnostics, JSON-RPC stdio roundtrip).
- Pinned **PecoFence** build & workspace tests with the fixed `OuzenDesktop.exe` patch (`1,182` passed, `0` failed, `2` ignored, `1,181` locale messages across 13 languages, `13` manifest-verified files).
- Unmodified pinned **`fursonek/smooth v0.6.0`** (`GPL-3.0`) build staged as `SmoothEngine\smooth.exe` with verified x64 PE & SHA-256 manifest.
- `build/verify_build.py`: x64 GUI PE subsystem, `PerMonitorV2` / `asInvoker` manifest, 10-frame `Ouzen.ico`, `PythonEngine` + `ouzen_py`, `SmoothEngine` + `LICENSE`, pure-LF `embedded.patch`.
- Live `OUZEN_CHECK_UI=1` bilingual checks: `Python ping/diagnostics/backup_create/backup_list` (`v3.12.10` bundled), `Smooth` Build `26100` detection, live `pecofence.exe` smoke (`READY` in `852ms`, `inline attach` in `385ms`, 4 icons organized, clean shutdown restoring desktop icons), and **13 actual screenshots**.

Not tested on the hosted VM: interactive upgrade from `v2.0.0`, Smooth replacing a physical user's Explorer taskbar, visual multi-monitor layout or interactive icon dragging inside PecoFence, and hardware FPS/power benchmarks.

Project by Osama Mohammad Al-Haj.
