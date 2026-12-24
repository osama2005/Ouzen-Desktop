# Ouzen Desktop 1.9.0 — User Guide
[العربية](README.ar.md) · [Overview](README.md) · [Current screenshots](docs/screens/v1.9.0/README.md)

## Installation
Use the installer or extract the entire portable ZIP before opening `OuzenDesktop.exe`. Keep the same install directory when upgrading and retain a local customization backup. Do not run two instances. Windows 10 22H2/11 x64 are supported targets. Closing to tray and startup with Windows are optional.

## Appearance and navigation
The Arabic sidebar is on the right and English on the left; collapse it to icons. Use the native title bar for dragging and window controls. Preview theme, accent and font in one draft, then apply, cancel or restore the prior appearance. Widget-specific styling remains independent. Reduced-motion preference is respected; glass styling does not imply true desktop blur.

## Widget Studio
Add and customize existing widgets independently. Studio combines supported live clock/battery and system-media content, and the last real saved weather snapshot; unavailable readings are never invented. No live weather claim without actual data.

## Desktop map, templates and organization
The visual monitor map lets you move or nudge eligible existing Ouzen items, preview and apply a layout, and undo a matching revision/topology. Four layout templates arrange existing items only, without creating widgets or moving user files. A single PecoFence move is handled separately with safeguards. The embedded organizer is optional.

## Adaptive dock and performance
Match an active application's executable name to an optional floating-dock rule; rules do not silently change taskbar replacement or system settings. Restore Windows taskbar when needed; Windows key retains its native Start menu. Optional performance-aware scheduling throttles hidden/offscreen updates; game throttling requires actual detected gameplay. Measured counters do not promise a fixed speedup or per-widget CPU/RAM.

## File Manager
Use tabs, dual panes, local filters and preview; see [scope and limits](docs/FILE-MANAGER.md). Batch rename visible selected local regular files, preview every target, then explicitly apply. Maximum 64 files, 64 MiB each and 128 MiB total. Collisions, case-only changes and swaps are rejected. Guarded session undo never overwrites a later replacement; keep a backup.

## Quick tools, workspace, wallpapers
Ctrl+K searches bounded local names/settings/widgets, not the entire disk. Optional session clipboard captures only chosen text. Notes and tasks share desktop widget data. Focus timer can mute Ouzen cues; Windows Do Not Disturb remains a separate system setting. Workspace save/restore is manual, and protected windows are outside scope. Clean desktop is not screen-sharing privacy and does not hide PecoFence. Import your own local wallpaper media; video needs supported system codecs.

## Updates and verification
Check stable releases in Settings. Installer handoff is explicit and follows digest/size verification; portable users update manually.
The hosted Windows 1.9.0 build passed and all 37 runtime lanes passed on the exact same package: 26 in the [original run](https://github.com/osama2005/Ouzen-Desktop/actions/runs/51545088618), 7 in the [first supplemental run](https://github.com/osama2005/Ouzen-Desktop/actions/runs/51551915243), and 4 in the [second supplemental run](https://github.com/osama2005/Ouzen-Desktop/actions/runs/51553190232). Only external test fixtures were corrected; no package was rebuilt in the supplements. Clean installation, upgrade from 1.8.0 with settings preserved, and Arabic/English runtime functions were exercised. Physical multi-monitor and pointer behavior on actual machines, every Windows 10/11 hardware configuration and FPS measurement were not established. The 52 reviewed screenshots are from the exact package, with synthetic test-account data, not mockups. Positive native placement of non-elevated windows was not verified on this hosted runner.

## Build on Windows
Start from a clean checkout. Use .NET 10 SDK, a Windows SDK with XAML tools, MinGW-w64 x64 POSIX, Python 3, NSIS 3 and the Rust toolchain required by the bundled organizer. Run `./Build.ps1` in PowerShell; the build runs policy/data checks and places outputs under `artifacts`. The `-SkipInstaller` option builds the application folder without the installer.

For a split build, run `bash build/native.sh` with Debian MinGW-w64 POSIX, copy the two native executables into a separate directory on Windows, then run `./Build.ps1 -NativeDirectory C:\path\to\native`. Windows compiles XAML and generates the PRI resource index. See [the hardware checklist](Ouzen.Desktop.Tests/Windows-checklist.md) and pinned organizer build script.

The UI is C# / WinUI 3, engine C++20 and bundled organizer Rust. See [PecoFence notices](ThirdParty/PecoFence/README.md).
Project by أسامة محمد الحاج.
