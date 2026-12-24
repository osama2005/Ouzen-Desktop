# Ouzen Desktop — English guide

**Version 1.12.0 · Windows 10 22H2 / 11 (x64)**

[Main README](README.md) · [العربية](README.ar.md) · [Screenshots](docs/screens/v1.12.0/README.md)

Install the EXE or extract the portable ZIP fully. Back up preferences before upgrading. Installed and portable editions share user settings and should not run together. Portable updates are manual.

## Appearance and wallpapers

Lime dark is the existing fresh-install default; explicit upgrade choices and independent widget customization remain. Preview appearance changes before applying. Reduced-motion preferences are respected. Wallpaper import is library-only until you Apply. Still wallpapers remain after full exit; live wallpapers require the running engine. Explicit restore returns Windows settings. Optional Windows accent matching is user-controlled through Windows Colors after native confirmation.

- **Fade + slide**: Page transitions combine short fade and slide, mirror direction in Arabic and English, and respect reduced motion. Transition logic and actual navigation passed. — Direction and durations passed deterministic checks; Windows animations were disabled on the hosted runner, so intermediate frames and actual frame rate were not measured.
- **Elastic menu wave**: The actual selected navigation wave changed between endpoints in both languages; bounded forward and reverse settling logic was tested. — No intermediate samples were recorded with Windows animations disabled; visual elastic motion and physical-device frame rate are not established.
- **Card hover lift**: Cards include a subtle mouse hover lift that is disabled by reduced-motion policy; the application built and the relevant routes ran successfully. — The implementation was reviewed, but hosted tests did not isolate physical mouse hover or directly measure lift distance and timing.
- **Mini workspace preview**: The miniature workspace preview reflects appearance, corners and spacing. The live UI reported the actual 24 and 20 DIP specimen values and restored them after save and restart. — The specimen illustrates appearance; it is not a live feed or photograph of the user's desktop.
- **Adaptive glass**: Adaptive glass is independent and off by default. Two actual local still wallpapers produced distinct contrast-checked tints; preview, cancel, persistence and unchanged Windows appearance were verified. — Sampling is limited to eligible local still wallpapers; video, remote wallpaper and all physical display/hardware combinations were not tested.
- **Corner and spacing options**: Independent card corner and spacing options were actually previewed, cancelled, saved and restored after restart without altering unrelated widget or theme settings.
- **Loading indicator**: An operation indicator is tied to actual busy state, presents Working text without invented percentages, and respects reduced motion. Commands and dialogs succeeded in the built application. — Source review and successful commands do not prove the indicator's visible onset during a particular long operation; this timing was not directly observed in hosted QA.
- **Light/dark transition**: Actual light-mode preview, cancellation and return to saved appearance were verified, along with navigation after enabling reduced motion. — Appearance switching and saved options were verified, not intermediate transition smoothness or end-user frame rate.

- **Timed wallpaper**: Day/night wallpaper schedule follows local time, respects matching custom profiles and the automatic master/safe-mode controls. Actual native Windows readback confirmed a minute-boundary transition and restoration of the manual wallpaper on disabling the schedule.
- **Named wallpaper favorites**: Named local favorite-wallpaper collections: up to 32 collections with 256 references each. Restore merges matching references without removing other favorites, copying media, or changing wallpaper. — The 10 collection/cache tests cover data validation, deduplication, matching and limits; real wallpaper import/apply/restore passed, but an actual named-collection create/restore UI round-trip was not exercised.

## Widgets and organization

Edit the actual existing widget from My widgets. System values reflect available readings; weather needs explicit fetch consent.

- **Weekly weather**: Seven-day Open-Meteo forecast on explicit request, with last reading and update time cached; cancel and unavailable values do not fabricate data. — Offline and cancel verified in Windows; live weather-service access was not tested.
- **Local calendar**: Local calendar and appointments, with saved edits to the same widget and today/upcoming display; no account or external synchronization.
- **Multi-city clock**: Multi-city clock using up to six installed Windows time zones and native daylight-saving rules. Zone selection and input validation were tested.
- **Battery widget**: Battery and power widget showing OS-reported telemetry, OS-provided remaining-time estimates when available, and unavailable states for missing values. — Windows widget placement and data validation were tested; physical battery telemetry was not tested.
- **Grouped launcher**: Grouped launcher for up to eight user-selected local shortcuts; entry controls and hit mapping verified. — Actual shortcut file picking and opening were not exercised in hosted verification.
- **Visual drag/drop editor**: Visual composition studio with physical drag/drop and keyboard-accessible arrow controls; real drag, visible draft order before saving, and persisted order verified.
- **Widget packs**: Local appearance-pack import/export, bounded to 32 widgets and 256 KiB, excluding files, apps, private notes and shortcut targets; imports add new instances without replacing existing ones. — Entry controls and schema validation were tested; actual file-picker execution was not exercised.
- **Adaptive widget designs**: Independent opt-in widget appearance switching by time or AC/battery state while preserving base customization. — Opt-in in Windows and deterministic switching logic verified; physical AC/battery transitions were not tested.

