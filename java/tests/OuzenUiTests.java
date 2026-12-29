import com.ouzen.ui.*;
import com.sun.net.httpserver.HttpServer;

import javax.swing.*;
import java.awt.*;
import java.awt.image.BufferedImage;
import java.io.OutputStream;
import java.net.InetSocketAddress;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.security.MessageDigest;
import java.util.HexFormat;
import java.util.Map;

/**
 * Pure Java 21 test suite covering:
 *  - MiniJson RFC 8259 round-trips with Arabic & unicode escapes
 *  - UpdateService against a real local HttpServer (new version, up-to-date, valid SHA-256, tampered SHA-256 rejection)
 *  - Headless Java2D rendering of all 4 Ouzen views in AR & EN with non-blank luma stddev assertions
 */
public final class OuzenUiTests {
    private static int passed = 0;

    public static void main(String[] args) throws Exception {
        System.setProperty("java.awt.headless", "true");
        testMiniJson();
        testUpdateServiceHttp();
        testHeadlessRendering();
        System.out.println("ALL JAVA UI TESTS PASSED (" + passed + " groups)");
    }

    private static void assertTrue(boolean cond, String msg) {
        if (!cond) throw new AssertionError("Assertion failed: " + msg);
    }

    private static void testMiniJson() {
        Map<String, Object> src = MiniJson.obj(
                "version", 4,
                "title", "أوزن ديسكتوب — Rust + Java 21",
                "accent", "#FF5900",
                "enabled", true,
                "items", MiniJson.arr(1, 2.5, "C:\\Users\\Test", null)
        );
        String encoded = MiniJson.stringify(src);
        Map<String, Object> decoded = MiniJson.parseObject(encoded);
        assertTrue(MiniJson.intVal(decoded, "version", 0) == 4, "version int");
        assertTrue("أوزن ديسكتوب — Rust + Java 21".equals(MiniJson.str(decoded, "title", "")), "Arabic roundtrip");
        assertTrue(MiniJson.bool(decoded, "enabled", false), "bool roundtrip");
        assertTrue(MiniJson.getList(decoded, "items").size() == 4, "array length");
        passed++;
        System.out.println("  [PASS] MiniJson Arabic & nested roundtrip");
    }

