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

    private final HttpClient http = HttpClient.newBuilder()
            .executor(Executors.newCachedThreadPool(r -> {
                Thread t = new Thread(r, "ouzen-http");
                t.setDaemon(true);
                return t;
            }))
            .connectTimeout(Duration.ofSeconds(10))
            .followRedirects(HttpClient.Redirect.NORMAL)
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
            if (resp.statusCode() < 200 || resp.statusCode() >= 300) {
                return failCheck(currentVersion, "HTTP " + resp.statusCode());
            }

            Map<String, Object> parsed = NativeBridge.call(MiniJson.obj(
                    "type", "parseUpdateRelease",
                    "currentVersion", currentVersion,
                    "body", resp.body()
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
        } catch (Exception e) {
            return failCheck(currentVersion, e.getMessage() == null ? e.toString() : e.getMessage());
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
