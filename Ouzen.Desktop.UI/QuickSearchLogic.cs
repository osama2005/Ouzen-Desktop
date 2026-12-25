using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FileAttributes = System.IO.FileAttributes;

namespace Ouzen;

internal enum QuickKind { Destination, CatalogWidget, SavedWidget, OrganizerSearch, StartShortcut, DesktopFile, DesktopFolder }
internal sealed record QuickTarget(string Id, string English, string Arabic, string Words, QuickKind Kind,
    string Route = "", string Tab = "", string Value = "")
{
    public string Title(bool arabic) => arabic ? Arabic : English;
}

internal static class QuickSearchLogic
{
    static QuickTarget Page(string id, string en, string ar, string words = "") =>
        new("page." + id, en, ar, words, QuickKind.Destination, id);
    static QuickTarget Settings(string id, string en, string ar, string words) =>
        new("settings." + id,en,ar,words,QuickKind.Destination,"settings",id);
    static QuickTarget Personal(string id,string en,string ar,string words) =>
        new("personal." + id,en,ar,words,QuickKind.Destination,"personal",id);
    internal static readonly QuickTarget[] Destinations = [
        Page("home","Home","الرئيسية","dashboard overview لوحة تحكم"),
        Page("walls","Wallpapers","الخلفيات","wallpaper images backgrounds خلفية صورة فيديو"),
        Page("widgets","Widgets","الويدجت","widget cards tools أدوات بطاقات"),
        Page("dock","Nexus Dock","نيكسوس دوك","nexus winstep dock modules reflections themes alarms نيكسوس وينستيب شريط عائم مؤثرات انعكاسات منبهات"),
        Page("groups","PecoFence","بيكو فنس","desktop organization organize fences organizer pecofence تنظيم سطح المكتب بيكوفينس بيقو فنس بكو فنس"),
        Page("themes","Themes","الثيمات","theme styles سمات قوالب"),
        Page("personal","Personalization","التخصيص","personalization icons cursor رموز مؤشر"),
        Page("profiles","Smart Profiles","الأوضاع الذكية","profiles gaming battery focus schedule day night wallpaper time وضع ألعاب طاقة تركيز جدول جدولة وقت خلفية نهار ليل"),
        Page("monitor","System Monitor","مراقبة النظام","cpu ram gpu network battery usage performance أداء موارد"),
        Page("settings","Settings","الإعدادات","settings preferences ضبط خيارات"),
        Page("about","About","حول البرنامج","version about details إصدار"),
        Page("files","File Manager","مدير الملفات","files folders dual panes tabs explorer preview مدير ملفات مجلدات مستكشف معاينة"),
        Settings("general","Language and startup","اللغة وبدء التشغيل","general language startup windows login tray close minimize عام تشغيل بداية ويندوز إغلاق تصغير خلفية خروج"),
        Settings("appearance","Appearance and colors","المظهر والألوان","theme dark light accent contrast motion text scale sidebar preview ثيم فاتح داكن لون حركة معاينة خط قائمة نص"),
        Settings("performance","Performance settings","إعدادات الأداء","fps battery hardware acceleration low high refresh limit سلاسة إطارات طاقة بطارية توفير معالج"),
        Settings("displays","Displays","الشاشات","monitors detection resolution arrange dpi دقة شاشات ترتيب كشف"),
        Settings("storage","Storage and backup","التخزين والنسخ الاحتياطي","export import restore cache files database storage استيراد تصدير نسخ احتياطي ذاكرة تخزين"),
        Settings("updates","Updates","التحديثات","github new version update installer download ترقية إصدار تحديث تنزيل"),
        Settings("advanced","Advanced and diagnostics","متقدمة وتشخيص","advanced safe mode reset restore reload logs exit وضع آمن إعادة ضبط استعادة تشخيص خروج سجل"),
        Settings("shortcuts","Keyboard shortcuts","اختصارات لوحة المفاتيح","shortcuts hotkeys keyboard key combinations اختصار اختصارات مفاتيح كيبورد"),
        Settings("accessibility","Accessibility","تسهيل الاستخدام","contrast motion sound scale تباين حركة صوت خط"),
        Settings("notifications","Notifications","الإشعارات","update warning events تحديث تنبيه"),
        Settings("changelog","What’s new","ما الجديد","release changelog version changes سجل تغييرات إصدار"),
        Personal("desktop","Desktop icons","أيقونات سطح المكتب","icons size desktop arrange حجم أيقونات ترتيب"),
        Personal("cursor","Cursor","المؤشر","mouse pointer cursor فأرة ماوس مؤشر"),
        Personal("windows","Windows appearance","مظهر ويندوز","windows appearance theme colors نظام ألوان مظهر")
    ];
    internal const int FavoriteLimit = 16;
    internal static bool CanFavorite(QuickTarget target) =>
        target.Kind == QuickKind.Destination && Destinations.Any(t => t.Id == target.Id);
    internal static bool IsFavoriteId(string id) => Destinations.Any(t => t.Id == id);

