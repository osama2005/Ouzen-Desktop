# Ouzen Desktop · Ouzen Minimal

**Version 1.14.0 | Windows 10/11 (64-bit)**

Your desktop, your rules. A free local-first desktop customization and organization suite with Arabic and English interfaces; no account required.

[Windows release](https://github.com/osama2005/Ouzen-Desktop/releases/tag/v1.14.0) · [Separate Linux edition](https://github.com/osama2005/Ouzen-Desktop/releases/tag/linux-v1.0.0) · [Linux screenshots and guide (ZIP)](https://github.com/osama2005/Ouzen-Desktop/releases/download/linux-v1.0.0/OuzenDesktop-Linux-1.0.0-Screenshots-and-Guide.zip) · [العربية](README.ar.md)

![Home](docs/screens/v1.14.0/home-EN.png)

## What's new in 1.14.0

- Cohesive modern interface with a **floating bottom navigation dock & toolbar**, responsive wide/narrow layout, icon-badged page headers, active route pill in the title bar, and refined RTL/LTR spacing and search-icon alignment.
- Clearer Home dashboard, grouped settings, **static & video-only wallpaper library** (GIF and separate live filter removed), and persistent static wallpaper on full exit.
- 99 registered widget designs, including Material-inspired styles, independently customizable Arabic fonts, supported 1×1, 2×2 and 3×3 square presets, and persistent Undo/Redo controls in the empty widget editor state.
- Local calculated prayer times and next-prayer countdown: enter city, coordinates, fixed UTC offset and calculation/Asr convention.
- **Nexus Dock**: full replacement inspired by Winstep Nexus with 7 settings tabs, an interactive hover-magnification preview, live icon reflections, 10 built-in theme presets, 18 internal commands, 9 iconic live modules (Clock, CPU, RAM, Network, Disk, Battery, Recycle Bin, Calendar, Weather), Grid Stacks, Sub-Docks, Launch Pads, and scheduled alarms.
- Two audio-reactive faces use the actual system output endpoint peak and temporal history. If no endpoint is available, the unavailable state is displayed; no spectrum, microphone, automatic playback or track-data claim.
- **PecoFence**: legacy Layout Studio and virtual groups removed; original native organizer settings appear inside the section behind a frosted blur when inactive and unlock clearly when PecoFence is enabled.
- More organized file manager, local preview and panes; review actual file operations before applying.
- Automatic update discovery, appearance and accessibility settings; update installation requires consent.

## Getting started

| Section | What you can do |
|---|---|
| Home | Preview your desktop, check Nexus Dock status, and reach tools quickly. |
| Wallpapers | Import a static image or video, then choose Set as Wallpaper. |
| Widgets | Choose and personalize supported faces. |
| Nexus Dock | Configure floating docks, themes, effects, reflections, modules, and alarms. |
| PecoFence | Enable the organizer to unblur and use the original PecoFence settings. |
| Files | Browse and preview local files and manage panes. |
| Settings | Appearance, language, motion, performance, backups and updates. |

## Actual screenshots

[Full Arabic and English gallery — 30 actual captures from 1.14.0](docs/screens/v1.14.0/README.md).

| Wallpapers (Static & Video) | Widgets |
|---|---|
| ![Wallpapers](docs/screens/v1.14.0/wallpapers-EN.png) | ![Widgets](docs/screens/v1.14.0/widgets-gallery-EN.png) |
| **Nexus Dock** | **Nexus Dock Themes** |
| ![Nexus Dock](docs/screens/v1.14.0/nexus-dock-EN.png) | ![Nexus Dock Themes](docs/screens/v1.14.0/nexus-dock-themes-EN.png) |
| **PecoFence (Before enabling)** | **Settings** |
| ![PecoFence](docs/screens/v1.14.0/pecofence-EN.png) | ![Settings](docs/screens/v1.14.0/settings-appearance-EN.png) |

## Installation

- [EXE installer](https://github.com/osama2005/Ouzen-Desktop/releases/download/v1.14.0/OuzenDesktop-1.14.0-x64-Setup.exe)
- [Portable ZIP](https://github.com/osama2005/Ouzen-Desktop/releases/download/v1.14.0/OuzenDesktop-1.14.0-x64-Portable.zip)
- [Source ZIP](https://github.com/osama2005/Ouzen-Desktop/releases/download/v1.14.0/OuzenDesktop-1.14.0-Source.zip)
- [SHA256SUMS.txt](https://github.com/osama2005/Ouzen-Desktop/releases/download/v1.14.0/SHA256SUMS.txt)

Back up settings before upgrading. Avoid running both editions at once because they share the Windows account's settings. Extract the entire portable ZIP and update it manually. The separate Linux edition currently targets Debian with KDE Plasma/X11; its functionality is not identical to Windows.

## Verification

Version `1.14.0` built on hosted `Windows Server 2025` via GitHub Actions (run `51779064907`), passing portable C++20 tests (including `RulesTests` and `NexusDockTests`), all `.NET 10` test suites, the pinned PecoFence Rust build and workspace tests (`cargo test --locked --workspace`), `verify_build.py` (including the Safe mode shortcut check), and real bilingual WinUI 3 interaction checks and screenshot captures via `LibraryCheck` (covering Nexus Dock tabs, blurred PecoFence preview, Video-only wallpaper filter, and Undo/Redo on an empty widget editor). Interactive installer/upgrade from `1.13.0`, live audio output motion, multi-monitor hardware, and hardware frame-rate benchmarks were not tested on the hosted VM.

C# / WinUI 3 interface, C++20 core and Rust-based PecoFence component with original attribution and licensing retained.

Project by Osama Mohammad Al-Haj.
