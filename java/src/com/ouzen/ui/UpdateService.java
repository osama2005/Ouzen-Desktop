package com.ouzen.ui;

import java.io.InputStream;
import java.io.OutputStream;
import java.net.URI;
import java.net.http.HttpClient;
import java.net.http.HttpRequest;
import java.net.http.HttpResponse;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.security.MessageDigest;
import java.time.Duration;
import java.util.HexFormat;
import java.util.Map;
import java.util.concurrent.Executors;
import java.util.function.DoubleConsumer;

/**
 * GitHub Releases auto-update checker, streaming downloader, and SHA-256 verifier.
 * Delegates release JSON and SHA256SUMS parsing to Rust (`ouzen-core::update`).
 */
public final class UpdateService {
    public static final String DEFAULT_API_URL =
            "https://api.github.com/repos/osama2005/Ouzen-Desktop/releases/latest";
    public static final String DEFAULT_WEB_LATEST_URL =
            "https://github.com/osama2005/Ouzen-Desktop/releases/latest";

    private final HttpClient http = HttpClient.newBuilder()
            .executor(Executors.newCachedThreadPool(r -> {
                Thread t = new Thread(r, "ouzen-http");
                t.setDaemon(true);
                return t;
            }))
            .connectTimeout(Duration.ofSeconds(10))
            .followRedirects(HttpClient.Redirect.NORMAL)
            .build();

    private final HttpClient noRedirectHttp = HttpClient.newBuilder()
            .executor(Executors.newCachedThreadPool(r -> {
                Thread t = new Thread(r, "ouzen-http-redir");
                t.setDaemon(true);
                return t;
            }))
            .connectTimeout(Duration.ofSeconds(10))
            .followRedirects(HttpClient.Redirect.NEVER)
            .build();

    public record CheckResult(
            boolean ok,
            String error,
            String currentVersion,
            String latestVersion,
            boolean updateAvailable,
            String releaseName,
            String releaseNotes,
            String htmlUrl,
            String publishedAt,
            String setupFilename,
            String setupDownloadUrl,
            long setupSize,
            String checksumsUrl
    ) {}

    public record DownloadResult(
            boolean ok,
            String error,
            Path filePath,
            String sha256,
            boolean checksumVerified
    ) {}

    public CheckResult checkLatest(String currentVersion, String apiUrlOverride) {
        String fallback = (apiUrlOverride == null || apiUrlOverride.isBlank()) ? DEFAULT_WEB_LATEST_URL : "";
        return checkLatest(currentVersion, apiUrlOverride, fallback);
    }

    public CheckResult checkLatest(String currentVersion, String apiUrlOverride, String redirectFallbackUrl) {
        String url = (apiUrlOverride != null && !apiUrlOverride.isBlank())
                ? apiUrlOverride.trim()
                : DEFAULT_API_URL;
        try {
            HttpRequest req = HttpRequest.newBuilder()
                    .uri(URI.create(url))
                    .timeout(Duration.ofSeconds(15))
                    .header("Accept", "application/vnd.github+json")
                    .header("User-Agent", "OuzenDesktop/" + currentVersion)
                    .GET()
                    .build();
            HttpResponse<String> resp = http.send(req, HttpResponse.BodyHandlers.ofString(StandardCharsets.UTF_8));
            int code = resp.statusCode();
            if ((code == 403 || code == 429) && redirectFallbackUrl != null && !redirectFallbackUrl.isBlank()) {
                return checkViaWebRedirect(currentVersion, redirectFallbackUrl);
            }
            if (code < 200 || code >= 300) {
                return failCheck(currentVersion, "HTTP " + code);
            }
            return parseReleaseBody(currentVersion, resp.body());
        } catch (Exception e) {
            return failCheck(currentVersion, e.getMessage() == null ? e.toString() : e.getMessage());
        }
    }