    // Match Arabic variants, Arabic-Indic digits and English without requiring
    // keyboard/layout switching or exact harakat. Only literal word tokens.
    internal static string Normalize(string value)
    {
        // Preserve search availability for unusual malformed UTF-16 input.
        string normalized;
        try { normalized=value.Normalize(NormalizationForm.FormKC).Normalize(NormalizationForm.FormD); }
        catch(ArgumentException) { normalized=value; }
        var buffer = new StringBuilder(normalized.Length);
        bool space = true;
        foreach (char c in normalized)
        {
            if (c == '\u0640' || char.GetUnicodeCategory(c) is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark or UnicodeCategory.SpacingCombiningMark)
                continue;
            char mapped = c switch
            {
                '\u0649' => '\u064A', '\u0629' => '\u0647',
                >= '\u0660' and <= '\u0669' => (char)('0' + c - '\u0660'),
                >= '\u06F0' and <= '\u06F9' => (char)('0' + c - '\u06F0'),
                _ => char.ToLowerInvariant(c)
            };
            if (char.IsLetterOrDigit(mapped)) { buffer.Append(mapped); space = false; }
            else if (!space) { buffer.Append(' '); space = true; }
        }
        return buffer.ToString().Trim();
    }

    internal static int Score(QuickTarget target, string query, bool arabic, ISet<string> favorites)
    {
        string q = Normalize(query);
        int preferred = favorites.Contains(target.Id) ? 5 : 0;
        if (q.Length == 0) return preferred;
        string name = Normalize(target.Title(arabic));
        string other = Normalize(target.Title(!arabic));
        string all = name + " " + other + " " + Normalize(target.Words);
        if (!q.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(token => all.Contains(token, StringComparison.Ordinal)))
            return -1;
        if (name == q || other == q) return 120 + preferred;
        if (name.StartsWith(q, StringComparison.Ordinal) || other.StartsWith(q,StringComparison.Ordinal)) return 90 + preferred;
        if (name.Contains(q,StringComparison.Ordinal) || other.Contains(q,StringComparison.Ordinal)) return 70 + preferred;
        return 40 + preferred;
    }

    internal static IReadOnlyList<string> ReadFavorites(string file)
    {
        if (!File.Exists(file)) return [];
        // Refuse malformed or excessive data; do not silently replace it.
        using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (stream.Length > 16_384) throw new InvalidDataException("Favorites size");
        var ids = JsonSerializer.Deserialize<string[]>(stream) ?? throw new InvalidDataException("Favorites data");
        if (ids.Length > FavoriteLimit || ids.Any(id => id == null || !IsFavoriteId(id)) ||
            ids.Distinct(StringComparer.Ordinal).Count() != ids.Length)
            throw new InvalidDataException("Favorites data");
        return ids;
    }

