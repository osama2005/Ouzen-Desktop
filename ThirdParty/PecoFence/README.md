# Ouzen organizer engine

The PecoFence section (desktop organization) embeds the actual PecoFence engine from
https://github.com/osama2005/PecoFence, pinned to source commit
`293686b71287668875d2af5270d228d862067ecf` (Arabic stable 0.5.7), itself based
on https://github.com/DayuanJiang/PecoFence. The original project is Apache-2.0.
The adjacent embedded.patch records the Ouzen modifications to that exact source.
The complete source can be reconstructed by running `git apply --unidiff-zero embedded.patch` on that exact commit.
The upstream LICENSE, NOTICE, and third-party notices accompany each engine binary.

Enable PecoFence to show the complete original settings in the main Ouzen
content area, not a boxed outer scroll region, standalone application or tray
icon. The native settings own their scrolling; Ouzen retains a small lifecycle
strip and access to its independent Layout Studio.
The original native WebView2 settings and smart-fence editor are direct child
windows of the verified Ouzen main window; original settings pages, search,
fence controls, rules, snapshots and desktop right-click menus are retained.
The monitor map is a separate Ouzen tool. The original engine’s visible settings, smart editor, native captions and user-facing labels are branded Ouzen Desktop; its original PecoFence attribution, Apache-2.0 license and internal component identities remain intact. The embedded settings' interface
colors, light/dark mode, current readable/heading font, scale, optional static accent glow and motion follow
Ouzen's active interface appearance without writing those presentation values
into the native organizer profile. Native fence appearance and desktop
organization options remain independently configurable, as before. Arabic
and English labels retain their native direction, and the original language
choice remains available. Lifecycle and updates belong to Ouzen.

Explicit Enable also performs one conservative virtual organization pass using
the original rules. The fresh native defaults categorize programs/shortcuts,
folders, and files/documents/media/archives. Existing groups and manually
placed icons are not refiled by this activation operation; locked fences are
excluded at both ends. Only eligible non-manual inbox memberships can change,
and a native layout snapshot must be retained first. The actual result and
optional restore of that saved layout are shown in Ouzen. The operation does
not move, copy, launch or delete physical files. The ordinary native rules,
original settings and optional ongoing rule behavior remain separately under
the user's control; launch-at-startup, redraw and refresh do not invoke this
one-time arrangement again. A profile with no matching available routes
reports no eligible icons rather than generating replacement groups.

The changes isolate settings and logs, use an Ouzen-only IPC pipe, retain the
original mutual exclusion with standalone PecoFence, require the owning
`OuzenDesktop.exe` process, discover the visible inline host child through
`top_level_windows()`, and stop gracefully when Ouzen stops. PecoFence's independent
startup, usage statistics, updater, and automatic plugin checks are disabled.
Plugin browsing/install remains an explicit user action. File operations
initiated by the user in a native fence retain the original PecoFence semantics.

Desktop icon restoration uses an exclusive crash-recovery marker in
`%LOCALAPPDATA%/OuzenDesktop/OrganizerEngine/icons-hidden.marker` (or the same
branded path under the temporary directory only if Windows cannot resolve local
application data). A verified marker write must succeed before our hide is sent.
An in-flight current marked hide is reconciled before cancelling retries so a
rapid Show Windows desktop request restores only icons the embedded engine owns.
If Explorer cannot confirm restoration after a bounded retry, fences stay visible
and the temporary Windows-desktop transition rolls back; a notification explains
the failed change. Initially user-hidden icons are left alone. The watchdog
receives only this exact private marker path and validates the recognized marker
contents and exact bundled executable on its retained process handle. A watchdog
that starts too late to verify the engine fails closed; the next embedded start
can recover only a recognized marker in its own private directory. PecoFence/OpenFence standalone
markers are neither consulted, migrated nor removed.

Close Ouzen normally before upgrading from 1.6.0. A crashed earlier embedded build
may have left a legacy shared marker or hidden icons. This version cannot safely
infer who owns that old marker; if necessary restore the desired desktop icon
visibility using Windows' own desktop View menu after closing the old engine.
The new version does not modify legacy markers of uncertain ownership.
