# Ouzen Desktop

[العربية](README.md) · [Releases](https://github.com/osama2005/Ouzen-Desktop/releases)

A Windows x64 desktop customization app by أسامة محمد الحاج. The desktop shortcut opens Home in WinUI 3. The left sidebar gives direct access to all sections. Arabic controls use right-to-left text. Select the logo to collapse the sidebar. Choose Ouzen Desktop - Quick from Start for the lightweight native controls. The launcher also falls back to Quick if WinUI cannot start. The native background engine stays active when you close the window. Use Exit and restore from the tray to stop it. No account, paid tier or mandatory network connection.

## Install

On Windows 10 22H2 or Windows 11 x64, use the per-user installer or extract the portable archive in full and open `OuzenDesktop.exe`. Exit the previous installation before updating and select its folder. New installs can use any empty writable folder. The installer is unsigned. Check the published sums after downloading. The desktop application, the full editor and the engine must stay together.

![Home with desktop preview and quick actions](Ouzen.Desktop.Tests/Screens/Home-EN.png)

## Live widgets in 1.3.0

Choose Widgets → Live → White or Dark. Studio and Dots remain available. Hover over a card for instructions, then click to place it. The gallery uses snapshots rendered by the native engine. Interaction happens on the desktop. Leave click-through off for direct input.

![Live designs](Ouzen.Desktop.Tests/Screens/Live-Dark-EN.png)
![Light designs](Ouzen.Desktop.Tests/Screens/Live-EN.png)

- Click the activity rings to select CPU, RAM or GPU. Switch between CPU and RAM on the dial or resource graph. Click the network graph for uploads or downloads and the battery cells for estimated runtime. Missing data is shown as a dash.
- Listening and Audio strip share a playback peak meter. No microphone input or audio recording is involved. Scroll for system volume. Click to toggle playback, or use previous and next on the strip. Controls depend on player support for Windows media commands.
- Click the flip clock to show minutes and seconds, the orbit clock for 12/24 hours or the day arc for remaining time. Click the focus dial to start or pause, right-click to reset.
- Use the left and right halves of the manual water tracker to subtract or add 250 ml. Set the amount and goal in the editor. There is no automatic reset.

## Desktop controls

In Widgets, select a card to add it. Drag a widget in the editor or resize it from the lower-right corner. Position changes save on release. Use Apply changes to save property edits. Review the sample dock before enabling it, or create a dock and pin your own shortcuts. Desktop Organization creates virtual groups and leaves the source files in place.

The widget gallery supports Studio and Dots designs in both light and dark. Right-click a desktop card to change its colors. Scroll through the calendar, click agenda entries to mark them done and toggle day/year progress with a click. Steps use a manually entered total. Forecasts are snapshots from Open-Meteo.

![Light widgets](Ouzen.Desktop.Tests/Screens/Widgets-EN.png)
![Dark widgets](Ouzen.Desktop.Tests/Screens/Widgets-Dark-EN.png)

The optional desktop dock can hide the primary Explorer taskbar temporarily. Click the clock to restore it. A separate recovery process watches for unexpected engine termination. The Windows notification area is unavailable while hidden. Check compatibility on your Windows build.

## Wallpapers

![The Windows wallpaper library](Ouzen.Desktop.Tests/Screens/Library-EN.png)

Select a card to see its settings. Press it again for a separate details view. Click the large preview to view the file, then choose a display and apply. The blue check marks your selection. A green screen identifies the active wallpaper. Drop a file or folder onto the window, or use the arrow beside Add Wallpaper. Your library starts empty. Starred shows your favorites. The sort menu also contains favorites, list view and the slideshow editor.

## Updates and motion

Starting with version 1.1.0 the native engine checks the latest stable GitHub release once per day, including when only the tray is active. Disable automatic checks under Settings → Updates or choose Check now. Only a normal public HTTPS request is made. The helper sends no personal settings or telemetry. The download button opens this repository’s release page. Installation stays manual. Older versions require a manual upgrade. To notify users, publish a full release with a three-part numeric tag like v1.3.0 and the Windows installer, and mark it as latest.

The short page transition follows Windows animation preferences. Use Settings → Appearance → Reduce page motion to turn it off.

## Build on Windows

Start from a clean checkout. Use .NET 10 SDK, a Windows SDK with the XAML tools, MinGW-w64 x64 POSIX, Python 3 and NSIS 3. Run `./Build.ps1` in PowerShell. The build runs the policy and data checks. Its outputs go into `artifacts`. The optional `-SkipInstaller` switch builds the application folder only.

For a split build run `bash build/native.sh` with a Debian MinGW-w64 POSIX toolchain, copy the two native output executables into a separate directory on the Windows build machine and run `./Build.ps1 -NativeDirectory C:\path\to\native`. Windows compiles the XAML and generates the PRI resource index. Use [the test checklist](Ouzen.Desktop.Tests/Windows-checklist.md) for hardware and display checks.

## Privacy and limitations

Application state is stored in `%LOCALAPPDATA%\OuzenDesktop`. Logs and backups may include private paths, notes and other personal data. Review before sharing. Optional weather lookups send supplied coordinates to Open-Meteo. Video playback relies on Windows codecs. Windows handles taskbar styling and system color settings. Sensor data and game FPS are only available when a supported source exists. Automatic installer execution is disabled.

## Typography

Ouzen includes [Harmattan](https://fonts.google.com/specimen/Harmattan) Regular and Bold for local use under the [SIL Open Font License](Assets/Fonts/OFL.txt).