    internal static IReadOnlyList<string> SetFavorite(string file, string id, bool enabled)
    {
        if (!IsFavoriteId(id)) throw new InvalidDataException("Unsupported favorite");
        file = Path.GetFullPath(file);
        string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(file.ToUpperInvariant())))[..24];
        using var gate = new Mutex(false,"OuzenQuickFavorites-" + hash);
        bool held = false;
        string? temporary = null;
        try
        {
            try { held = gate.WaitOne(TimeSpan.FromSeconds(2)); }
            catch (AbandonedMutexException) { held = true; }
            if (!held) throw new IOException("Favorites busy");
            var ids = ReadFavorites(file).ToList();
            if (enabled)
            {
                if (ids.Contains(id)) return ids;
                if (ids.Count >= FavoriteLimit) throw new InvalidOperationException("Favorites limit");
                ids.Add(id);
            }
            else if (!ids.Remove(id)) return ids;
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            temporary = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
            using (var stream = new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                JsonSerializer.Serialize(stream,ids);
                stream.Flush(true);
            }
            File.Move(temporary,file,true);
            temporary = null;
            return ids;
        }
        finally
        {
            if (temporary != null) { try { File.Delete(temporary); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
            if (held) gate.ReleaseMutex();
        }
    }
}

internal static class QuickSearchFiles
{
    const int Limit = 1800;
    static readonly HashSet<string> Documents = new(StringComparer.OrdinalIgnoreCase)
    { ".txt", ".md", ".pdf", ".doc", ".docx", ".rtf", ".xls", ".xlsx", ".ppt", ".pptx",
      ".csv", ".png", ".jpg", ".jpeg", ".webp", ".bmp", ".gif", ".mp3", ".wav", ".flac",
      ".m4a", ".mp4", ".mkv", ".webm", ".mov", ".zip", ".7z" };