    private static void testUpdateServiceHttp() throws Exception {
        byte[] goodPayload = "OUZEN-FAKE-INSTALLER-PAYLOAD-V410".getBytes(StandardCharsets.UTF_8);
        byte[] badPayload = "TAMPERED-INSTALLER-BYTES".getBytes(StandardCharsets.UTF_8);
        String goodHash = HexFormat.of().withUpperCase().formatHex(
                MessageDigest.getInstance("SHA-256").digest(goodPayload));

        HttpServer server = HttpServer.create(new InetSocketAddress("127.0.0.1", 0), 0);
        int port = server.getAddress().getPort();
        String base = "http://127.0.0.1:" + port;

        server.createContext("/latest", ex -> {
            String body = MiniJson.stringify(MiniJson.obj(
                    "tag_name", "v4.2.0",
                    "name", "Ouzen Desktop v4.2.0",
                    "body", "Test release notes",
                    "html_url", base + "/release",
                    "published_at", "2027-01-01T00:00:00Z",
                    "draft", false,
                    "prerelease", false,
                    "assets", MiniJson.arr(
                            MiniJson.obj("name", "OuzenDesktop-4.2.0-x64-Setup.exe", "size", goodPayload.length, "browser_download_url", base + "/good.exe"),
                            MiniJson.obj("name", "SHA256SUMS.txt", "size", 100, "browser_download_url", base + "/sums.txt")
                    )
            ));
            byte[] bytes = body.getBytes(StandardCharsets.UTF_8);
            ex.sendResponseHeaders(200, bytes.length);
            try (OutputStream os = ex.getResponseBody()) { os.write(bytes); }
        });
        server.createContext("/rate-limited", ex -> {
            byte[] bytes = "{\"message\":\"rate limit exceeded\"}".getBytes(StandardCharsets.UTF_8);
            ex.sendResponseHeaders(403, bytes.length);
            try (OutputStream os = ex.getResponseBody()) { os.write(bytes); }
        });
        server.createContext("/redirect-latest", ex -> {
            ex.getResponseHeaders().add("Location", "https://github.com/osama2005/Ouzen-Desktop/releases/tag/v4.2.0");
            ex.sendResponseHeaders(302, -1);
            ex.close();
        });
        server.createContext("/sums.txt", ex -> {
            byte[] bytes = (goodHash + "  OuzenDesktop-4.2.0-x64-Setup.exe\n").getBytes(StandardCharsets.UTF_8);
            ex.sendResponseHeaders(200, bytes.length);
            try (OutputStream os = ex.getResponseBody()) { os.write(bytes); }
        });
        server.createContext("/good.exe", ex -> {
            ex.sendResponseHeaders(200, goodPayload.length);
            try (OutputStream os = ex.getResponseBody()) { os.write(goodPayload); }
        });
        server.createContext("/bad.exe", ex -> {
            ex.sendResponseHeaders(200, badPayload.length);
            try (OutputStream os = ex.getResponseBody()) { os.write(badPayload); }
        });
        server.start();

        try {
            // Mock the Rust parseUpdateRelease and parseSha256Sums JNI calls
            NativeBridge.setTestHandlers(reqJson -> {
                Map<String, Object> req = MiniJson.parseObject(reqJson);
                String t = MiniJson.str(req, "type", "");
                if ("parseUpdateRelease".equals(t)) {
                    Map<String, Object> rel = MiniJson.parseObject(MiniJson.str(req, "body", "{}"));
                    String cur = MiniJson.str(req, "currentVersion", "4.1.0");
                    String tag = MiniJson.str(rel, "tag_name", "v4.1.0").replaceFirst("^[vV]", "");
                    boolean newer = tag.compareTo(cur) > 0;
                    String setupName = "";
                    String setupUrl = "";
                    long sz = 0;
                    String sumsUrl = "";
                    for (Object o : MiniJson.getList(rel, "assets")) {
                        Map<String, Object> a = MiniJson.asObj(o);
                        String nm = MiniJson.str(a, "name", "");
                        if (nm.equalsIgnoreCase("SHA256SUMS.txt")) sumsUrl = MiniJson.str(a, "browser_download_url", "");
                        else if (nm.endsWith("Setup.exe")) {
                            setupName = nm;
                            setupUrl = MiniJson.str(a, "browser_download_url", "");
                            sz = MiniJson.longVal(a, "size", 0);
                        }
                    }
                    return MiniJson.stringify(MiniJson.obj("ok", true, "data", MiniJson.obj(
                            "currentVersion", cur, "latestVersion", tag, "updateAvailable", newer,
                            "releaseName", MiniJson.str(rel, "name", ""), "releaseNotes", MiniJson.str(rel, "body", ""),
                            "htmlUrl", MiniJson.str(rel, "html_url", ""), "publishedAt", MiniJson.str(rel, "published_at", ""),
                            "setupFilename", setupName, "setupDownloadUrl", setupUrl, "setupSize", sz, "checksumsUrl", sumsUrl
                    )));
                }
                if ("parseSha256Sums".equals(t)) {
                    String txt = MiniJson.str(req, "text", "");
                    String fn = MiniJson.str(req, "filename", "");
                    for (String line : txt.split("\n")) {
                        String[] parts = line.trim().split("\\s+");
                        if (parts.length >= 2 && parts[1].equalsIgnoreCase(fn)) {
                            return MiniJson.stringify(MiniJson.obj("ok", true, "data", MiniJson.obj("sha256", parts[0].toUpperCase())));
                        }
                    }
                    return MiniJson.stringify(MiniJson.obj("ok", false, "error", "not found"));
                }
                return MiniJson.stringify(MiniJson.obj("ok", true, "data", MiniJson.obj()));
            }, () -> "[]");

            UpdateService svc = new UpdateService();
            UpdateService.CheckResult newer = svc.checkLatest("4.1.0", base + "/latest");
            assertTrue(newer.ok() && newer.updateAvailable(), "should detect v4.2.0");
            assertTrue("4.2.0".equals(newer.latestVersion()), "latest version string");

            UpdateService.CheckResult same = svc.checkLatest("4.2.0", base + "/latest");
            assertTrue(same.ok() && !same.updateAvailable(), "should not report update when equal");

            UpdateService.CheckResult redir = svc.checkLatest("4.1.0", base + "/rate-limited", base + "/redirect-latest");
            assertTrue(redir.ok() && redir.updateAvailable() && "4.2.0".equals(redir.latestVersion()),
                    "HTTP 403 must fall back to 302 redirect latest check");

            Path tmpDir = Files.createTempDirectory("ouzen-upd-test");
            UpdateService.DownloadResult okDl = svc.downloadAndVerify(newer, tmpDir, null);
            assertTrue(okDl.ok() && okDl.checksumVerified(), "valid SHA-256 download must succeed");

            UpdateService.CheckResult tampered = new UpdateService.CheckResult(
                    true, "", "4.1.0", "4.2.0", true, "t", "t", base, "",
                    "OuzenDesktop-4.2.0-x64-Setup.exe", base + "/bad.exe", badPayload.length, base + "/sums.txt");
            UpdateService.DownloadResult badDl = svc.downloadAndVerify(tampered, tmpDir, null);
            assertTrue(!badDl.ok() && badDl.error().contains("SHA-256"), "tampered SHA-256 must be rejected");
            Files.deleteIfExists(tmpDir.resolve("OuzenDesktop-4.2.0-x64-Setup.exe"));
            Files.deleteIfExists(tmpDir);
        } finally {
            server.stop(0);
        }
        passed++;
        System.out.println("  [PASS] UpdateService HTTP detection, 403->302 fallback, valid SHA-256, and tamper rejection");
    }

