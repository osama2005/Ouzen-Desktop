# Windows acceptance checklist

Use a clean local Windows profile. The automated Server checks cover launch, UI handoff and package integrity. Hardware testing on the client versions remains separate.

## Automated Windows integration

Run `WindowsIntegration.ps1` only on a disposable GitHub-hosted Windows worker with an unused user profile. It verifies the silent installer against every file in the portable archive and starts the default shortcut target without arguments. The hosted check captures the actual WinUI client area at 1536 × 864, including loaded thumbnails, in both languages. Native window caption buttons are drawn separately by Windows. It checks 15 screens in each language, starting at Home. The test invokes the card and filter controls, searches, switches tabs, opens wallpaper details, adds and duplicates a clock, creates a desktop group and undoes those changes. It also verifies each navigation route, native Quick settings, single-engine reconnection and uninstall with retained data. The optional PreviousInstaller parameter checks the pinned 1.0.2 release, exercises a per-user upgrade, verifies the saved settings and starts Home using the desktop link. The hosted script also seeds an isolated cached version to verify notification text and the action button in both languages. It measures navigation to the next composition callback and separately checks the public GitHub endpoint. It never publishes a test version. The environment flag and hosted-runner guard keep these captures and sample actions out of ordinary sessions.

## Setup and IPC

- [ ] Use a standard local account on Windows 10 22H2 and Windows 11 x64 with Media Foundation. Install without elevation and disconnect the network.
- [ ] Run Smoke.ps1 in a clean test account with the default tray setting. It starts the UI twice and checks the same native process survives. Verify Quick connects and responds to Ctrl+1 through Ctrl+6. Open the full interface, check Home and select Wallpapers to load the grid. Verify the launcher exits only after UI readiness. In a disposable portable copy, omit the managed EXE and check that the launcher reports failure and keeps Quick usable.
- [ ] Close the UI and use the tray to reopen Settings. Choose exit and check that neither process remains. Confirm the desktop matches its original state.
- [ ] Check that a second launch activates the existing window. Test safe mode, a bad settings file with a known good backup, full storage and recovery after an unclean shutdown in a disposable profile.
- [ ] Enable and disable login startup and check the per-user registration. Uninstall and check that only application entries were removed. User data must remain available.

## Display, media and power

- [ ] Try Arabic RTL and English LTR at 100%, 125%, 150% and 200% DPI. Include 1280 × 720, 1920 × 1080, 2560 × 1440, ultrawide and 3840 × 2160. Check for clipped controls and focus order.
- [ ] Confirm that Mountain Lake restores to the previous wallpaper. Test different images on two monitors, one to the left of the primary. Check span, monitor disconnect and return.
- [ ] Test Blue Current at all four frame caps, then a silent GIF, a video with audio, an unsupported codec and a damaged file. Verify no top-level window obscures the icons. Check mouse and output-volume response.
- [ ] Change Explorer, DPI and display configuration during playback. Lock and unlock, sleep and resume, unplug and reconnect AC, and verify automatic recovery.
- [ ] Check full-screen detection and game mode with a borderless game and a Direct3D exclusive game. Compare the selected manual profile and post-game state.

## Interaction

- [ ] Add, resize, duplicate, lock and remove a panel. Exercise click-through, countdown, long Arabic notes, task toggles, media controls, volume and recycle bin. Confirm the clipboard does not appear without opt-in.
- [ ] Move docks across all edges and displays. Open a pinned file, directory, app and HTTPS URL. Reorder entries and test auto-hide. Verify the original Windows taskbar.
- [ ] Apply smart selection and undo it. Confirm all desktop file paths, timestamps and file counts are unchanged. Save and restore desktop icon positions with automatic arrangement disabled.
- [ ] Change a disposable .lnk icon, restore its original icon, check that the shortcut target did not change, and repeat with a CUR file.
- [ ] Import a valid visual theme, test selective application and export. Import an invalid archive and confirm no file outside the local theme directory changes.

## Performance measurements

Run Measure.ps1 in a new output directory. Use a different output file for each scenario. The script reads the working set and process CPU deltas, normalized by logical processor count. Summed working sets can double-count shared memory.

~~~powershell
.\Measure.ps1 -Scenario Idle -Seconds 120 -Output Idle.csv
.\Measure.ps1 -Scenario Live1080 -Seconds 120 -Output Live1080.csv
~~~

Record the Windows build, GPU driver, monitor setup and video codec. Warm each scenario for 30 seconds. Measure UI visible and UI closed, engine idle, one static image with two widgets, 1080p H.264, 4K H.264, battery and gaming. Compare Task Manager and Windows Performance Recorder traces. Compare the game's own frame times to a baseline with Ouzen exited. Record GPU utilization, private working set, decode activity and any helper processes separately. Do not treat the target values as observed results.

## Artifact checks

After the cross-build, use python3 Ouzen.Desktop.Tests/verify_build.py from the project root with pefile, FFmpeg, ffprobe and ImageMagick installed. To check the installer file payload as well, extract it with 7-Zip into an empty directory and supply that directory as the script's argument. This checks the manifests, binary type, declared WinRT libraries, embedded XAML, uninstall allowlist, bundled video decoding and application icons. It does not run any Windows binaries.