Desktop Organization embeds the original PecoFence settings pages inside the Ouzen main window: General, Peek/Search, Fences, Appearance, Sorting rules, Tools, Layout/Backup and About. The bundled engine runs as an internal component rather than launching a standalone PecoFence interface or a separate tray icon. The Fences page can start a regular fence, a smart fence or a folder portal. Ouzen owns lifecycle and updates; the organizer uses an isolated local profile and leaves the earlier standalone profile untouched. Original license and attribution are retained. Sorting rules provide a review-first option; manual file operations affect real files as in Explorer. Native neighbor pushing preserves a fence’s saved resting position while temporarily displacing its visible window; Ouzen’s map excludes displaced fences from editing and permits guarded movement and undo for stable unobstructed fences.

- **Collapsible fences**: Collapse and expand the original organizer fences; the real fixture window's height changed and was restored. — Windows client-area animations were disabled on the hosted runner, so this does not establish perceived smoothness on your hardware.
- **Fence tabs**: Retains the original fence tab grouping, with engine tests covering tab ordering, detachment and restoration. — Model and rendering tests passed and original per-fence options opened; every physical tab drag gesture was not exercised in this run.
- **Today's downloads**: An optional smart-fence template displays files in the Downloads folder from the rolling last 24 hours through the original search, without automatically moving or deleting files. — The engine's search-condition and Downloads-folder test passed. This is a rolling 24-hour period, not a midnight-to-midnight calendar day; no personal Downloads folder was used.
- **Organization suggestions preview**: Original sorting-rule proposals can be reviewed before applying; guarded changes and undo account for selections and changes in state. — Engine tests passed for non-mutating preview and stale-selection rejection; no real user files were organized.
- **Protect fences**: Fence and tab-host locking protects placement; the new source also rejects deletion of a locked fence until unlocked. — The desktop-map fixture checks retained locked placement; deletion refusal is present in the original deletion paths but was not separately exercised as an actual deletion attempt in this run. This is not encryption or Windows file-deletion protection.
- **Scheduled organization**: Optional scheduled organization previews at 15, 30, 60 or 120 minutes, off by default. They report the suggestion count and do not apply changes automatically. — The default-off and non-mutating preview tests passed, and the actual embedded option was reached. The hosted run did not wait through every timer interval. Prior explicitly saved automatic routing settings remain separate.
- **Per-screen/workspace layouts**: Retains monitor/workspace fence layouts; Ouzen’s map excludes temporarily pushed fences from editing to avoid moving unstable geometry. — The real desktop-map fixture exercises hosted-screen placement; engine tests cover monitor changes and scaling. A physical multi-monitor rig and all Windows versions were not tested.
- **Layout restore**: Retains original fence snapshots and guarded desktop-map undo; both actual locale fixtures moved an unobstructed fence 24 DIPs and restored its full rectangle on the same native window. — Snapshot persistence passed, and preview/restore is covered by engine tests. Placement restoration is not a backup of file contents or recovery of deleted files.

## Dock

Desktop-only is the default and retains the Windows taskbar. Optional replacement is limited to supported primary taskbar surfaces; restoration remains available. Removing dock shortcuts does not uninstall programs or delete originals.

- **Dock folders**: Virtual dock folders group Ouzen favorites; native folder menu exposes saved members and activates an actual running member.
- **Window previews**: Native hover preview of observed open windows was displayed, with identity and eligibility checks. — Metadata preview was verified; optional live DWM thumbnails and every protected/elevated case were not exercised.
- **Pubished download progress**: Actual dock rendered 37% from a compatible synthetic provider with exact native PID/creation FILETIME and freshness checks. — No generic browser/app download scraping; the verified publisher was synthetic, not a real third-party download.
- **Drag reorder**: Physical native drag reordered the folder block while retaining favorites, membership and original application files.
- **Pinned/running separation**: Pinned and transient slots remain distinct in the model with a visual separator option; favorites ordering and actual running-window activation passed. — The new capture did not include an unpinned running slot to independently verify separator pixels.
- **Per-display dock styles**: Independent dock/display styling and per-display copy option; native appearance persistence succeeded on the hosted display. — No physical second monitor was available; cross-display placement and visual behavior remain unverified.
- **Dock search**: Native dock search accepted physical typing, filtered to the exact app, and activated its real running window.
- **Three label modes**: Always, hover-only and hidden label modes; deterministic mode checks and actual hover-only rendering passed. — All modes passed deterministic model checks, but the physical pixel proof specifically covers hover-only labels.

## Files

Local browsing, previews and reviewed explicit file operations. Keep backups; actual moves and deletions affect selected files.

