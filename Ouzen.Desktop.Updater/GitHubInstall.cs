using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;

namespace Ouzen;

internal static class GitHubInstall
{
    internal const string Repository = "osama2005/Ouzen-Desktop";
    internal static readonly Uri Latest = new("https://api.github.com/repos/" + Repository + "/releases/latest");
    const int MaxManifest = 512 * 1024;
    const long MaxInstaller = 512L * 1024 * 1024;
    static readonly HttpClient Client = new(new HttpClientHandler
    {
        AllowAutoRedirect = false, UseCookies = false, UseDefaultCredentials = false,
        AutomaticDecompression = DecompressionMethods.None
    }) { Timeout = Timeout.InfiniteTimeSpan };

    internal sealed record Candidate(Version Version, Uri Uri, long Size, string Digest);

    internal static Version RunningVersion
    {
        get
        {
            var version = typeof(GitHubInstall).Assembly.GetName().Version
                ?? throw new InvalidDataException("Missing assembly version.");
            return new Version(version.Major, version.Minor, Math.Max(0, version.Build));
        }
    }

    static bool StableTag(string? tag, out Version version)
    {
        version = new Version();
        if (tag is null || tag.Length is < 6 or > 16 || tag[0] != 'v'
            || !Version.TryParse(tag[1..], out var parsed) || parsed.Build < 0 || parsed.Revision >= 0
            || tag != "v" + parsed.ToString(3)) return false;
        version = parsed;
        return true;
    }

    internal static Candidate Parse(JsonElement root, Version current, Version shown)
    {
        if (root.GetProperty("draft").GetBoolean() || root.GetProperty("prerelease").GetBoolean()
            || !StableTag(root.GetProperty("tag_name").GetString(), out var version)
            || version <= current || version != shown)
            throw new InvalidDataException("No matching newer stable release.");
        string name = $"OuzenDesktop-{version}-x64-Setup.exe";
        string expected = $"https://github.com/{Repository}/releases/download/v{version}/{name}";
        Candidate? found = null;
        foreach (var asset in root.GetProperty("assets").EnumerateArray())
        {
            if (asset.GetProperty("name").GetString() != name) continue;
            if (found is not null || asset.GetProperty("state").GetString() != "uploaded"
                || asset.GetProperty("id").GetInt64() <= 0
                || asset.GetProperty("browser_download_url").GetString() != expected)
                throw new InvalidDataException("Unexpected installer asset.");
            long length = asset.GetProperty("size").GetInt64();
            string digest = asset.GetProperty("digest").GetString() ?? "";
            if (length is < 64 or > MaxInstaller || digest.Length != 71 || !digest.StartsWith("sha256:", StringComparison.Ordinal)
                || !digest.AsSpan(7).ToString().All(char.IsAsciiHexDigit))
                throw new InvalidDataException("Installer SHA-256 or size unavailable.");
            found = new(version, new Uri(expected), length, digest[7..]);
        }
        return found ?? throw new InvalidDataException("Release has no verified x64 installer.");
    }

    internal static bool AssetRedirect(Uri uri)
    {
        return uri.IsAbsoluteUri && uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort
            && uri.UserInfo.Length == 0 && uri.Fragment.Length == 0
            && (uri.IdnHost == "release-assets.githubusercontent.com" || uri.IdnHost == "objects.githubusercontent.com")
            && uri.AbsolutePath.Length > 1;
    }

    static async Task<HttpResponseMessage> Get(HttpClient http, Uri uri, bool manifest, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        request.Headers.UserAgent.ParseAdd("Ouzen-Desktop");
        request.Headers.Accept.ParseAdd(manifest ? "application/vnd.github+json" : "application/octet-stream");
        if (manifest) request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
        return await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
    }

