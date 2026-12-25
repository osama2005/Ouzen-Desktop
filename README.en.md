# Ouzen Desktop · Ouzen Glass

**Version 1.15.0 | Windows 10/11 (64-bit)**

Your desktop, your rules. A free local-first desktop customization and organization suite with Arabic and English interfaces; no account required.

[Windows release](https://github.com/osama2005/Ouzen-Desktop/releases/tag/v1.15.0) · [Separate Linux edition](https://github.com/osama2005/Ouzen-Desktop/releases/tag/linux-v1.0.0) · [Linux screenshots and guide (ZIP)](https://github.com/osama2005/Ouzen-Desktop/releases/download/linux-v1.0.0/OuzenDesktop-Linux-1.0.0-Screenshots-and-Guide.zip) · [العربية](README.ar.md)

![Home](docs/screens/v1.15.0/home-EN.png)

## What's new in 1.15.0

- **Full Ouzen Glass UI**: Unified midnight frosted glass palette (`#5CC8FF` ice-blue and `#8B7BFF` soft violet) across every page — Home (glowing midnight waves, circular ring gauges for CPU/RAM/Storage, and an instant **Nexus Dock** toggle), Wallpapers, Widgets gallery, Nexus Dock, PecoFence, File Manager, Themes, Personalization, System Monitor, and Settings — while preserving **Ouzen Lime** as a selectable built-in theme.
- **In-app window controls & centered floating dock**: Moved Minimize, Maximize/Restore, and Close buttons inside a borderless custom glass `TopBar` featuring the new emblem, unified search pill, and `Ctrl+K` quick-search trigger (`WM_CLOSE` routing honors tray/confirmExit/busy/organizer guards, `GetMessagePos()` supports drag-restore when maximized, top-edge resize strip, and RTL/LTR mirroring), paired with a centered floating frosted bottom navigation pill dock.
- **New Ouzen Glass emblem**: Replaced `Assets/Ouzen.svg`, `Ouzen.png` (`512×512` RGBA), and `Ouzen.ico` (`10`-frame hybrid PNG+BMP `256..16`) with a faceted crystal-glass hexagonal **O** prism matching the app and launcher palette.
- **Widget fixes**: Safe `EndDraw` recovery with single paint retry, Windows 11 Z-order placement fallbacks, extended rebuild signature, stable ID-based mutations across editor actions, revision-conflict retry, auto-unpause on widget create/apply, and synchronized color/radius controls.
- **Nexus Dock fixes**: Corrected magnification curve and overlap spread, cached BGRA/Direct2D icons, gradient-clipped reflections, removed conflicting `DWMSBT_TRANSIENTWINDOW` backdrop artifact, taskbar-aware edge-bump reveal, settings-item deduplication, live-module timers, and cloned item editor dialogs so Cancel never mutates live items.
- **Carried forward**: Static & Video-only wallpapers, 99 registered widget designs with local prayer times and 2 endpoint-peak audio faces, PecoFence original settings behind a frosted Acrylic blur until enabled, and the dual-pane local File Manager.

## Getting started

| Section | What you can do |
|---|---|
| Home | Preview your desktop, check circular resource gauges, and toggle Nexus Dock instantly. |
| Wallpapers | Import a static image or video, then choose Set as Wallpaper. |
| Widgets | Choose and personalize supported faces. |
| Nexus Dock | Configure floating docks, themes, effects, reflections, modules, and alarms. |
| PecoFence | Enable the organizer to unblur and use the original PecoFence settings. |
| Files | Browse and preview local files and manage panes. |
| Settings | Appearance, language, motion, performance, backups and updates. |

## Actual screenshots

[Full Arabic and English gallery — 32 actual captures from 1.15.0](docs/screens/v1.15.0/README.md).

| Wallpapers (Static & Video) | Widgets |
|---|---|
| ![Wallpapers](docs/screens/v1.15.0/wallpapers-EN.png) | ![Widgets](docs/screens/v1.15.0/widgets-gallery-EN.png) |
| **Nexus Dock** | **PecoFence (Before enabling)** |
| ![Nexus Dock](docs/screens/v1.15.0/nexus-dock-EN.png) | ![PecoFence](docs/screens/v1.15.0/pecofence-EN.png) |
| **File Manager** | **Settings & Appearance** |
| ![File Manager](docs/screens/v1.15.0/files-EN.png) | ![Settings](docs/screens/v1.15.0/settings-appearance-EN.png) |

## Installation

- [EXE installer](https://github.com/osama2005/Ouzen-Desktop/releases/download/v1.15.0/OuzenDesktop-1.15.0-x64-Setup.exe)
- [Portable ZIP](https://github.com/osama2005/Ouzen-Desktop/releases/download/v1.15.0/OuzenDesktop-1.15.0-x64-Portable.zip)
- [Source ZIP](https://github.com/osama2005/Ouzen-Desktop/releases/download/v1.15.0/OuzenDesktop-1.15.0-Source.zip)
- [SHA256SUMS.txt](https://github.com/osama2005/Ouzen-Desktop/releases/download/v1.15.0/SHA256SUMS.txt)

Back up settings before upgrading. Avoid running both editions at once because they share the Windows account's settings. Extract the entire portable ZIP and update it manually. The separate Linux edition currently targets Debian with KDE Plasma/X11; its functionality is not identical to Windows.

## Verification

Version `1.15.0` built on hosted `Windows Server 2025` via GitHub Actions (run `51790764981`), passing portable C++20 tests (including `RulesTests`, `NexusDockTests`, and `AppearanceDefaultsTests`), all `.NET 10` test suites (`142` data/logic checks), the pinned PecoFence Rust build and workspace tests (`cargo test --locked --workspace`), `verify_build.py`, and real bilingual WinUI 3 interaction checks plus **32 curated captures** via `LibraryCheck` (covering File Manager, the in-app borderless TopBar and window buttons, floating bottom dock, Nexus Dock tabs, and blurred PecoFence preview). Interactive installer/upgrade from `1.14.0`, live audio output motion, multi-monitor hardware, and hardware frame-rate benchmarks were not tested on the hosted VM.

C# / WinUI 3 interface, C++20 core and Rust-based PecoFence component with original attribution and licensing retained.

Project by Osama Mohammad Al-Haj.
