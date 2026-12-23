using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using Ouzen;

var current = new Version(1, 3, 0);
var newer = new Version(1, 4, 0);
byte[] payload = Enumerable.Range(0, 300).Select(i => (byte)i).ToArray();
string digest = Convert.ToHexString(SHA256.HashData(payload)).ToLowerInvariant();
const string name = "OuzenDesktop-1.4.0-x64-Setup.exe";
const string url = "https://github.com/osama2005/Ouzen-Desktop/releases/download/v1.4.0/" + name;
const string redirect = "https://release-assets.githubusercontent.com/github-release-asset/example?fixture";
GitHubInstall.Candidate Parse(string? tag = "v1.4.0", bool prerelease = false, bool draft = false,
    string link = url, long size = 300, string? hash = null, int copies = 1, string state = "uploaded")
{
    var asset = new { id = 345, name, browser_download_url = link, size, digest = hash ?? "sha256:" + digest, state };
    using var doc = JsonDocument.Parse(JsonSerializer.Serialize(new { tag_name = tag, prerelease, draft, assets = Enumerable.Repeat(asset, copies) }));
    return GitHubInstall.Parse(doc.RootElement, current, newer);
}
int checks = 0;
void Check(bool condition, string label)
{
    if (!condition) throw new Exception(label);
    checks++;
}
void Reject(Action action, string label)
{
    try { action(); } catch (InvalidDataException) { checks++; return; }
    throw new Exception(label);
}
async Task RejectAsync(Func<Task> action, string label)
{
    try { await action(); } catch (InvalidDataException) { checks++; return; } catch (IOException) { checks++; return; } catch (OperationCanceledException) { checks++; return; }
    throw new Exception(label);
}
var good = Parse();
Check(good.Size == payload.Length && good.Digest == digest && good.Uri.AbsoluteUri == url, "canonical release rejected");
Reject(() => Parse("v1.3.0"), "rollback");
Reject(() => Parse("v1.4.0-beta.1"), "prerelease tag");
Reject(() => Parse("v01.4.0"), "noncanonical tag");
Reject(() => Parse("v1.4.0.0"), "revision tag");
Reject(() => Parse(prerelease: true), "prerelease flag");
Reject(() => Parse(draft: true), "draft flag");
Reject(() => Parse(link: "http://github.com/osama2005/Ouzen-Desktop/"), "non HTTPS");
Reject(() => Parse(link: url + "?replace=true"), "unexpected query");
Reject(() => Parse(link: url.Replace("osama2005", "different")), "foreign release");
Reject(() => Parse(size: 0), "empty payload");
Reject(() => Parse(size: 600L * 1024 * 1024), "oversize payload");
Reject(() => Parse(hash: "sha256:" + new string('z', 64)), "invalid digest");
Reject(() => Parse(copies: 2), "ambiguous duplicate");
Reject(() => Parse(state: "new"), "unuploaded asset");
Check(GitHubInstall.AssetRedirect(new(redirect)), "approved redirect");
Check(!GitHubInstall.AssetRedirect(new("https://release-assets.githubusercontent.com.evil.example/asset")), "suffix bypass");
Check(!GitHubInstall.AssetRedirect(new("https://other@release-assets.githubusercontent.com/asset")), "userinfo");
Check(!GitHubInstall.AssetRedirect(new("http://release-assets.githubusercontent.com/asset")), "redirect scheme");
Check(!GitHubInstall.AssetRedirect(new("https://release-assets.githubusercontent.com:444/asset")), "redirect port");

using var block = new CancellationTokenSource();
block.Cancel();
string dir = Path.Combine(Path.GetTempPath(), $"OuzenAssetFixture-{Guid.NewGuid():N}");
Directory.CreateDirectory(dir);
try
{
    using (var fake = new HttpClient(new Handler(request => request.Uri.AbsoluteUri == url
        ? Move(redirect) : request.Uri.AbsoluteUri == redirect
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(payload) }
            : throw new Exception("unexpected URL"))))
    {
        string path = await GitHubInstall.Download(fake, good, dir, null, default);
        Check(File.ReadAllBytes(path).SequenceEqual(payload), "published bytes");
        await using (var file = File.OpenRead(path)) await GitHubInstall.Verify(file, good, default);
        await File.AppendAllTextAsync(path, "tamper");
        await using (var file = File.OpenRead(path))
            await RejectAsync(() => GitHubInstall.Verify(file, good, default), "changed file revalidation");
        File.Delete(path);
    }
    using (var badRedirect = new HttpClient(new Handler(request => request.Uri.AbsoluteUri == url
        ? Move("https://example.org/download") : throw new Exception("foreign redirect went to network"))))
        await RejectAsync(() => GitHubInstall.Download(badRedirect, good, dir, null, default), "foreign redirect allowed");
    using (var badDigest = new HttpClient(new Handler(_ =>
        new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[300]) })))
        await RejectAsync(() => GitHubInstall.Download(badDigest, good, dir, null, default), "wrong bytes accepted");
    using (var badLength = new HttpClient(new Handler(_ =>
        new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[299]) })))
        await RejectAsync(() => GitHubInstall.Download(badLength, good, dir, null, default), "bad size accepted");
    using (var cancelled = new HttpClient(new Handler(_ => throw new OperationCanceledException())))
        await RejectAsync(() => GitHubInstall.Download(cancelled, good, dir, null, block.Token), "cancellation ignored");
    Check(!Directory.EnumerateFiles(dir).Any(), "partial or final left after failure");
}
finally { Directory.Delete(dir, true); }
Console.WriteLine($"{checks} updater fixture checks passed (no network and no executable launched).");

static HttpResponseMessage Move(string location)
{
    var response = new HttpResponseMessage(HttpStatusCode.Found);
    response.Headers.Location = new Uri(location);
    return response;
}

sealed class Handler(Func<(Uri Uri, CancellationToken Token), HttpResponseMessage> respond) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        => Task.FromResult(respond((request.RequestUri!, token)));
}
