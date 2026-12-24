# Taskbar replacement acceptance check

Use an interactive throwaway Windows user profile, not the user's live profile. Settings → Dock → Replace the main Windows taskbar (optional) → Apply.

1. Verify the default off state, first paint before hide, correct work-area and secondary bars. Ouzen Start should search/launch installed apps while the Windows key keeps native Start. Exercise Arabic/English, keyboard Tab/Down/Enter/Escape, DPI, narrow monitors, and high contrast.
2. Pin a traditional app through Explorer and leave two regular apps running. Verify compatible pin import, separate running-app switch entries, preserved shortcut arguments, and both options off independently. Compare Explorer pin membership/order before and after. Check behavior with missing (unexposed package/policy) pins is described transparently.
3. Locate/launch a desktop app and packaged app by name, search no results, reopen after installing an app, and test a stale launch result. Restore from Ouzen Start and the replacement bar and verify the native primary taskbar returns.
4. Hover consecutive icons and verify the selected icon grows, then returns to size without changing hit slots. Confirm running-app selection changes with foreground switch and no constant frame activity after motion settles. Disable magnification and reduced motion independently; the reduced-motion setting should remove interpolation. Change dock settings while replacement is active and confirm only the new guarded bar remains.
5. Verify refusal when original is unavailable, set to autohide, non-bottom (where Windows permits), too narrow, or first render fails. On the disposable machine only, terminate and separately suspend/resume the Ouzen engine. Verify independent restoration while Ouzen is unresponsive, and no automatic rehide after resumption. Test clean exit and Explorer restart; no persistent shell settings should change.

Offline policy test: g++ -std=c++20 Ouzen.Desktop.Tests/TaskbarReplacementSafetyTests.cpp -o taskbar-check && ./taskbar-check

Additional offline motion check: g++ -std=c++20 Ouzen.Desktop.Tests/DockMotionTests.cpp -o dock-motion-check && ./dock-motion-check