    private CheckResult checkViaWebRedirect(String currentVersion, String webLatestUrl) {
        try {
            HttpRequest req = HttpRequest.newBuilder()
                    .uri(URI.create(webLatestUrl))
                    .timeout(Duration.ofSeconds(15))
                    .header("User-Agent", "OuzenDesktop/" + currentVersion)
                    .GET()
                    .build();
            HttpResponse<Void> resp = noRedirectHttp.send(req, HttpResponse.BodyHandlers.discarding());
            int code = resp.statusCode();
            if (code < 300 || code >= 400) {
                return failCheck(currentVersion, "Redirect fallback HTTP " + code);
            }
            String location = resp.headers().firstValue("Location").orElse("");
            int tagIdx = location.lastIndexOf("/tag/");
            if (tagIdx < 0) {
                return failCheck(currentVersion, "Unexpected redirect location: " + location);
            }
            String tag = location.substring(tagIdx + "/tag/".length()).trim();
            int q = tag.indexOf('?');
            if (q >= 0) tag = tag.substring(0, q);
            int hash = tag.indexOf('#');
            if (hash >= 0) tag = tag.substring(0, hash);
            if (tag.isEmpty()) {
                return failCheck(currentVersion, "Empty tag in redirect location");
            }
            String ver = tag.replaceFirst("^[vV]", "");
            String htmlUrl = "https://github.com/osama2005/Ouzen-Desktop/releases/tag/" + tag;
            String dlBase = "https://github.com/osama2005/Ouzen-Desktop/releases/download/" + tag + "/";
            String setupName = "OuzenDesktop-" + ver + "-x64-Setup.exe";
            String synthBody = MiniJson.stringify(MiniJson.obj(
                    "tag_name", tag,
                    "name", "Ouzen Desktop " + tag,
                    "body", "Detected via GitHub release redirect fallback.",
                    "html_url", htmlUrl,
                    "published_at", "",
                    "draft", false,
                    "prerelease", false,
                    "assets", MiniJson.arr(
                            MiniJson.obj("name", setupName, "size", 0, "browser_download_url", dlBase + setupName),
                            MiniJson.obj("name", "SHA256SUMS.txt", "size", 0, "browser_download_url", dlBase + "SHA256SUMS.txt")
                    )
            ));
            return parseReleaseBody(currentVersion, synthBody);
        } catch (Exception e) {
            return failCheck(currentVersion, e.getMessage() == null ? e.toString() : e.getMessage());
        }
    }

    private CheckResult parseReleaseBody(String currentVersion, String body) {
        Map<String, Object> parsed = NativeBridge.call(MiniJson.obj(
                "type", "parseUpdateRelease",
                "currentVersion", currentVersion,
                "body", body
        ));
        if (!MiniJson.bool(parsed, "ok", false)) {
            return failCheck(currentVersion, MiniJson.str(parsed, "error", "Failed to parse release JSON"));
        }
        Map<String, Object> d = MiniJson.getObj(parsed, "data");
        return new CheckResult(
                true,
                "",
                MiniJson.str(d, "currentVersion", currentVersion),
                MiniJson.str(d, "latestVersion", currentVersion),
                MiniJson.bool(d, "updateAvailable", false),
                MiniJson.str(d, "releaseName", ""),
                MiniJson.str(d, "releaseNotes", ""),
                MiniJson.str(d, "htmlUrl", ""),
                MiniJson.str(d, "publishedAt", ""),
                MiniJson.str(d, "setupFilename", ""),
                MiniJson.str(d, "setupDownloadUrl", ""),
                MiniJson.longVal(d, "setupSize", 0L),
                MiniJson.str(d, "checksumsUrl", "")
        );
    }

    /** Standalone HTTPS TLS smoke check invoked by CI against the bundled jlink runtime. */
    public static void main(String[] args) throws Exception {
        if (args.length == 0 || !"--verify-https".equals(args[0])) {
            System.out.println("Usage: UpdateService --verify-https");
            return;
        }
        UpdateService svc = new UpdateService();
        HttpRequest req = HttpRequest.newBuilder()
                .uri(URI.create(DEFAULT_API_URL))
                .timeout(Duration.ofSeconds(15))
                .header("Accept", "application/vnd.github+json")
                .header("User-Agent", "OuzenDesktop-HttpsCheck")
                .GET()
                .build();
        HttpResponse<String> resp = svc.http.send(req, HttpResponse.BodyHandlers.ofString(StandardCharsets.UTF_8));
        int status = resp.statusCode();
        System.out.println("HTTPS_STATUS=" + status);
        if (status >= 200 && status < 300) {
            Map<String, Object> obj = MiniJson.parseObject(resp.body());
            String tag = MiniJson.str(obj, "tag_name", "");
            System.out.println("HTTPS_TAG=" + tag);
            if (tag.isEmpty()) throw new RuntimeException("Missing tag_name in live GitHub response");
            System.out.println("HTTPS_TLS_OK");
        } else if (status == 403 || status == 429) {
            // Confirm fallback HTTPS redirect handshake also succeeds over TLS
            HttpRequest rReq = HttpRequest.newBuilder()
                    .uri(URI.create(DEFAULT_WEB_LATEST_URL))
                    .timeout(Duration.ofSeconds(15))
                    .header("User-Agent", "OuzenDesktop-HttpsCheck")
                    .GET()
                    .build();
            HttpResponse<Void> rResp = svc.noRedirectHttp.send(rReq, HttpResponse.BodyHandlers.discarding());
            String loc = rResp.headers().firstValue("Location").orElse("");
            System.out.println("HTTPS_FALLBACK_STATUS=" + rResp.statusCode() + " LOC=" + loc);
            if (rResp.statusCode() < 300 || rResp.statusCode() >= 400 || !loc.contains("/tag/")) {
                throw new RuntimeException("Fallback HTTPS redirect check failed: " + rResp.statusCode());
            }
            System.out.println("HTTPS_TLS_OK_FALLBACK");
        } else {
            throw new RuntimeException("Unexpected GitHub HTTPS status: " + status);
        }
    }

