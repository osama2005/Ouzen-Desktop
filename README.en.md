# Ouzen Desktop

[العربية](README.md) · [Download 1.4.0: installer or portable ZIP](https://github.com/osama2005/Ouzen-Desktop/releases/tag/v1.4.0)

A Windows x64 desktop customization app by أسامة محمد الحاج. The desktop shortcut opens Home in WinUI 3. The left sidebar gives direct access to all sections. Arabic controls use right-to-left text. Select the logo to collapse the sidebar. Choose Ouzen Desktop - Quick from Start for the lightweight native controls. The launcher also falls back to Quick if WinUI cannot start. The native background engine stays active when you close the window. Use Exit and restore from the tray to stop it. No account, paid tier or mandatory network connection.

## Install

On Windows 10 22H2 or Windows 11 x64, use the per-user installer or extract the portable archive in full and open `OuzenDesktop.exe`. Exit the previous installation before updating and select its folder. New installs can use any empty writable folder. The installer is unsigned. Check the published sums after downloading. The desktop application, the full editor and the engine must stay together.

## Live widgets in 1.4.0

In **Widgets → Live**, eight new designs join the 12 existing ones, for **20 live designs**. Earlier widgets and their configuration are retained. Choose light or dark and click a card to place it. Previews are static snapshots. On the desktop, leave click-through off to interact.

| New design | How to use it |
| --- | --- |
| Instrument gauge | Click to cycle CPU, RAM and GPU. |
| Metro time | Shows local time and date. Click to switch between 12 and 24 hours. |
| Bento dashboard | Shows local time, date and battery. Click to switch between charge and remaining time when Windows reports it. |
| Prism progress | Click to switch between progress through the day and battery level. |
| Glass focus | Set the duration in the editor and use the start/pause and reset buttons. |
| Dot matrix clock | Shows local time and date in a dot-matrix layout. Click to switch between 12 and 24 hours. |
| Zen audio | Previous, play/pause and next via Windows media keys. Bars follow system output, not the track’s metadata. |
| Terminal telemetry | Click to switch between CPU and RAM. The chart uses up to 42 observed samples. |

A dash or status message indicates unavailable data, such as an unavailable battery or audio output. Media controls require a player that responds to Windows media keys. Audio meters use the default playback output, not the microphone, and do not record audio. Activity is throttled by visibility and power conditions; live widget motion stops in gaming mode.

![New live widget designs in the light English gallery](docs/screens/v1.4.0/Live-References-Light-EN.png)

![New live widget designs in the dark English gallery](docs/screens/v1.4.0/Live-References-Dark-EN.png)

## Desktop controls

In Widgets, select a card to add it. Drag a widget in the editor or resize it from the lower-right corner. Position changes save on release. Use Apply changes to save property edits. Review the sample dock before enabling it, or create a dock and pin your own shortcuts. Desktop Organization creates virtual groups and leaves the source files in place.

The widget gallery supports Studio and Dots designs in both light and dark. Right-click a desktop card to change its colors. Scroll through the calendar, click agenda entries to mark them done and toggle day/year progress with a click. Steps use a manually entered total. Forecasts are snapshots from Open-Meteo.

The optional desktop dock can hide the primary Explorer taskbar temporarily. Click the clock to restore it. A separate recovery process watches for unexpected engine termination. The Windows notification area is unavailable while hidden. Replacement uses a solid fixed bar at the bottom of the primary display; floating-only style and position controls do not apply. The Start button opens the real Windows Start menu, and the clock restores the Windows taskbar. Secondary taskbars remain in place. Start with Windows and starting minimized are separate options under Settings → General.

## Wallpapers

Select a card to see its settings. Press it again for a separate details view. Click the large preview to view the file, then choose a display and apply. The blue check marks your selection. A green screen identifies the active wallpaper. Drop a file or folder onto the window, or use the arrow beside Add Wallpaper. Your library starts empty. Starred shows your favorites. The sort menu also contains favorites, list view and the slideshow editor.

## Updates and motion

**Upgrading from 1.3.0:** exit via **Exit and restore** in the tray and run the x64 installer from [the 1.4.0 release](https://github.com/osama2005/Ouzen-Desktop/releases/tag/v1.4.0) manually once. Use the same Windows account and installation folder. The installer keeps the user data directory.

**After installing 1.4.0:** in the full UI, choose **Settings → Updates → Check now**. When a newer stable release is shown, choose **Download update**. The app checks the installer’s size and GitHub’s SHA-256. Then confirm **Open installer** to close Ouzen, restore its temporary Windows changes and open the normal installer. Neither download nor installation starts automatically. The checksum is not a publisher signature, and Windows may still show an unsigned-publisher warning.

Portable and unregistered copies are updated manually: close the previous instance, extract the full portable ZIP into a separate folder and open `OuzenDesktop.exe`. Keep the application files together and do not run both versions at the same time. The daily stable-release check can be disabled under Settings → Updates; local manifest verification is separate.

For maintainers: publish a stable latest release with a three-part numeric tag, the matching `OuzenDesktop-<version>-x64-Setup.exe` asset and an available GitHub SHA-256 asset digest. Publishing only a tag or source changes does not feed the updater.

The short page transition follows Windows animation preferences. Use Settings → Appearance → Reduce page motion to turn it off.

## Release verification

**Verification for 1.4.0:** CI on Windows Server 2025 covered a custom installation path, a match across 545 portable payload files, and an upgrade from 1.3.0 preserving settings and the shortcut. Primary taskbar replacement and restoration after normal exit and an engine crash passed. The updater passed 27 fixtures with simulated GitHub responses; a live newer-release installer was not downloaded and launched. These gallery captures show native previews from the tested build, not verification of every new gesture or a Start-button click. Physical Windows 10 and 11 devices were not tested.

## Build on Windows

Start from a clean checkout. Use .NET 10 SDK, a Windows SDK with the XAML tools, MinGW-w64 x64 POSIX, Python 3 and NSIS 3. Run `./Build.ps1` in PowerShell. The build runs the policy and data checks. Its outputs go into `artifacts`. The optional `-SkipInstaller` switch builds the application folder only.

For a split build run `bash build/native.sh` with a Debian MinGW-w64 POSIX toolchain, copy the two native output executables into a separate directory on the Windows build machine and run `./Build.ps1 -NativeDirectory C:\path\to\native`. Windows compiles the XAML and generates the PRI resource index. Use [the test checklist](Ouzen.Desktop.Tests/Windows-checklist.md) for hardware and display checks.

## Privacy and limitations

Application state is stored in `%LOCALAPPDATA%\OuzenDesktop`. Logs and backups may include private paths, notes and other personal data. Review before sharing. Optional weather lookups send supplied coordinates to Open-Meteo. Video playback relies on Windows codecs. Windows handles taskbar styling and system color settings. Sensor data and game FPS are only available when a supported source exists. Installer execution requires explicit confirmation.

## Typography

Ouzen includes [Harmattan](https://fonts.google.com/specimen/Harmattan) Regular and Bold for local use under the [SIL Open Font License](Assets/Fonts/OFL.txt).