    static bool Local(string path)
    {
        // No UNC, substituted device path, ADS, or cloud/reparse traversal.
        if (path.Length < 3 || !char.IsAsciiLetter(path[0]) || path[1] != ':' || path[2] != '\\' ||
            path.IndexOf(':',2) >= 0 || path.Any(char.IsControl)) return false;
        try { return new DriveInfo(path[..3]).DriveType == DriveType.Fixed; }
        catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException) { return false; }
    }
    static bool SafeAttributes(FileAttributes attributes) =>
        (attributes & (FileAttributes.ReparsePoint | FileAttributes.Offline | FileAttributes.Hidden | FileAttributes.System)) == 0;
    static bool SafePath(string path, bool directory)
    {
        if (!Local(path)) return false;
        try
        {
            var a = File.GetAttributes(path);
            if (!SafeAttributes(a) || a.HasFlag(FileAttributes.Directory) != directory) return false;
            // Revalidate each ancestor; never descend through a junction.
            var parent = Directory.GetParent(path);
            while (parent != null)
            {
                var p = parent.Attributes;
                if ((p & (FileAttributes.ReparsePoint | FileAttributes.Offline)) != 0) return false;
                parent = parent.Parent;
            }
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { return false; }
    }
    internal static string[] StartRoots() => [Environment.GetFolderPath(Environment.SpecialFolder.Programs),
        Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms)];
    internal static string[] DesktopRoots() => [Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)];

    static bool Within(string root,string path,bool shallow)
    {
        if (string.IsNullOrWhiteSpace(root) || !Local(root) || !SafePath(root,true)) return false;
        try
        {
            var relative = Path.GetRelativePath(root,path);
            if (relative is "." or ".." || Path.IsPathRooted(relative) ||
                relative.StartsWith(".."+Path.DirectorySeparatorChar,StringComparison.Ordinal) ||
                relative.StartsWith(".."+Path.AltDirectorySeparatorChar,StringComparison.Ordinal)) return false;
            return !shallow || relative.IndexOfAny([Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar]) < 0;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { return false; }
    }

    static bool IsShellLink(string path)
    {
        // Read exactly the fixed header, not the target or any icon. A file
        // renamed to .lnk is not a Start shortcut merely by its extension.
        try
        {
            using var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
            Span<byte> header=stackalloc byte[20];
            input.ReadExactly(header);
            return System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(header[..4])==0x4c &&
                new Guid(header[4..])==new Guid("00021401-0000-0000-C000-000000000046");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { return false; }
    }

    internal static bool CanOpen(QuickTarget target)
    {
        string path = target.Value;
        try
        {
            if (!string.Equals(path,Path.GetFullPath(path),StringComparison.OrdinalIgnoreCase)) return false;
            return target.Kind switch
            {
                QuickKind.StartShortcut => string.Equals(Path.GetExtension(path),".lnk",StringComparison.OrdinalIgnoreCase) &&
                    StartRoots().Any(root => Within(root,path,false)) && SafePath(path,false) && IsShellLink(path),
                QuickKind.DesktopFile => Documents.Contains(Path.GetExtension(path)) &&
                    DesktopRoots().Any(root => Within(root,path,true)) && SafePath(path,false),
                QuickKind.DesktopFolder => DesktopRoots().Any(root => Within(root,path,true)) && SafePath(path,true),
                _ => false
            };
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { return false; }
    }

    internal static QuickTarget[] Find(bool start,CancellationToken cancel)
        => FindAtRoots(start ? StartRoots() : DesktopRoots(),start,cancel);

    // Explicit roots permit safe disposable fixture testing without scanning a
    // user's personal profile. The production caller supplies only known folders.
    internal static QuickTarget[] FindAtRoots(string[] roots,bool start,CancellationToken cancel)
    {
        var result = new List<QuickTarget>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var queue = new Queue<(string Path,int Depth)>();
        foreach(string root in roots)
            if (!string.IsNullOrWhiteSpace(root) && SafePath(root,true)) queue.Enqueue((root,0));
        // Start-menu folder hierarchy is bounded to three nested levels.
        // Desktop scans exactly one directory level, not Documents or Downloads.
        int budget = Limit;
        while (queue.Count > 0 && budget > 0)
        {
            cancel.ThrowIfCancellationRequested();
            var (folder,depth) = queue.Dequeue();
            try
            {
                if (!SafePath(folder,true)) continue;
                foreach(string entry in Directory.EnumerateFileSystemEntries(folder))
                {
                    cancel.ThrowIfCancellationRequested();
                    if (--budget < 0) break;
                    try
                    {
                        string path = Path.GetFullPath(entry);
                        if (!seen.Add(path) || !Local(path)) continue;
                        var attrs = File.GetAttributes(path);
                        if (!SafeAttributes(attrs)) continue;
                        bool directory = attrs.HasFlag(FileAttributes.Directory);
                        if (start && directory)
                        {
                            if (depth < 3) queue.Enqueue((path,depth+1));
                            continue;
                        }
                        QuickKind kind;
                        if (start)
                        {
                            if (!Path.GetExtension(path).Equals(".lnk",StringComparison.OrdinalIgnoreCase) || !IsShellLink(path)) continue;
                            kind = QuickKind.StartShortcut;
                        }
                        else
                        {
                            if (!directory && !Documents.Contains(Path.GetExtension(path))) continue;
                            kind = directory ? QuickKind.DesktopFolder : QuickKind.DesktopFile;
                        }
                        string name = start ? Path.GetFileNameWithoutExtension(path) : Path.GetFileName(path);
                        if (name.Length == 0 || name.Any(char.IsControl)) continue;
                        result.Add(new("local." + path,name,name,start ? "app application program تطبيق برنامج" : directory ? "folder مجلد" : "file document ملف مستند",kind,Value:path));
                    }
                    catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { }
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { }
        }
        return result.ToArray();
    }
}
