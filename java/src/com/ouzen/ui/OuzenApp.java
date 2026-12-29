package com.ouzen.ui;

import javax.swing.*;
import java.util.ArrayList;
import java.util.List;
import java.util.Map;
import java.util.concurrent.CountDownLatch;

/**
 * Embedded Java 21 UI entry point invoked via JNI from Rust (`com/ouzen/ui/OuzenApp.launch`).
 * Blocks on a CountDownLatch until the user exits (or hosted CI checks complete) so the
 * Rust host never tears down the JVM prematurely.
 */
public final class OuzenApp {
    private OuzenApp() {}

    public static void launch(String launchJson) {
        Map<String, Object> opts = MiniJson.parseObject(launchJson == null ? "{}" : launchJson);
        boolean checkUi = MiniJson.bool(opts, "checkUi", false);
        String checkLang = MiniJson.str(opts, "checkLang", "ar");
        boolean startMinimized = MiniJson.bool(opts, "startMinimized", false);
        String dataDir = MiniJson.str(opts, "dataDir", "");
        String updateApiUrl = MiniJson.str(opts, "updateApiUrl", "");

        Thread.setDefaultUncaughtExceptionHandler((t, ex) -> {
            logTrace(dataDir, "[java_uncaught] thread=" + t.getName() + "\n" + stackTrace(ex));
        });

        System.setProperty("awt.useSystemAAFontSettings", "on");
        System.setProperty("swing.aatext", "true");

        CountDownLatch exitLatch = new CountDownLatch(1);
        final MainFrame[] holder = new MainFrame[1];
        final java.util.concurrent.atomic.AtomicBoolean harnessFailed =
                new java.util.concurrent.atomic.AtomicBoolean(false);

        try {
            Theme.ensureAssetsLoaded();
            SwingUtilities.invokeAndWait(() -> {
                MainFrame frame = new MainFrame(updateApiUrl, exitLatch::countDown);
                holder[0] = frame;
                frame.initialHydrate(!checkUi);
                frame.setVisible(!startMinimized || checkUi);
                if (checkUi) {
                    frame.toFront();
                    frame.requestFocus();
                }
            });
            logTrace(dataDir, "[ui_ready] MainFrame visible=" + (holder[0] != null && holder[0].isVisible()));
        } catch (Throwable t) {
            String trace = "[java_startup_error] " + stackTrace(t);
            logTrace(dataDir, trace);
            throw new RuntimeException("UI startup failed: " + t, t);
        }

        if (checkUi && holder[0] != null) {
            Thread harness = new Thread(() -> runCheckHarness(holder[0], checkLang, updateApiUrl, harnessFailed), "ouzen-check-ui");
            harness.setDaemon(true);
            harness.start();
        }

        try {
            exitLatch.await();
        } catch (InterruptedException ignored) {
            Thread.currentThread().interrupt();
        }
        if (harnessFailed.get()) {
            throw new RuntimeException("OUZEN_CHECK_UI checks failed");
        }
    }

    private static String stackTrace(Throwable t) {
        java.io.StringWriter sw = new java.io.StringWriter();
        t.printStackTrace(new java.io.PrintWriter(sw));
        return sw.toString();
    }

    private static void logTrace(String dataDir, String text) {
        boolean loggedViaHost = false;
        try {
            Map<String, Object> r = NativeBridge.call(MiniJson.obj("type", "logJavaError", "text", text));
            loggedViaHost = MiniJson.bool(r, "ok", false);
        } catch (Throwable ignored) {}
        if (!loggedViaHost && dataDir != null && !dataDir.isBlank()) {
            try {
                java.nio.file.Path p = java.nio.file.Path.of(dataDir, "launcher.log");
                java.nio.file.Files.createDirectories(p.getParent());
                String line = "[" + (System.currentTimeMillis() / 1000L) + "] " + text + "\n";
                java.nio.file.Files.writeString(
                        p, line, java.nio.charset.StandardCharsets.UTF_8,
                        java.nio.file.StandardOpenOption.CREATE, java.nio.file.StandardOpenOption.APPEND);
            } catch (Throwable ignored) {}
        }
    }

