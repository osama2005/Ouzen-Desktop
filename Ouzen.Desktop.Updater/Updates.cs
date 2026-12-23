using System.Security.Cryptography;
namespace Ouzen;

internal sealed partial class MainWindow
{
    async Task CheckUpdate(bool manual)
    {
        try
        {
            string feed = S.S("feed");
            if (feed == "")
            {
                if (!manual)
                    return;
                var choice = (await Pick(false, ".json")).FirstOrDefault();
                if (choice == null)
                    return;
                feed = choice.Path;
            }
            if (!File.Exists(feed) || new FileInfo(feed).Length > 32768)
                throw new IOException(L("Select a local update manifest.", "اختر ملف تعريف تحديث محلي."));
            var data = Node.Parse(await File.ReadAllTextAsync(feed))!.AsObject();
            if (data.S("app") != "Ouzen Desktop" || !Version.TryParse(data.S("version"), out var version))
                throw new InvalidDataException("Ouzen Desktop manifest");
            if (version <= GitHubInstall.RunningVersion)
            {
                if (manual)
                    Warn(L("This manifest has no newer release.", "لا يحتوي هذا الملف على إصدار أحدث."), true);
                return;
            }
            var path = data.S("file");
            if (Path.GetFileName(path) != path || path.Contains(':') || !new[] { ".zip", ".exe" }.Contains(Path.GetExtension(path).ToLowerInvariant()) || data.S("sha256").Length != 64)
                throw new InvalidDataException("Update file");
            string dir = Path.GetDirectoryName(Path.GetFullPath(feed))!;
            string full = Path.Combine(dir, path);
            await using var stream = File.OpenRead(full);
            var actual = Convert.ToHexString(await SHA256.HashDataAsync(stream));
            if (!actual.Equals(data.S("sha256"), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException(L("Update integrity check failed.", "فشل التحقق من سلامة التحديث."));
            if (!manual)
            {
                Warn(L("A newer local release is available.", "يتوفر إصدار محلي أحدث."), true);
                return;
            }
            var p = Stack();
            p.Children.Add(Hint(data.S("changes")));
            p.Children.Add(Hint(L("SHA-256 matches the local manifest. Confirm its publisher separately. Nothing will run automatically.", "تطابق الملف مع البصمة المحلية. تحقق من الناشر بشكل مستقل. لن يُشغّل أي ملف تلقائيًا.")));
            if (await Dialog("Ouzen Desktop " + version, p, L("Open folder", "فتح المجلد")))
                Open(dir);
        }
        catch (Exception ex) { if (manual) throw; Warn(ex.Message); }
    }
}
