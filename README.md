# Ouzen Desktop 1.0.1 Preview

**Your Desktop, Your Rules.**  
Project by أسامة محمد الحاج.

[العربية](README.ar.md) · [Release notes](https://github.com/osama2005/Ouzen-Desktop/releases/tag/v1.0.1-preview)

Customize wallpapers, widgets, shortcuts and desktop groups on Windows 10 22H2 or Windows 11 x64. Quick view uses a native C++ launcher. The full editor uses WinUI 3. Your settings stay on your computer.

[Windows x64 installer](https://github.com/osama2005/Ouzen-Desktop/releases/download/v1.0.1-preview/OuzenDesktop-1.0.1-Preview-x64-Setup.exe) · [Portable ZIP](https://github.com/osama2005/Ouzen-Desktop/releases/download/v1.0.1-preview/OuzenDesktop-1.0.1-Preview-x64-Portable.zip) · [Source ZIP](https://github.com/osama2005/Ouzen-Desktop/releases/download/v1.0.1-preview/OuzenDesktop-1.0.1-Preview-Source.zip) · [SHA-256](https://github.com/osama2005/Ouzen-Desktop/releases/download/v1.0.1-preview/SHA256SUMS.txt)

**Preview build.** The binaries are unsigned. Quick view and the engine were tested under Wine. The full editor could not start in that environment. Native Windows validation is pending.

![Arabic Quick view in the test environment](Ouzen.Desktop.Tests/Screens/Quick-Home-AR.png)

## Quick start

Use the installer or extract the entire portable archive and open OuzenDesktop.exe. Keep all runtime files together. When upgrading, exit from the tray if running, then install over the existing copy with the same Windows account. Windows 10 starts with Quick view. Windows 11 requests the full interface by default. Both Start menu shortcuts accept the same installed files. Use Ouzen Desktop - Quick or Ouzen Desktop - Full after closing the current window. The corresponding command-line switches are --quick and --full. Ctrl+1 through Ctrl+6 select a Quick section. F5 refreshes it. The Quick settings page includes the 15 FPS power-saving preset. Select Open full interface for the WinUI library and advanced editors. Select Mountain Lake or Blue Current and preview it before applying. On battery, live playback pauses by default. The tray menu reopens the UI and exits the engine. Exit through the tray before moving files or uninstalling. Avoid running two copies from different directories.

The launcher uses base Windows libraries. It opens a native window before starting the engine or WinUI. The launcher exits once the managed window reports readiness. A missing or unresponsive managed runtime leaves Quick view available. Review %LOCALAPPDATA%\OuzenDesktop\startup.log and any ui.log or engine.log locally before sharing. Diagnostic details can include paths. A damaged SQLite catalogue is backed up under Recovery before creating an empty library.

Data lives under %LOCALAPPDATA%\OuzenDesktop. Settings support backup and recovery. Removing an entry unlinks it from the library. The original media stays in place. The uninstaller keeps personal data. Remove startup registration in the UI before moving a portable copy. After an interrupted shutdown, open Settings → Advanced to leave safe mode. Starting the core with --safe also suppresses live backgrounds and panels. Restore the original wallpaper while all displays and original files are available.

The application changes an individual shortcut icon only on confirmation. Restore that icon separately on Personalization. Windows Settings handles taskbar and Windows color changes. Shell integration for live surfaces depends on the Explorer version. Windows N needs the media components for video. Temperature and game FPS are unavailable. Desktop layout previews are schematic. Weather is fetched from [Open-Meteo](https://open-meteo.com/) only on explicit request using the supplied coordinates. The clipboard preview is opt-in and may show sensitive text to anyone nearby. Personal JSON backups can contain notes and local paths. Do not share them publicly.

## Build source

Use .NET SDK 10, a recent x64 POSIX-thread MinGW-w64 compiler with windres, Python 3 and NSIS 3. On Windows, open PowerShell in the source directory with these tools on PATH and run .\Build.ps1. Add -SkipInstaller to produce only the application directory. In a Debian environment, install the equivalent cross tools and run bash build/cross.sh. NuGet restore uses the package versions in the two project files. No external project or release credentials are required. The generated artifacts directory contains the Windows binaries.

The UI uses the Windows App SDK self-contained runtime, C# and CommunityToolkit.Mvvm. Shell.xaml is embedded and loaded by WinUI XamlReader. The cross build merges the generated WinRT registrations with the DPI-aware application manifest. The native engine is one C++20 translation unit with modular headers, a per-session mutex, a user-only local pipe, Explorer notifications and event-driven timers. No administrator service or browser host is installed.

The IPC protocol uses a little-endian 32-bit size and UTF-8 JSON in each direction with a one-byte client acknowledgment. The pipe rejects remote clients. Each side checks the other executable path. The engine accepts configuration changes only against the current revision. Local backups and a recovery marker protect application state. The SQLite database stores media metadata, optional history, themes and icon layouts. The archive reader accepts only a restricted JSON manifest and an optional verified media entry. It never uses archive entry names as filesystem destinations. The original video source is build/ribbons.cpp, rendered as 1600 × 900 RGB24 at 30 frames per second and encoded with H.264.

## Validation

The source bundle includes native policy tests and .NET tests for SQLite, backup validation and theme package handling, plus a Windows smoke script, a resource measurement script and a validation checklist. Use a dedicated Windows test account for desktop and recovery tests. The Quick view and native engine have also been exercised under Wine in an isolated guest. The full WinUI interface failed to start in that environment. No native Windows smoke test or hardware benchmark is claimed here.

The local updater accepts an adjacent release file and JSON containing app, version, file, sha256 and changes. The app field is Ouzen Desktop. A matching digest detects file corruption. Check publisher identity separately. Update packages are never executed by this feature.