    static async Task<byte[]> ReadManifest(HttpClient http, CancellationToken token)
    {
        using var response = await Get(http, Latest, true, token).ConfigureAwait(false);
        if (response.StatusCode != HttpStatusCode.OK || response.Content.Headers.ContentLength > MaxManifest)
            throw new IOException("GitHub release manifest unavailable.");
        await using var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        byte[] chunk = new byte[16 * 1024];
        while (true)
        {
            int n = await stream.ReadAsync(chunk.AsMemory(), token).ConfigureAwait(false);
            if (n == 0) return buffer.ToArray();
            if (buffer.Length + n > MaxManifest) throw new InvalidDataException("GitHub manifest too large.");
            buffer.Write(chunk, 0, n);
        }
    }

    internal static async Task<Candidate> LatestInstaller(Version shown, CancellationToken token)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(25));
        using var json = JsonDocument.Parse(await ReadManifest(Client, deadline.Token).ConfigureAwait(false));
        return Parse(json.RootElement, RunningVersion, shown);
    }

    static async Task<HttpResponseMessage> AssetResponse(HttpClient http, Candidate source, CancellationToken token)
    {
        string exact = $"https://github.com/{Repository}/releases/download/v{source.Version}/OuzenDesktop-{source.Version}-x64-Setup.exe";
        if (source.Uri.OriginalString != exact) throw new InvalidDataException("Unexpected installer origin.");
        Uri uri = source.Uri;
        for (int hop = 0; hop <= 3; hop++)
        {
            var response = await Get(http, uri, false, token).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.OK) return response;
            using (response)
            {
                var next = response.Headers.Location;
                if ((int)response.StatusCode is not (301 or 302 or 303 or 307 or 308)
                    || next is null || !AssetRedirect(next))
                    throw new IOException("Unexpected installer download response.");
                uri = next;
            }
        }
        throw new IOException("Too many installer redirects.");
    }

    internal static async Task<string> Download(Candidate source, string directory, IProgress<int>? progress,
        CancellationToken token)
    {
        return await Download(Client, source, directory, progress, token).ConfigureAwait(false);
    }

    internal static async Task<string> Download(HttpClient http, Candidate source, string directory, IProgress<int>? progress,
        CancellationToken token)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromMinutes(15));
        token = deadline.Token;
        string name = $"OuzenDesktop-{source.Version}-x64-Setup.exe";
        string file = Path.Combine(directory, name);
        string partial = file + ".part";
        bool owned = false;
        try
        {
            using var response = await AssetResponse(http, source, token).ConfigureAwait(false);
            if (response.Content.Headers.ContentLength is long size && size != source.Size
                || response.Content.Headers.ContentEncoding.Count != 0)
                throw new InvalidDataException("Unexpected installer length or encoding.");
            await using var input = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            byte[] bytes = new byte[128 * 1024];
            long total = 0;
            int reported = -1;
            await using (var output = new FileStream(partial, FileMode.CreateNew, FileAccess.Write, FileShare.None, 128 * 1024, true))
            {
                owned = true;
                while (true)
                {
                    int n = await input.ReadAsync(bytes.AsMemory(), token).ConfigureAwait(false);
                    if (n == 0) break;
                    if (total + n > source.Size) throw new InvalidDataException("Installer exceeds declared size.");
                    await output.WriteAsync(bytes.AsMemory(0, n), token).ConfigureAwait(false);
                    hash.AppendData(bytes, 0, n);
                    total += n;
                    int percent = (int)(total * 100 / source.Size);
                    if (percent != reported) { progress?.Report(Math.Min(percent, 99)); reported = percent; }
                }
            }
            if (total != source.Size || !Convert.ToHexString(hash.GetHashAndReset()).Equals(source.Digest, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Installer verification failed.");
            token.ThrowIfCancellationRequested();
            File.Move(partial, file);
            owned = false;
            progress?.Report(100);
            return file;
        }
        finally
        {
            if (owned) { try { File.Delete(partial); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        }
    }

    internal static async Task Verify(Stream file, Candidate candidate, CancellationToken token)
    {
        if (file.Length != candidate.Size
            || !Convert.ToHexString(await SHA256.HashDataAsync(file, token).ConfigureAwait(false))
                .Equals(candidate.Digest, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Downloaded installer changed.");
    }
}