    private static void runCheckHarness(
            MainFrame frame,
            String lang,
            String updateApiUrl,
            java.util.concurrent.atomic.AtomicBoolean harnessFailed) {
        boolean ar = !"en".equalsIgnoreCase(lang);
        String tag = ar ? "AR" : "EN";
        List<String> notes = new ArrayList<>();
        List<String> fails = new ArrayList<>();
        List<String> shots = new ArrayList<>();

        try {
            sleep(1600);

            // 1. Diagnostics & Rust Backups smoke check
            Map<String, Object> diag = NativeBridge.call("diagnostics");
            if (MiniJson.bool(diag, "ok", false)) {
                Map<String, Object> d = MiniJson.getObj(diag, "data");
                Map<String, Object> j = MiniJson.getObj(d, "java");
                notes.add("Rust diagnostics OK (javaBundled=" + MiniJson.bool(j, "bundled", false)
                        + ", jarPresent=" + MiniJson.bool(j, "jarPresent", false) + ")");
            } else {
                fails.add("diagnostics failed: " + MiniJson.str(diag, "error", "?"));
            }

            Map<String, Object> bk = NativeBridge.call("backupCreate");
            if (MiniJson.bool(bk, "ok", false)) {
                Map<String, Object> c = MiniJson.getObj(MiniJson.getObj(bk, "data"), "created");
                notes.add("Rust backupCreate OK (" + MiniJson.str(c, "name", "?") + ")");
            } else {
                fails.add("backupCreate failed: " + MiniJson.str(bk, "error", "?"));
            }

            Map<String, Object> bl = NativeBridge.call("backupList");
            List<Object> backups = MiniJson.getList(MiniJson.getObj(bl, "data"), "backups");
            int cnt = backups == null ? 0 : backups.size();
            notes.add("Rust backupList OK (count=" + cnt + ")");
            if (cnt == 0) fails.add("backupList returned 0");

            // 2. Capture Widgets Gallery (Dark)
            capture("Widgets-Dark-" + tag + ".png", shots, fails);

            // 3. Switch to Editor & capture
            edt(() -> {
                NativeBridge.call(MiniJson.obj("type", "addWidget", "kind", "weather"));
                Map<String, Object> h = NativeBridge.call("hydrate");
                if (MiniJson.bool(h, "ok", false)) frame.applyHydrate(MiniJson.getObj(h, "data"));
                frame.widgetsView().setSubview("editor");
            });
            sleep(900);
            capture("Editor-Dark-" + tag + ".png", shots, fails);

            // Undo & Redo sanity
            edt(() -> {
                NativeBridge.call("undo");
                NativeBridge.call("redo");
                frame.switchTab("smooth");
            });
            sleep(1100);

            // 4. Test Smooth native config save (verifies general.welcomed = true without launching external window)
            Map<String, Object> sSave = frame.smoothView().saveConfigBlockingForCheck();
            if (MiniJson.bool(sSave, "ok", false)) {
                Map<String, Object> gen = MiniJson.getObj(MiniJson.getObj(sSave, "data"), "general");
                boolean welcomed = MiniJson.bool(gen, "welcomed", false);
                notes.add("Smooth config save OK (welcomed=" + welcomed + ")");
                if (!welcomed) fails.add("Smooth general.welcomed was not forced true");
            } else {
                fails.add("Smooth config save failed: " + MiniJson.str(sSave, "error", "?"));
            }
            sleep(500);
            capture("Smooth-Dark-" + tag + ".png", shots, fails);

            // 5. Switch to PecoFence (inactive frosted gate)
            edt(() -> {
                frame.switchTab("pecofence");
                frame.clearToast();
            });
            sleep(1000);
            capture("PecoFence-Dark-" + tag + ".png", shots, fails);

            // 6. Live PecoFence activation & restyled inline settings capture (AR pass only)
            if (ar) {
                Map<String, Object> pRef = NativeBridge.call("pecoRefresh");
                Map<String, Object> ps = MiniJson.getObj(pRef, "data");
                if (!MiniJson.bool(ps, "available", false)) {
                    notes.add("PecoFence smoke skipped: engine missing");
                } else if (MiniJson.bool(ps, "conflict", false)) {
                    notes.add("PecoFence smoke skipped: mutex conflict");
                } else {
                    Map<String, Object> startRes = NativeBridge.call("pecoStart");
                    if (!MiniJson.bool(startRes, "ok", false)) {
                        fails.add("PecoFence start failed: " + MiniJson.str(startRes, "error", "?"));
                    } else {
                        long t0 = System.currentTimeMillis();
                        boolean ready = false;
                        Map<String, Object> readyStatus = null;
                        while (System.currentTimeMillis() - t0 < 25_000) {
                            Map<String, Object> cur = MiniJson.getObj(NativeBridge.call("pecoRefresh"), "data");
                            if (MiniJson.bool(cur, "ready", false)) {
                                ready = true;
                                readyStatus = cur;
                                notes.add("PecoFence READY pid=" + MiniJson.intVal(cur, "pid", 0)
                                        + " in " + (System.currentTimeMillis() - t0) + "ms");
                                break;
                            }
                            if (!MiniJson.bool(cur, "active", false)) break;
                            sleep(250);
                        }
                        if (ready) {
                            final Map<String, Object> readyRef = readyStatus;
                            edt(() -> {
                                frame.clearToast();
                                frame.pecoView().updateStatus(readyRef);
                                frame.pecoView().reportBounds();
                            });
                            long t1 = System.currentTimeMillis();
                            boolean attached = false;
                            while (System.currentTimeMillis() - t1 < 15_000) {
                                Map<String, Object> cur = MiniJson.getObj(NativeBridge.call("pecoRefresh"), "data");
                                if (MiniJson.bool(cur, "inlineAttached", false)) {
                                    attached = true;
                                    notes.add("PecoFence inlineAttached=true in " + (System.currentTimeMillis() - t1)
                                            + "ms actSuccess=" + MiniJson.bool(cur, "activationSuccess", false));
                                    break;
                                }
                                sleep(250);
                            }
                            if (attached) {
                                // Keep window on top and wait for WebView2 cold boot + restyled Brex HTML paint
                                edt(() -> {
                                    frame.clearToast();
                                    frame.setAlwaysOnTop(true);
                                    frame.toFront();
                                    frame.requestFocus();
                                });
                                long w0 = System.currentTimeMillis();
                                boolean sawSkin = false;
                                while (System.currentTimeMillis() - w0 < 22_000) {
                                    sleep(500);
                                    Map<String, Object> t = NativeBridge.call("pecoLogTail");
                                    String ts = MiniJson.str(MiniJson.getObj(t, "data"), "tail", "");
                                    if (ts.contains("Ouzen organizer browser skin drawn")) {
                                        sawSkin = true;
                                        notes.add("PecoFence browser skin drawn in " + (System.currentTimeMillis() - w0) + "ms");
                                        sleep(2000);
                                        break;
                                    }
                                }
                                if (!sawSkin) {
                                    notes.add("PecoFence browser skin line not seen within 22s; capturing anyway");
                                    sleep(2500);
                                }
                                edt(frame::clearToast);
                                capture("PecoFence-Active-AR.png", shots, fails, true);
                                edt(() -> frame.setAlwaysOnTop(false));
                            } else {
                                notes.add("PecoFence inline attachment timed out");
                            }
                        } else {
                            notes.add("PecoFence did not reach READY within 25s");
                        }
                        Map<String, Object> tail = NativeBridge.call("pecoLogTail");
                        String tailStr = MiniJson.str(MiniJson.getObj(tail, "data"), "tail", "");
                        if (!tailStr.isBlank()) {
                            notes.add("pecofence.log tail:\n" + tailStr);
                        }
                        NativeBridge.call("pecoStop");
                        sleep(1500);
                    }
                }
            }

            // 7. Settings + GitHub Auto-Update check (mock v4.2.0 when OUZEN_UPDATE_API_URL is set)
            edt(() -> {
                frame.switchTab("settings");
                frame.clearToast();
                frame.settingsView().triggerUpdateCheckAsync(false);
            });
            sleep(3000);
            UpdateService.CheckResult upd = frame.latestUpdate();
            if (upd != null) {
                notes.add("UpdateCheck: ok=" + upd.ok() + " available=" + upd.updateAvailable()
                        + " latest=" + upd.latestVersion() + " err=" + upd.error());
                if (updateApiUrl != null && !updateApiUrl.isBlank()
                        && (!upd.ok() || !upd.updateAvailable() || !"4.2.0".equals(upd.latestVersion()))) {
                    fails.add("Expected mock update v4.2.0 to be detected, got ok=" + upd.ok()
                            + " avail=" + upd.updateAvailable() + " latest=" + upd.latestVersion() + " err=" + upd.error());
                }
            } else {
                notes.add("UpdateCheck: still pending or null");
                if (updateApiUrl != null && !updateApiUrl.isBlank()) {
                    fails.add("UpdateCheck returned null while mock OUZEN_UPDATE_API_URL was set");
                }
            }
            edt(() -> {
                frame.clearToast();
                frame.settingsView().scrollToTop();
            });
            sleep(450);
            capture("Settings-Dark-" + tag + ".png", shots, fails, false);
            edt(() -> {
                frame.clearToast();
                frame.settingsView().scrollToUpdatesCard();
            });
            sleep(450);
            capture("Settings-Updates-Dark-" + tag + ".png", shots, fails, false);

            // 7b. Capture proactive UpdatePromptDialog modal
            if (upd != null && upd.ok() && upd.updateAvailable()) {
                final UpdateService.CheckResult updRef = upd;
                edt(() -> {
                    frame.clearToast();
                    frame.setAlwaysOnTop(true);
                    frame.toFront();
                    frame.requestFocus();
                    frame.showUpdatePromptForCheck(updRef);
                });
                sleep(750);
                capture("Update-Prompt-Dark-" + tag + ".png", shots, fails, true);
                edt(() -> {
                    frame.closeUpdatePrompt();
                    frame.setAlwaysOnTop(false);
                });
                sleep(250);
            }

            // 8. Light theme Widgets Gallery (clean without update banner)
            edt(() -> {
                frame.dismissUpdateBanner();
                frame.clearToast();
                NativeBridge.call(MiniJson.obj("type", "setAppearance", "theme", "light"));
                frame.switchTab("widgets");
                frame.widgetsView().setSubview("gallery");
                Map<String, Object> h = NativeBridge.call("hydrate");
                if (MiniJson.bool(h, "ok", false)) frame.applyHydrate(MiniJson.getObj(h, "data"));
                frame.clearToast();
            });
            sleep(1000);
            capture("Widgets-Light-" + tag + ".png", shots, fails, false);
        } catch (Exception e) {
            fails.add("Harness exception: " + e);
        } finally {
            StringBuilder sb = new StringBuilder();
            sb.append("Interaction checks ").append(fails.isEmpty() ? "passed" : "FAILED").append(" (").append(lang).append(")\n");
            for (String n : notes) sb.append("  [INFO] ").append(n).append("\n");
            for (String f : fails) sb.append("  [FAIL] ").append(f).append("\n");
            for (String s : shots) sb.append("  ").append(s).append("\n");
            NativeBridge.call(MiniJson.obj("type", "writeUiLog", "text", sb.toString()));
            harnessFailed.set(!fails.isEmpty());
            edt(frame::exitNow);
        }
    }

    private static void capture(String name, List<String> shots, List<String> fails) {
        capture(name, shots, fails, false);
    }

    private static void capture(String name, List<String> shots, List<String> fails, boolean screenBitBlt) {
        Map<String, Object> r = NativeBridge.call(MiniJson.obj(
                "type", "captureWindow", "name", name, "screenBitBlt", screenBitBlt));
        if (MiniJson.bool(r, "ok", false)) {
            Map<String, Object> d = MiniJson.getObj(r, "data");
            shots.add(String.format("%s: %dx%d stddev=%.2f",
                    name, MiniJson.intVal(d, "width", 0), MiniJson.intVal(d, "height", 0), MiniJson.dbl(d, "stddev", 0)));
        } else {
            fails.add("captureWindow failed (" + name + "): " + MiniJson.str(r, "error", "?"));
        }
    }

    private static void edt(Runnable r) {
        try { SwingUtilities.invokeAndWait(r); } catch (Exception ignored) {}
    }

    private static void sleep(long ms) {
        try { Thread.sleep(ms); } catch (InterruptedException ignored) {}
    }
}