- **Inline file preview**: Read-only text, local image, cached reopen and native silent video verified. — Codecs depend on Windows; not every format or PDF page was exercised.
- **Duplicate review**: Content-matched duplicates reviewed and explicitly recycled; matching keeper retained. — Bounded current-folder scan; excludes links and unsupported streams.
- **Batch rename preview**: Batch selection, preview, collision refusal, cancel, explicit apply, guarded undo and preserved contents.
- **Local color tags**: Local color label persists after restart without modifying file. — Ouzen-local metadata, not Explorer tags.
- **Transfer progress/cancel**: Actual byte-progress cancellation before commit; copy, move and guarded undo verified. — Active cancellation verified in actual service fixture; large-transfer Cancel click not exercised via UI.
- **Restore tabs**: Restores dual panes, active/other tab and local label after normal full exit. — Paths revalidated locally; preview contents aren’t restored.

## Performance and settings

- **On-demand page resources**: On-demand page drawing and bounded recent-wallpaper lookup. Actual Dashboard navigation into the supported sections passed. — No before/after loading-time benchmark on a physical computer.
- **Adaptive motion**: Optional sustained CPU-pressure reduction: three readings at 85% or above enter reduced motion, three readings at 65% or below recover without overwriting preferences. The 19 policy checks passed. — Runtime confirmed real readings and the opted-out state, not a sustained hardware-load motion transition.
- **Hidden widget refresh**: Opt-in smart performance skips periodic work for positively hidden/off-screen widgets and resumes visible widget updates. The actual runtime skip counter rose from 0 to 8; ordinary app overlap is not treated as hiding.
- **Per-widget refresh**: Per-widget refresh-in-seconds is exposed by the editor and saved on that widget; existing longer periods are retained. — Real widget placement/editing and smart-performance checks passed; timing for each interval was not independently measured.
- **Bounded thumbnails**: Generated wallpaper-thumbnail cache limits: 64 MiB, 256 files, 2 MiB per item and 24 decoded UI references. File Manager uses a separate bounded local preview cache; original files are not deleted. — Pure tests used actual synthetic files for eviction/limits; runtime proved wallpaper import and cached file preview, not filling the entire wallpaper cache via UI.
- **Automatic battery saver**: Opt-in battery saver uses confirmed Windows battery/source status, reduces motion and frame budget, pauses live wallpaper and restores the selected mode on AC without replacing the profile. — Confirmed/unknown-source policy and recovery passed deterministic tests; no physical unplug/replug was available.
- **Actual Ouzen resources**: Monitor displays actual core and interface process CPU normalized to logical processors and working-set RAM. Actual bilingual readings passed; not per-widget CPU/RAM or an estimated savings.
- **Lighter startup**: Startup catalog work is reduced with bounded queries; native panel construction remains atomic to protect layout/taskbar safety. Startup, reopen and upgrade paths passed. — Incremental native-window creation was deliberately not introduced to preserve arrangement/guard integrity; no startup-time benchmark.

- **Settings search**: Settings search located the correct contrast/accessibility result in Arabic and English, and opened the actual settings destination. — Search covers supported indexed Ouzen settings, not every Windows or external-app preference.
- **First-run setup**: The first-run setup wizard opened in Arabic and English; completion persisted and the first-run card disappeared. — Completion was exercised with the displayed options; every combination of language, theme and initial page was not exercised.
- **Separate motion and sounds**: Motion and interface-sound preferences persisted independently, with reduced motion enabled and sound muted in the actual UI test. — Hosted QA did not listen to audio output or exercise all playback/mute/motion combinations.
- **Accessibility scale and contrast**: Accessibility includes text scaling, app contrast and reduced motion. The real UI test verified independent persistence of high contrast and reduced motion. — The text scale control was present in the interface; hosted QA did not change the slider or measure every actual scale level.
- **Shortcut customization**: Supported Ouzen key assignments were edited; duplicates were rejected without saving, the saved chord appeared in the toolbar, the actual search destination opened, and defaults were restored. — Physical configured keystrokes and global system shortcuts were not injected; proof covers Ouzen's local assignments and actual UI route.
- **Internal notifications**: The local notification center displayed the accessibility-save event; marking it read reduced the unread count to zero.
- **Safe startup**: Explicit safe startup entered the actual safe-mode interface while preserving contrast, motion and completed onboarding preferences.
- **In-app changelog**: Bundled in-app release notes rendered in both languages, including the settings/usability section; viewing them does not require an online fetch.

The updater checks stable releases; it does not install without approval. Portable updates are manual.

The build passed on hosted Windows Server 2025, and all 61 same-package runtime lanes passed, including clean installation and upgrade from 1.11.0 with settings retained, native organizer controls matching Ouzen colors and typography, changing glow color/intensity, disabling glow, and preference restoration. Actual rendered intermediate tail positions and localized glow were observed in all 16 transitions across Arabic and English, at normal and narrow window widths, including reverse and rapid clicks. The original Windows animation setting was restored. The glow test measured 280 outside-capsule blue-enriched pixels per locale; no FPS measurement is claimed. Desktop, widgets, fixed wallpaper, files and dock were tested within hosted scope. Ordinary-account positive native window placement was unavailable; elevated-window exclusion and refusal were verified. No tests on the user’s HP, all Windows 10/11 devices or multiple physical displays; no FPS, startup-time or hardware performance benchmark.

Hosted Windows verification does not establish performance or compatibility on every physical Windows 10/11 PC.
