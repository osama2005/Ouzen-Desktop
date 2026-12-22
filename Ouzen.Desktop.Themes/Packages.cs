using System.IO.Compression;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Text.Json;
using System.Text;
namespace Ouzen;

internal static class Packages
{
    const int MaxMedia = 256 * 1024 * 1024;
    static readonly Dictionary<string, byte[]> signatures = new()
    {
        [".jpg"] = [255, 216, 255],
        [".jpeg"] = [255, 216, 255],
        [".png"] = [137, 80, 78, 71, 13, 10, 26, 10],
        [".bmp"] = [66, 77],
        [".gif"] = "GIF8"u8.ToArray(),
        [".webp"] = "RIFF"u8.ToArray(),
        [".mp4"] = "ftyp"u8.ToArray(),
        [".webm"] = [26, 69, 223, 163],
        [".mkv"] = [26, 69, 223, 163]
    };
    static string String(JsonObject o, string name) => o[name]?.GetValue<string>() ?? "";
    static void Require(bool ok)
    {
        if (!ok)
            throw new InvalidDataException("Invalid Ouzen package / حزمة غير صالحة");
    }
    static void Validate(JsonObject o)
    {
        Require(o.Count <= 10 && o.All(k => k.Key is "v" or "name" or "theme" or "accent" or "bg" or "fg" or "appearance" or "style" or "media" or "limit"));
        Require(o["v"]?.GetValue<int>() == 1 && String(o, "name").Length is > 0 and <= 100 && !String(o, "name").Any(char.IsControl));
        foreach (var key in new[] { "accent", "bg", "fg" })
            Require(Regex.IsMatch(String(o, key), @"\A#[a-fA-F0-9]{6}\z"));
        Require(String(o, "appearance") is "light" or "dark" or "system");
        Require(String(o, "style") is "modern" or "minimal" or "classic" or "glass" or "compact" or "rounded" or "transparent" or "solid" or "outline" or "floating" or "macOS" or "borderless");
        Require(!o.ContainsKey("limit") || o["limit"]!.GetValue<int>() is 15 or 24 or 30 or 60);
        if (o.ContainsKey("media"))
            Require(signatures.Keys.Any(ext => String(o, "media") == "wall" + ext));
        Require(!o.ContainsKey("theme") || String(o, "theme").Length <= 100);
    }
    static void Signature(Stream s, string ext)
    {
        Span<byte> header = stackalloc byte[16];
        s.ReadExactly(header);
        Require(header[(ext == ".mp4" ? 4 : 0)..].StartsWith(signatures[ext]));
        if (ext == ".webp")
            Require(header[8..].StartsWith("WEBP"u8));
    }
    static void BoundedCopy(Stream input, Stream output, long bytes, int max)
    {
        Require(bytes > 0 && bytes <= max);
        var buffer = new byte[65536];
        long total = 0;
        int n;
        while ((n = input.Read(buffer, 0, buffer.Length)) > 0)
        {
            total += n;
            Require(total <= bytes && total <= max);
            output.Write(buffer, 0, n);
        }
        Require(total == bytes);
    }
    public static void Write(string destination, JsonObject input)
    {
        var manifest = input.DeepClone().AsObject();
        string path = String(manifest, "file");
        if (path != "" && string.Equals(Path.GetFullPath(path), Path.GetFullPath(destination), StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Choose another filename");
        manifest.Remove("file");
        manifest.Remove("media");
        string ext = Path.GetExtension(path).ToLowerInvariant();
        if (path != "")
            manifest["media"] = "wall" + ext;
        Validate(manifest);
        string temp = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var zip = ZipFile.Open(temp, ZipArchiveMode.Create))
            {
                using (var stream = zip.CreateEntry("manifest.json").Open())
                    JsonSerializer.Serialize(stream, manifest);
                if (path != "")
                {
                    using var file = File.OpenRead(path);
                    Signature(file, ext);
                    file.Position = 0;
                    using var output = zip.CreateEntry("wall" + ext, CompressionLevel.NoCompression).Open();
                    BoundedCopy(file, output, file.Length, MaxMedia);
                }
            }
            File.Move(temp, destination, true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
    public static JsonObject Read(string archive, string library)
    {
        Require(new FileInfo(archive).Length <= MaxMedia + 65536);
        using var zip = ZipFile.OpenRead(archive);
        Require(zip.Entries.Count is 1 or 2);
        foreach (var entry in zip.Entries)
            Require((entry.ExternalAttributes & 0x400) == 0 && ((entry.ExternalAttributes >> 16) & 0xF000) != 0xA000);
        var manifest = zip.GetEntry("manifest.json") ?? throw new InvalidDataException("Missing manifest");
        using var bytes = new MemoryStream();
        using (var input = manifest.Open())
            BoundedCopy(input, bytes, manifest.Length, 16384);
        var app = JsonNode.Parse(bytes.ToArray(), documentOptions: new JsonDocumentOptions { MaxDepth = 6 })!.AsObject();
        Validate(app);
        string media = String(app, "media");
        Require(zip.Entries.Count == (media.Length > 0 ? 2 : 1));
        if (media != "")
        {
            var file = zip.GetEntry(media) ?? throw new InvalidDataException("Missing media");
            string ext = Path.GetExtension(media);
            Directory.CreateDirectory(library);
            var dest = Path.Combine(library, Guid.NewGuid().ToString("N") + ext);
            try
            {
                using var stream = file.Open();
                using var output = new FileStream(dest, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
                BoundedCopy(stream, output, file.Length, MaxMedia);
                output.Position = 0;
                Signature(output, ext);
            }
            catch { if (File.Exists(dest)) File.Delete(dest); throw; }
            app["file"] = dest;
            app.Remove("media");
        }
        return app;
    }
}
