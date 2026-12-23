# Ouzen Desktop

[العربية](README.md) · [Download 1.7.0: installer or portable ZIP](https://github.com/osama2005/Ouzen-Desktop/releases/tag/v1.7.0)

A Windows x64 desktop customization app by أسامة محمد الحاج. The desktop shortcut opens Home in WinUI 3. The sidebar gives direct access to all sections, on the left in English and the right in Arabic. Use the fold button in its header. Choose Ouzen Desktop - Quick from Start for the lightweight native controls. The launcher also falls back to Quick if WinUI cannot start. The native background engine stays active when you close the window. Use Exit and restore from the tray to stop it. No account, paid tier or mandatory network connection.

## File Manager in 1.7.0

Ouzen File Manager is a standalone page in the full interface for browsing and working with local files. It does not replace Windows Explorer, change the system taskbar or change file associations. The concept is inspired by [rustyfiles](https://www.rustyfiles.com/); Ouzen uses its own implementation and does not incorporate the rustyfiles application, executable or branding. Previous wallpaper, widget, PecoFence organizer and desktop customization sections remain.

1. Open **File Manager** in the sidebar. Choose a location from **Pinned locations**, choose a folder, or enter a fully qualified local folder path and press **Go**. Use breadcrumbs, Back, Forward and Up. **Pin current folder** and **Unpin current folder** save or remove local location shortcuts.
2. Press **+** to open a new tab (up to eight per pane). Choose **Dual pane** to work with two folders at once or **Single pane** to return to one. Select the active pane, then an individual item. Filename filtering and sorting by name, modified date or size apply within the current folder only. Clear the filename filter field and press Filter to restore the complete bounded result list. Choose **Cancel reading** to stop a pending folder read.
3. **Preview** (or Space on a selected file) displays supported UTF‑8 text up to 256 KiB, supported images up to 16 MiB, and the first page of a PDF up to 24 MiB. Preview does not run executables. Use **Open** or **Open folder in Explorer** for unsupported formats and workflows.
4. **Copy** preserves the source file or folder. In dual-pane mode the destination is the other pane; in single-pane mode you choose the destination folder. Review both paths in the confirmation. Existing destinations are never overwritten. A folder copy is staged before appearing at its final destination; an abrupt shutdown may leave staging files. **Move** and **Rename** stay on the same volume and never overwrite an existing item.
5. **Undo last file move** restores the last moved or renamed file up to 64 MiB only if its Windows identity, modification time, size and main contents remain unchanged and its original path is free. Folder copy/move and deletion have no guaranteed undo; changed files and occupied original paths are not overwritten.
6. **Recycle file** sends one selected regular file on a fixed local drive to the native Windows Recycle Bin. Ouzen offers no permanent-delete command. If Windows warns that recycling is unavailable, cancel that warning. Use the Recycle Bin to restore needed files; never recycle an important file just to test the feature.

**Limits:** a folder view is bounded to 4,000 results and 30,000 scanned names; recursive folder copying is limited to 30,000 entries. There is no whole-device or file-content search, network browsing, device indexing, following NTFS links or cloud placeholders, automatic file movement or changing default Windows applications. Use Windows Explorer for larger folders or unsupported tasks. See [File Manager details](docs/FILE-MANAGER.md).

These actual **1.7.0** captures show the top of the File Manager page on a hosted Windows fixture, including the tabs, pinned locations and folder paths. Scroll down for the file lists and lower action controls.

![Ouzen Desktop 1.7.0 File Manager, English single pane with pinned locations and synthetic folder path](docs/screens/v1.7.0/Files-single-EN.png)
![Ouzen Desktop 1.7.0 File Manager, English dual panes with synthetic local folders](docs/screens/v1.7.0/Files-dual-EN.png)

## Introduced in 1.6.0 (retained in later versions)

- **Window and navigation:** genuine native Windows title bar with proper minimize/maximize/close and drag area; sidebar on the right in Arabic and the left in English. The Graphite & Lime workspace palette uses calm neutral cards; prior palettes and explicitly selected preferences remain.
- **Appearance preview:** in **Settings → Appearance**, try the palette, light/dark/system, accent, typography, scale and sidebar. **Apply appearance** commits the changed style fields; **Cancel preview** or leaving the page discards staged changes. **Restore previous look** restores the last applied style changes, not other settings. Widgets keep their independent appearance and the dock-motion option takes effect on Apply only.
- **Native desktop organization:** optional embedded PecoFence 0.5.7 engine with real fences, live folders, smart fences, tabs, sorting, Peek/search and layout snapshots.
- **Five Arabic widgets:** Arabic weekday & time, Arabic numeral clock, Arabic date, Arabic dual calendar and Arabic month calendar; the earlier 20 Live widget designs remain available.
- **Desktop widget quick edit:** right-click an interactive widget and select **Customize this widget…** for its own appearance, position/size and content. Smart alignment guides help position widgets near peers and screen edges; hold Alt while dragging to bypass the guides. Measure actual rendering cost for visible widgets over 10 seconds.
- **Quick search** (<kbd>Ctrl</kbd> + <kbd>K</kbd>) covers Ouzen destinations, widget designs and existing widgets, Start shortcuts and direct desktop files/folders. Pin available Ouzen actions as local favorites.
- **Temporary workspace:** clean desktop/restore, opt-in profile-cycle keyboard shortcuts and named customization snapshots.
- **Lifecycle:** explicit startup-with-Windows registration in General settings, close-to-tray, and a full exit that restores Windows desktop changes.

![Ouzen Desktop 1.6.0 English home with native Windows title bar and left sidebar](docs/screens/v1.6.0/home-EN.png)
![Appearance live preview, Apply, Cancel and Restore previous look](docs/screens/v1.6.0/settings-appearance-EN.png)

## Desktop Organization · PecoFence

Open **Desktop Organization → Enable organizer** and confirm. Existing legacy Ouzen groups are retained but temporarily hidden. Automatic grouping does not move your files. Create a fence, a live folder portal, or a smart fence using a saved search. **Full organizer settings** opens the original advanced settings; native fence menus expose the original grouping, tabs, rules, exclusions, locking, and presentation options. Use **Show Windows desktop** and **Return to fences** to switch views, or **Stop organizer** to restore normal desktop management. The opt-in **Start organizer when Ouzen starts** choice is separate and off by default.

The embedded organizer uses a separate profile in `%LOCALAPPDATA%\OuzenDesktop\OrganizerEngine` and a dedicated local IPC endpoint, with the shared exclusion mutex preventing concurrent standalone PecoFence. Close the standalone copy before enabling it; its configuration is not imported or modified. The standalone updater, independent startup, usage statistics and automatic plugin checks are disabled. Plugin browsing/install is an explicit user action. Native manual file operations still affect the real files (move, rename or delete, just as Explorer does). Layout snapshots record panel layouts, not file contents. Microsoft Edge WebView2 is needed for the original settings UI.

**Windows desktop icon restoration in 1.7.0:** the rapid transition between the organizer and the Windows desktop has an improved ownership check. The embedded engine stores a private recovery marker at `%LOCALAPPDATA%/OuzenDesktop/OrganizerEngine/icons-hidden.marker` and verifies its own hide request. It does not consult, migrate or remove the standalone PecoFence/OpenFence markers of unknown ownership. If Explorer cannot confirm restoration after a bounded retry, fences remain visible and the temporary transition is rolled back rather than blanking the desktop. Icons hidden independently by the user are not meant to be modified. After a crash in an older release, close the old engine and use Windows' desktop **View** menu to restore the icon visibility you want if necessary. Restoration is not guaranteed when Explorer is hung or the watchdog starts too late to verify its engine; a recognized private Ouzen marker can be recovered on a later own startup.

**Attribution:** actual [Arabic PecoFence stable 0.5.7 source](https://github.com/osama2005/PecoFence/tree/293686b71287668875d2af5270d228d862067ecf), based on [Dayuan Jiang and PecoFence contributors](https://github.com/DayuanJiang/PecoFence), Apache-2.0. See [the pinned source and embedded changes](ThirdParty/PecoFence/README.md). License and third-party notices accompany the engine binaries.

![Desktop Organization page, bundled organizer off until enabled](docs/screens/v1.6.0/desktop-organization-EN.png)

## Arabic widget gallery and quick editing

Open **Widgets → Arabic** for the five Arabic designs. The clock designs offer 12/24-hour time and seconds; Arabic-Indic numerals and typography can be configured. Click a clock to switch 12/24-hour time. Scroll in the month calendar to browse Gregorian months and click the center to return to today. The Hijri value is **calculated civil Hijri**, not a local moon-sighting or government calendar; the displayed date can differ.

Right-click a desktop widget with click-through off to open **Customize this widget…**. Edit Appearance, Size and position, or Content; available fields depend on that widget. Apply affects only that widget; Cancel discards the edits. Native widget style remains independent of the app theme. Enable or disable Smart alignment guides per widget; manual dragging uses the guides, and Alt bypasses them. Automatic grid arrangement remains opt-in.

**System Monitor → Compare widget render costs** (also in the widget context menu) measures actual visible-widget rendering time for 10 seconds. Shared engine cost, CPU and RAM are not attributed to each widget. Results are local measurements, not game-FPS or resource guarantees.

![English widget gallery and existing styles](docs/screens/v1.6.0/widgets-gallery-EN.png)

![All five Arabic widget designs visible in the English catalog](docs/screens/v1.6.0/widgets-arabic-EN.png)


## Quick Search and temporary workspace

Quick Search (<kbd>Ctrl</kbd> + <kbd>K</kbd>) searches bilingual Ouzen settings, saved widgets and widget designs, names of Start menu shortcuts, and immediate files and folders on the desktop. It is not a full-disk or content search. Selecting desktop files/folders and Start shortcuts requires confirmation before opening. Available Ouzen destinations can be saved as local favorites.

**Smart Profiles → Temporary workspace → Clean desktop** temporarily hides Ouzen widgets, docks and legacy groups, restoring the usual view from this page or the tray. It does not hide Explorer icons, desktop files, wallpaper or the PecoFence organizer and is not screen-sharing privacy. Optionally register Ctrl+Alt+Shift+Left/Right or Ctrl+Alt+Shift+F9/F10 for cycling profiles. If a shortcut is unavailable, choose another or retry. Manual selection pauses automatic rules until enabled again. Windows-key shortcuts are not replaced.

Named customization snapshots store profiles, customization settings, widget content and local paths privately on the computer, not the actual files. Preview before restoring; a safety copy of current customization is saved first. Login startup, update settings, shortcut registration and organizer profile remain unchanged; clipboard widgets and Windows taskbar replacement require re-enabling. Delete removes only the named snapshot.

![English quick search dialog before a file query](docs/screens/v1.6.0/quick-search-EN.png)
![Temporary workspace controls in Smart Profiles](docs/screens/v1.6.0/workspace-EN.png)

## Install

On Windows 10 22H2 or Windows 11 x64, use the per-user installer or extract the portable archive in full and open `OuzenDesktop.exe`. Exit the previous installation before updating and select its folder. New installs can use any empty writable folder. The installer is unsigned. Check the published sums after downloading. The desktop application, the full editor and the engine must stay together.

## Appearance and navigation

Use the sidebar fold button to collapse it to icons or expand it again. Narrow windows collapse it by default. If you explicitly expand the sidebar while the window is narrow, Ouzen remembers that choice on reopening. Explicitly collapsing it clears the narrow expansion override. You can also use **Compact sidebar** in **Settings → Appearance**. The animation follows Windows motion preferences and can be reduced under **Settings → Appearance**. Interface sounds are off by default.

Under **Settings → Appearance → Interface palette**, choose Graphite & Lime, Garnet, Cocoa, Indigo, Lagoon, Clay or Ink and Apply appearance. Or apply a theme from **Themes** with **Interface** enabled. Applying a theme does not recolor existing widgets unless you explicitly enable that option; review the separate dock and groups options before applying. Harmattan is bundled. Only installed supported Arabic fonts are selectable; Ruq’ah and Thuluth apply to Arabic headings. Missing fonts fall back safely. The English UI uses Segoe UI.

## Widget arrangement and styling

Choose **Widgets → Edit widgets** and select a card. **Arrange in desktop grid** is per-card and opt-in. Set **Grid spacing** from 0 to 64 px at 100% scaling and apply. Dragging a card manually opts it out of the grid; existing manual positions are not moved. If a card does not fit, reduce its size or spacing, or select another display. Colors can be light, dark or follow Windows for each widget. The pill/island shape and translucency options are appearance settings, not desktop background blur. The 20 designs in Live remain available, in addition to five new Arabic designs.

## Live widgets

In **Widgets → Live**, the eight designs introduced in 1.4.0 join 12 earlier ones, for **20 live designs**. Earlier widgets and their configuration are retained. Choose light or dark and click a card to place it. Previews are static snapshots. On the desktop, leave click-through off to interact.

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

## Desktop controls

In Widgets, select a card to add it. Drag a widget in the editor or resize it from the lower-right corner. Position changes save on release. Use Apply changes to save property edits. Review the sample dock before enabling it, or create a dock and pin your own shortcuts. Desktop Organization retains legacy virtual groups (with the embedded organizer switched off) and can optionally enable PecoFence as described above.

The widget gallery supports Studio and Dots designs in both light and dark. Right-click a desktop card to change its colors. Scroll through the calendar, click agenda entries to mark them done and toggle day/year progress with a click. Steps use a manually entered total. Forecasts are snapshots from Open-Meteo.

## Ouzen Start and taskbar replacement

The optional Dock replacement covers only a compatible visible bottom taskbar on the primary display. Click its **Start** button to search apps by the start of their name. The Windows key still opens native Windows Start. Click **Restore** on the Ouzen bar to return to the original taskbar.

Compatible Windows pins are read-only and loaded from available shortcut files. Some Store, system and policy pins may be unavailable; the original Explorer pins and order are not changed. The running-app list has its own toggle. Secondary taskbars are left alone, and the Windows tray and notifications are not reproduced.

## Wallpapers

Select a card to see its settings. Press it again for a separate details view. Click the large preview to view the file, then choose a display and apply. The blue check marks your selection. A green screen identifies the active wallpaper. Drop a file or folder onto the window, or use the arrow beside Add Wallpaper. Your library starts empty. Starred shows your favorites. The sort menu also contains favorites, list view and the slideshow editor.

## Updates and motion

**From 1.4.0 onward:** in the installed full UI, use **Settings → Updates → Check now** and choose **Download update** when a newer stable version appears. After the size and GitHub SHA‑256 check, choose **Open installer**. This restores temporary Windows changes and opens the normal installer. No download or install starts automatically. The checksum is not a publisher signature.

**From 1.3.0 or earlier, or if the in-app update is unavailable:** exit via **Exit and restore** in the tray and run the x64 installer from [the 1.7.0 release](https://github.com/osama2005/Ouzen-Desktop/releases/tag/v1.7.0) with the same Windows account and existing installation folder. The installer keeps the user data directory.

Portable and unregistered copies are updated manually: close the previous instance, extract the full portable ZIP into a separate folder and open `OuzenDesktop.exe`. Keep the application files together and do not run both versions at the same time. The daily stable-release check can be disabled under Settings → Updates; local manifest verification is separate.

For maintainers: publish a stable latest release with a three-part numeric tag, the matching `OuzenDesktop-<version>-x64-Setup.exe` asset and an available GitHub SHA-256 asset digest. Publishing only a tag or source changes does not feed the updater.

The short page transition follows Windows animation preferences. Use Settings → Appearance → Reduce page motion to turn it off.

## 1.7.0 verification

The exact candidate portable payload passed nine separate hosted Windows Server 2025 runtime lanes after the successful build. Upgrading from 1.6.0 retained prior preferences and the shortcut; the 559 installed application files matched the portable payload, and clean reinstall also matched. Independent actual English and Arabic File Manager UIA tests verified dual panes, tabs, restoring all three synthetic files after clearing the name filter, no-overwrite copy, move, verified undo and actual Windows Recycle Bin membership. The native organizer tests verified four rapid hide/restore cycles, initially user-hidden icons and synthetic standalone/legacy markers untouched, private marker lifecycle, fence and snapshot persistence, mutual exclusion, close-to-tray, true exit, opt-in startup and actual controlled owner-process crash restoration. The embedded engine build passed 1,176 Rust tests; the build passed 39 File Manager fixture checks, with an additional native Recycle Bin check in the hosted capture lane. These are hosted-runner results, not physical Windows 10/11 hardware tests or a guarantee for every failure condition.

The four new screenshots above are actual 1536×864 captures from the exact candidate portable application in Arabic and English, not mockups. [Build, runtime tests and screenshot capture run](https://github.com/osama2005/Ouzen-Desktop/actions/runs/51410184741).

## 1.6.0 screenshot verification

The images labeled 1.6.0 above were captured from the exact production portable payload on separate Arabic and English Windows Server 2025 hosted sessions. The runs pinned the portable SHA-256, rendered these actual pages, captured only the Ouzen window at 1024×720, and completed a normal engine shutdown. All five Arabic designs are visible in the gallery. The Desktop Organization screenshot depicts the organizer **off**, before activation; it is not a capture of the running native PecoFence editor. Screenshots alone are not comprehensive functional or physical Windows 10/11 hardware tests. [Actual capture run](https://github.com/osama2005/Ouzen-Desktop/actions/runs/51393752009).

## Prior release verification (1.5.0)

The exact 1.5.0 package was tested on Windows Server 2025. A fresh installation to a custom path and an in-place 1.4.0 upgrade both succeeded; the shortcut target and the migration profile’s Arabic language and 15 fps preference were retained. All 545 application files matched the portable package in both tests, and the native engine and WinUI opened afterward. The portable app also passed real widget-category navigation and retained both explicit sidebar choices on reopening at 984 DIPs. These are hosted-runner checks, not physical Windows 10 or Windows 11 testing.

A separate Windows Server 2025 run of the same package created the replacement Dock, hid the original primary taskbar only after the Dock was visible, and opened the native Ouzen Start popup through real mouse input. The popup listed installed apps. Its **Restore Windows taskbar** button restored the same Explorer taskbar and original work area and cleared the replacement flag. The compatible-pins setting was visible, but the test did not cover every pin or launch every listed app. The Windows key remains assigned to native Windows Start.

![Ouzen Start lists apps installed in the test environment](docs/screens/v1.5.0/native-start-EN.png)

### Actual application screenshots

These are historical real English-language stills from the tested preceding 1.5.0 app, not new 1.7.0 captures.

![Home with collapsed sidebar](docs/screens/v1.5.0/home-EN.png)

![Appearance settings and interface palette](docs/screens/v1.5.0/settings-appearance-EN.png)

![Widget gallery and visible categories](docs/screens/v1.5.0/widgets-EN.png)


## Build on Windows

Start from a clean checkout. Use .NET 10 SDK, a Windows SDK with the XAML tools, MinGW-w64 x64 POSIX, Python 3 and NSIS 3. Run `./Build.ps1` in PowerShell. The build runs the policy and data checks. Its outputs go into `artifacts`. The optional `-SkipInstaller` switch builds the application folder only.

For a split build run `bash build/native.sh` with a Debian MinGW-w64 POSIX toolchain, copy the two native output executables into a separate directory on the Windows build machine and run `./Build.ps1 -NativeDirectory C:\path\to\native`. Windows compiles the XAML and generates the PRI resource index. Use [the test checklist](Ouzen.Desktop.Tests/Windows-checklist.md) for hardware and display checks.

## Privacy and limitations

Application state is stored in `%LOCALAPPDATA%\OuzenDesktop`. Logs and backups may include private paths, notes and other personal data. Review before sharing. Optional weather lookups send supplied coordinates to Open-Meteo. Video playback relies on Windows codecs. Windows handles taskbar styling and system color settings. Sensor data and game FPS are only available when a supported source exists. Installer execution requires explicit confirmation.

## Typography

Ouzen includes [Harmattan](https://fonts.google.com/specimen/Harmattan) Regular and Bold for local use under the [SIL Open Font License](Assets/Fonts/OFL.txt).
