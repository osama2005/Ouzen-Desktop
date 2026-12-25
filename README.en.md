# Ouzen Desktop · Ouzen Minimal

**Version 1.13.0 | Windows 10/11 (64-bit)**

Your desktop, your rules. A free local-first desktop customization and organization suite with Arabic and English interfaces; no account required.

[Windows release](https://github.com/osama2005/Ouzen-Desktop/releases/tag/v1.13.0) · [Separate Linux edition](https://github.com/osama2005/Ouzen-Desktop/releases/tag/linux-v1.0.0) · [Linux screenshots and guide (ZIP)](https://github.com/osama2005/Ouzen-Desktop/releases/download/linux-v1.0.0/OuzenDesktop-Linux-1.0.0-Screenshots-and-Guide.zip) · [العربية](README.ar.md)

![Home](docs/screens/v1.13.0/home-EN.png)

## What's new

- Cohesive modern interface with a **floating bottom navigation dock & toolbar**, responsive wide/narrow layout, icon-badged page headers, and an active route pill in the title bar.
- Clearer Home dashboard, grouped settings, **static & video-only wallpaper library** (GIF and separate live filter removed), and persistent static wallpaper on full exit.
- 99 registered widget designs, including Material-inspired styles, independently customizable Arabic fonts and supported 1×1, 2×2 and 3×3 square presets.
- Local calculated prayer times and next-prayer countdown: enter city, coordinates, fixed UTC offset and calculation/Asr convention.
- **Nexus Dock**: full replacement inspired by Winstep Nexus with an interactive hover-magnification preview, live icon reflections, 10 built-in theme presets, 18 internal commands, 9 iconic live modules (Clock, CPU, RAM, Network, Disk, Battery, Recycle Bin, Calendar, Weather), Grid Stacks, Sub-Docks, Launch Pads, and scheduled alarms.
- Two audio-reactive faces use the actual system output endpoint peak and temporal history. If no endpoint is available, the unavailable state is displayed; no spectrum, microphone, automatic playback or track-data claim.
- **PecoFence**: original native organizer settings appear inside the section behind a frosted blur when inactive and unlock clearly when PecoFence is enabled (legacy Layout Studio and virtual groups removed).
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

[Full Arabic and English gallery — 189 actual captures](docs/screens/v1.13.0/README.md). Covers all 139 previous subjects plus new designs.

| Wallpapers | Widgets |
|---|---|
| ![Wallpapers](docs/screens/v1.13.0/wallpapers-EN.png) | ![Widgets](docs/screens/v1.13.0/widgets-gallery-EN.png) |
| **Dock** | **Settings** |
| ![Dock](docs/screens/v1.13.0/dock-EN.png) | ![Settings](docs/screens/v1.13.0/settings-appearance-EN.png) |

## Installation

- [EXE installer](https://github.com/osama2005/Ouzen-Desktop/releases/download/v1.13.0/OuzenDesktop-1.13.0-x64-Setup.exe)
- [Portable ZIP](https://github.com/osama2005/Ouzen-Desktop/releases/download/v1.13.0/OuzenDesktop-1.13.0-x64-Portable.zip)
- [Source ZIP](https://github.com/osama2005/Ouzen-Desktop/releases/download/v1.13.0/OuzenDesktop-1.13.0-Source.zip)

Back up settings before upgrading. Avoid running both editions at once because they share the Windows account's settings. Extract the entire portable ZIP and update it manually. The separate Linux edition currently targets Debian with KDE Plasma/X11; its functionality is not identical to Windows.

## Verification

The package built on hosted Windows Server 2025 and passed 65 actual same-package verification lanes, including clean installation, upgrade from 1.12.0 with preferences preserved, PecoFence virtual arrangement and undo, the 99 registered widget design names, widget sizes, typography and prayer-time options. Actual bilingual screenshots may contain a small genuine shortcut hint in the title bar or part of the Quick Tools title without obstructing controls or content. No actual audio output endpoint was available in the hosted environment; the unavailable state was verified, not audible-motion or actual audio-level performance. Elevated-window refusal was verified; an ordinary-account positive window test was unavailable. The personal HP, all Windows versions, multi-monitor hardware, and measured hardware frame rates were not tested.

C# / WinUI 3 interface, C++20 core and Rust-based PecoFence component with original attribution and licensing retained.

Project by Osama Mohammad Al-Haj.
