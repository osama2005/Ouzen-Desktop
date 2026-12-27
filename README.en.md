# Ouzen Desktop · Ouzen Rust Edition

**Version 2.0.0 | Windows 10/11 (64-bit) · Complete Pure-Rust Rewrite**

Your desktop, simplified. Rebuilt completely in **Rust** and focused strictly on two core sections: **Widgets** and **PecoFence** — over 90% smaller than v1.15.0, free, local-first, and with no account required.

[Windows release v2.0.0](https://github.com/osama2005/Ouzen-Desktop/releases/tag/v2.0.0) · [العربية](README.ar.md)

![Ouzen Desktop v2.0.0](docs/screens/v2.0.0/Widgets-Dark-EN.png)

## What's new in 2.0.0

- **Complete Pure-Rust Rewrite**: Replaced all legacy C#/WinUI 3 and C++20 projects with a lean Rust workspace (`ouzen-core` with zero external dependencies + `ouzen-app` using `tao`/`wry`/`tray-icon`/`windows-rs`). `OuzenDesktop.exe` is now **2.67 MiB** (`2,801,664` bytes), the Portable ZIP is **9.72 MiB** (`10,197,235` bytes), and the NSIS installer is **6.45 MiB** (`6,763,665` bytes) including the bundled **PecoFence** engine and Arabic Harmattan fonts!
- **Focused Two-Section Scope**: Removed Wallpapers, Nexus Dock, File Manager, standalone Themes/System Monitor, Quick Tools, Profiles, and Window Layouts so the app delivers **Widgets** and **PecoFence** cleanly.
- **Brex Color System + Subtle Neon Glows**: Default dark `Brex Obsidian` palette (`#000710` / `#0B1018` / `#15191E` / `#42578A` / `#FCFCFD`) with warm orange accent voltage (`#FF5900` / `#FF6A18`), plus a toggleable `Brex Light` mode (`#FCFCFD` / `#F3F3F7` / `#15191E`).
- **Refractive Liquid Glass Buttons**: Optical frosted glass pill buttons and navigation capsule with dual specular rim highlights, `backdrop-filter`, and soft warm-orange hover/active neon glow inspired by the Liquid Glass Button design.
- **In-App Borderless Chrome**: Draggable top bar containing the updated hexagonal prism emblem, the two centered nav tabs (`Widgets` & `PecoFence`), Windows startup/language/theme toggles, and integrated Minimize, Maximize/Restore, and Close-to-tray buttons.
- **12 Desktop Widgets & Live Placement Editor**: Digital Clock, astronomical local Prayer Times (MWL / Egyptian / ISNA / Karachi + Standard / Hanafi), Weekly Calendar, World Clock, CPU & RAM, Battery & Power, Disk Storage, Weather, Quick Notes, Focus Timer, Media Control, and To-Do List — with 16px snap-to-grid dragging, Size/Opacity/Blur/Neon sliders, color swatches, and Undo/Redo.
- **Embedded PecoFence Integration**: Authentic PecoFence settings appear behind a frosted blur and glowing Obsidian activation card until enabled; activating launches the pinned engine and syncs Brex colors into the embedded settings panel automatically.

## Sections

| Section | What you can do |
|---|---|
| Widgets | Browse 12 widgets across All / Clock / System / Productivity, or drag and customize live placements with Undo/Redo. |
| PecoFence | Enable the bundled PecoFence engine to organize desktop icons with snapshot restore and embedded native settings. |

## Actual screenshots

[Full Arabic and English gallery — 8 actual captures from 2.0.0](docs/screens/v2.0.0/README.md).

| Widgets Gallery (Dark) | Widget Editor & Live Preview |
|---|---|
| ![Widgets Dark](docs/screens/v2.0.0/Widgets-Dark-EN.png) | ![Editor Dark](docs/screens/v2.0.0/Editor-Dark-EN.png) |
| **PecoFence (Before enabling)** | **Widgets Gallery (Light)** |
| ![PecoFence](docs/screens/v2.0.0/PecoFence-Dark-EN.png) | ![Widgets Light](docs/screens/v2.0.0/Widgets-Light-EN.png) |

## Installation

- [EXE installer](https://github.com/osama2005/Ouzen-Desktop/releases/download/v2.0.0/OuzenDesktop-2.0.0-x64-Setup.exe)
- [Portable ZIP](https://github.com/osama2005/Ouzen-Desktop/releases/download/v2.0.0/OuzenDesktop-2.0.0-x64-Portable.zip)
- [Source ZIP](https://github.com/osama2005/Ouzen-Desktop/releases/download/v2.0.0/OuzenDesktop-2.0.0-Source.zip)
- [SHA256SUMS.txt](https://github.com/osama2005/Ouzen-Desktop/releases/download/v2.0.0/SHA256SUMS.txt)

If upgrading from `v1.x`, exit the previous version from the system tray first; the installer updates startup entries and removes obsolete v1.x shortcuts cleanly.

## Building from source

```powershell
# Requirements: Windows x64, Rust (MSVC), Python 3, NSIS
pwsh -File Build.ps1
```

## Verification

Version `2.0.0` was built on hosted `Windows Server 2025` via GitHub Actions (run `52087141101`), passing:
- **16 unit tests** in `ouzen-core` (JSON, astronomical Prayer Times, Brex theme/`WM_COPYDATA` skin payload, widget placement/snapping/undo-redo, atomic state persistence, and PecoFence CLI reply parsers).
- Pinned **PecoFence** engine build & workspace tests with `ThirdParty/PecoFence/embedded.patch` untouched (`13` manifest-verified files).
- `build/verify_build.py`: x64 GUI PE subsystem, `PerMonitorV2` / `asInvoker` manifest, 10-frame hybrid `Ouzen.ico`, **28 safe `$INSTDIR`** uninstall entries, and zero legacy `.NET`/WinUI binaries.
- Automated hosted UI verification and **8 real AR/EN screenshots** via `OUZEN_CHECK_UI=1` (`Interaction checks passed ar` and `Interaction checks passed en`).

Interactive installer upgrade from `1.15.0`, live desktop icon sorting inside PecoFence, multi-monitor hardware, and hardware performance benchmarks were not tested on the hosted VM.

Project by Osama Mohammad Al-Haj.