    private static void testHeadlessRendering() {
        UpdateService.CheckResult sampleRel = new UpdateService.CheckResult(
                true, "", "4.1.0", "4.2.0", true, "Ouzen Desktop v4.2.0",
                "Crash fixes and proactive update prompt.", "https://github.com/osama2005/Ouzen-Desktop/releases/tag/v4.2.0",
                "", "OuzenDesktop-4.2.0-x64-Setup.exe", "https://example.com/setup.exe", 46_000_000L, "");
        for (boolean ar : new boolean[]{true, false}) {
            Theme th = new Theme();
            th.dark = true;
            th.arabic = ar;
            TubelightNavbar nav = new TubelightNavbar(th, null);
            assertNonBlank(nav, 480, 46, "TubelightNavbar-" + (ar ? "AR" : "EN"));

            WidgetsView wv = new WidgetsView(th, m -> {}, s -> {});
            assertNonBlank(wv, 1180, 680, "WidgetsView-" + (ar ? "AR" : "EN"));

            SmoothView sv = new SmoothView(th, m -> {}, s -> {});
            assertNonBlank(sv, 1180, 680, "SmoothView-" + (ar ? "AR" : "EN"));

            PecoFenceView pv = new PecoFenceView(th, s -> {});
            assertNonBlank(pv, 1180, 680, "PecoFenceView-" + (ar ? "AR" : "EN"));

            UpdateService svc = new UpdateService();
            SettingsView setv = new SettingsView(th, svc, m -> {}, (r, manual) -> {}, s -> {});
            assertNonBlank(setv, 1180, 680, "SettingsView-" + (ar ? "AR" : "EN"));

            JPanel updPreview = UpdatePromptDialog.buildPreviewPanel(th, sampleRel);
            assertNonBlank(updPreview, 540, 380, "UpdatePromptDialog-" + (ar ? "AR" : "EN"));
        }
        passed++;
        System.out.println("  [PASS] Headless Java2D rendering of all views + UpdatePromptDialog in AR & EN");
    }

    private static void assertNonBlank(JComponent comp, int w, int h, String label) {
        comp.setSize(w, h);
        layoutTree(comp);
        BufferedImage img = new BufferedImage(w, h, BufferedImage.TYPE_INT_ARGB);
        Graphics2D g2 = img.createGraphics();
        g2.setColor(new Color(0x03, 0x09, 0x14));
        g2.fillRect(0, 0, w, h);
        comp.printAll(g2);
        g2.dispose();

        double sum = 0, sumSq = 0;
        int n = 0;
        for (int y = 0; y < h; y += 8) {
            for (int x = 0; x < w; x += 8) {
                int argb = img.getRGB(x, y);
                int r = (argb >> 16) & 0xFF;
                int g = (argb >> 8) & 0xFF;
                int b = argb & 0xFF;
                double lum = 0.2126 * r + 0.7152 * g + 0.0722 * b;
                sum += lum;
                sumSq += lum * lum;
                n++;
            }
        }
        double mean = sum / n;
        double stddev = Math.sqrt(Math.max(0, sumSq / n - mean * mean));
        assertTrue(stddev > 4.0, label + " rendered too flat (stddev=" + stddev + ")");
    }

    private static void layoutTree(Component c) {
        c.doLayout();
        if (c instanceof Container ct) {
            for (Component ch : ct.getComponents()) layoutTree(ch);
        }
    }
}