    public DownloadResult downloadAndVerify(
            CheckResult release,
            Path updatesDir,
            DoubleConsumer onProgress) {
        if (release == null || release.setupDownloadUrl().isBlank() || release.setupFilename().isBlank()) {
            return new DownloadResult(false, "No installer asset available", null, "", false);
        }
        String safeName = Path.of(release.setupFilename()).getFileName().toString();
        if (!safeName.toLowerCase().endsWith(".exe")) {
            return new DownloadResult(false, "Unexpected installer filename: " + safeName, null, "", false);
        }
        Path dest = updatesDir.resolve(safeName);
        try {
            Files.createDirectories(updatesDir);
            String expectedHash = "";
            if (!release.checksumsUrl().isBlank()) {
                HttpRequest cReq = HttpRequest.newBuilder()
                        .uri(URI.create(release.checksumsUrl()))
                        .timeout(Duration.ofSeconds(15))
                        .header("User-Agent", "OuzenDesktop/" + release.currentVersion())
                        .GET()
                        .build();
                HttpResponse<String> cResp = http.send(cReq, HttpResponse.BodyHandlers.ofString(StandardCharsets.UTF_8));
                if (cResp.statusCode() >= 200 && cResp.statusCode() < 300) {
                    Map<String, Object> sumRes = NativeBridge.call(MiniJson.obj(
                            "type", "parseSha256Sums",
                            "text", cResp.body(),
                            "filename", safeName
                    ));
                    if (MiniJson.bool(sumRes, "ok", false)) {
                        Map<String, Object> sd = MiniJson.getObj(sumRes, "data");
                        expectedHash = MiniJson.str(sd, "sha256", "").toUpperCase();
                    }
                }
            }

            HttpRequest dReq = HttpRequest.newBuilder()
                    .uri(URI.create(release.setupDownloadUrl()))
                    .timeout(Duration.ofMinutes(5))
                    .header("User-Agent", "OuzenDesktop/" + release.currentVersion())
                    .GET()
                    .build();
            HttpResponse<InputStream> dResp = http.send(dReq, HttpResponse.BodyHandlers.ofInputStream());
            if (dResp.statusCode() < 200 || dResp.statusCode() >= 300) {
                return new DownloadResult(false, "Download failed (HTTP " + dResp.statusCode() + ")", null, "", false);
            }

            long total = dResp.headers().firstValueAsLong("Content-Length").orElse(release.setupSize());
            Path tmp = updatesDir.resolve(safeName + ".part");
            MessageDigest md = MessageDigest.getInstance("SHA-256");
            long readTotal = 0;
            byte[] buf = new byte[16384];
            try (InputStream in = dResp.body(); OutputStream out = Files.newOutputStream(tmp)) {
                int n;
                while ((n = in.read(buf)) >= 0) {
                    if (n == 0) continue;
                    out.write(buf, 0, n);
                    md.update(buf, 0, n);
                    readTotal += n;
                    if (onProgress != null && total > 0) {
                        onProgress.accept(Math.min(1.0, readTotal / (double) total));
                    }
                }
            }

            String actualHash = HexFormat.of().withUpperCase().formatHex(md.digest());
            if (!expectedHash.isEmpty() && !expectedHash.equalsIgnoreCase(actualHash)) {
                Files.deleteIfExists(tmp);
                return new DownloadResult(
                        false,
                        "SHA-256 mismatch (expected " + expectedHash.substring(0, 12) + "..., got " + actualHash.substring(0, 12) + "...)",
                        null,
                        actualHash,
                        false
                );
            }

            Files.deleteIfExists(dest);
            Files.move(tmp, dest);
            if (onProgress != null) onProgress.accept(1.0);
            return new DownloadResult(true, "", dest, actualHash, !expectedHash.isEmpty());
        } catch (Exception e) {
            try { Files.deleteIfExists(updatesDir.resolve(safeName + ".part")); } catch (Exception ignored) {}
            return new DownloadResult(false, e.getMessage() == null ? e.toString() : e.getMessage(), null, "", false);
        }
    }

    private static CheckResult failCheck(String cur, String err) {
        return new CheckResult(false, err, cur, cur, false, "", "", "", "", "", "", 0L, "");
    }
}
