# Ouzen Desktop

[العربية](README.md) · [Releases](https://github.com/osama2005/Ouzen-Desktop/releases)

A Windows x64 desktop customization app by أسامة محمد الحاج. The desktop shortcut opens Home in WinUI 3. The left sidebar gives direct access to all sections. Arabic controls use right-to-left text. Select the logo to collapse the sidebar. Choose Ouzen Desktop - Quick from Start for the lightweight native controls. The launcher also falls back to Quick if WinUI cannot start. The native background engine stays active when you close the window. Use Exit and restore from the tray to stop it. No account, paid tier or mandatory network connection.

## Install

On Windows 10 22H2 or Windows 11 x64, use the per-user installer or extract the portable archive in full and open `OuzenDesktop.exe`. Exit the previous installation before updating. The installer is unsigned. Check the published sums after downloading. The desktop application, the full editor and the engine must stay together.

![Home with desktop preview and quick actions](Ouzen.Desktop.Tests/Screens/Home-EN.png)

## Desktop controls

In Widgets, select a card to add it. Drag a widget in the editor or resize it from the lower-right corner. Position changes save on release. Use Apply changes to save property edits. Review the sample dock before enabling it, or create a dock and pin your own shortcuts. Desktop Organization creates virtual groups and leaves the source files in place.

## Wallpapers

![The Windows wallpaper library](Ouzen.Desktop.Tests/Screens/Library-EN.png)

Select a card to see its settings. Press it again for a separate details view. Click the large preview to view the file, then choose a display and apply. The blue check marks your selection. A green screen identifies the active wallpaper. Drop a file or folder onto the window, or use the arrow beside Add Wallpaper. The local Gallery lets you restore removed built-ins. The sort menu also contains favorites, list view and the slideshow editor.

## Build on Windows

Start from a clean checkout. Use .NET 10 SDK, a Windows SDK with the XAML tools, MinGW-w64 x64 POSIX, Python 3 and NSIS 3. Run `./Build.ps1` in PowerShell. The build runs the policy and data checks. Its outputs go into `artifacts`. The optional `-SkipInstaller` switch builds the application folder only.

For a split build run `bash build/native.sh` with a Debian MinGW-w64 POSIX toolchain, copy the two native output executables into a separate directory on the Windows build machine and run `./Build.ps1 -NativeDirectory C:\path\to\native`. Windows compiles the XAML and generates the PRI resource index. Use [the test checklist](Ouzen.Desktop.Tests/Windows-checklist.md) for hardware and display checks.

## Privacy and limitations

Application state is stored in `%LOCALAPPDATA%\OuzenDesktop`. Logs and backups may include private paths, notes and other personal data. Review before sharing. Optional weather lookups send supplied coordinates to Open-Meteo. Video playback relies on Windows codecs. Windows handles taskbar styling and system color settings. Sensor data and game FPS are only available when a supported source exists. Automatic installer execution is disabled.
