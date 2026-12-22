using Windows.Storage.FileProperties;
using Windows.Graphics.Imaging;
namespace Ouzen;

internal sealed partial class MainWindow
{
    static readonly string[] Extensions = [".jpeg", ".jpg", ".bmp", ".webp", ".png", ".gif", ".mp4", ".webm", ".mkv"];
    int offset;
    string wallKey = "*";
    Obj wallOptions = new();
    string optionsId = "";
    string TypeName(string t) => t switch { "image" => L("Image", "صورة"), "video" => L("Video", "فيديو"), _ => "GIF" };
    async Task Seed()
    {
        if (db.Load("system").ContainsKey("seeded"))
            return;
        var list = Directory.EnumerateFiles(Path.Combine(Library.Assets, "Wallpapers")).OrderByDescending(x => x.EndsWith(".png")).ToList();
        string stock = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Web", "Wallpaper");
        if (Directory.Exists(stock))
        {
            try
            {
                list.AddRange(Directory.EnumerateFiles(stock, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }).Where(x => Wall.Kind(x) == "image").Take(12));
            }
            catch (IOException) { }
        }
        await AddFiles(list, false);
        if (closed)
            return;
        db.Save("system", "seeded", new Obj { { "v", 1 } });
    }
    async Task<Wall> ReadWall(string path)
    {
        if (path.StartsWith(@"\\") || Wall.Kind(path) == "")
            throw new InvalidDataException(L("Select a supported local file.", "اختر ملف وسائط محليًا مدعومًا."));
        var file = await StorageFile.GetFileFromPathAsync(path);
        string type = Wall.Kind(path);
        uint w = 0, h = 0;
        string cover = "";
        try
        {
            if (type == "video")
            {
                var props = await file.Properties.GetVideoPropertiesAsync();
                w = props.Width;
                h = props.Height;
            }
            else
            {
                var props = await file.Properties.GetImagePropertiesAsync();
                w = props.Width;
                h = props.Height;
            }
            using var thumb = await file.GetThumbnailAsync(type == "video" ? ThumbnailMode.VideosView : ThumbnailMode.PicturesView, 520, ThumbnailOptions.UseCurrentScale);
            if (thumb != null && thumb.Type == ThumbnailType.Image)
            {
                Directory.CreateDirectory(Library.Cache);
                cover = Path.Combine(Library.Cache, Access.Id() + ".jpg");
                await using var f = File.Create(cover);
                await thumb.AsStreamForRead().CopyToAsync(f);
            }
        }
        catch (Exception e) when (e is IOException or COMException or ArgumentException) { cover = ""; }
        if (cover == "" && type != "video")
            cover = path;
        return new(path, Path.GetFileNameWithoutExtension(path), type, w > 0 && h > 0 ? $"{w} × {h}" : "", cover, false, 0, "");
    }
    async Task AddFiles(IEnumerable<string> incoming, bool show = true, bool rebuild = false)
    {
        int skipped = 0, added = 0;
        var existing = new HashSet<string>(vm.Walls.Select(w => w.Path), StringComparer.OrdinalIgnoreCase);
        Wall? first = null;
        foreach (var path in incoming.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (closed)
                return;
            if (!rebuild && existing.Contains(path))
                continue;
            try
            {
                var wall = await ReadWall(path);
                if (closed)
                    return;
                db.Add(wall);
                first ??= wall;
                added++;
            }
            catch (Exception e) when (e is not OutOfMemoryException) { skipped++; }
            if (added % 15 == 0)
                await Task.Yield();
        }
        if (show && !closed)
        {
            vm.Selected = first ?? vm.Selected;
            vm.Query = "";
            search.Text = "";
            vm.Filter = "all";
            offset = 0;
            vm.Page = "walls";
            Draw();
            Warn(L($"Added {added} · Skipped {skipped}. Originals kept in place.", $"تمت إضافة {added} وتخطي {skipped}. الملفات الأصلية بقيت في مواقعها."), skipped == 0);
        }
    }
    async Task ImportFolder()
    {
        var dir = await Folder();
        if (dir == null)
            return;
        await AddFiles(await Task.Run(() => Scan(dir.Path)));
    }
    static string[] Scan(string dir) => Directory.EnumerateFiles(dir, "*", new EnumerationOptions { IgnoreInaccessible = true, RecurseSubdirectories = true, AttributesToSkip = System.IO.FileAttributes.ReparsePoint | System.IO.FileAttributes.System | System.IO.FileAttributes.Hidden }).Where(x => Wall.Kind(x) != "").ToArray();
    async Task OnDrop(IReadOnlyList<IStorageItem> files)
    {
        if (vm.Page is "dock" or "groups")
        {
            await AddLinks(files.Select(f => f.Path));
            return;
        }
        List<string> paths = [];
        foreach (var f in files)
            if (f.IsOfType(StorageItemTypes.Folder))
                paths.AddRange(await Task.Run(() => Scan(f.Path)));
            else
                paths.Add(f.Path);
        await AddFiles(paths);
    }
    void WallPage()
    {
        var list = vm.Filtered().ToList();
        var add = Btn(L("Add wallpaper", "إضافة خلفية"), async () => await AddFiles((await Pick(true, Extensions)).Select(x => x.Path)), true, "\uE710");
        var actions = Row();
        actions.Children.Add(add);
        actions.Children.Add(IconBtn("\uED25", L("Import folder", "استيراد مجلد"), () => Run(ImportFolder)));
        actions.Children.Add(IconBtn(vm.ListMode ? "\uE80A" : "\uEA37", L("Grid / list", "شبكة أو قائمة"), () => { vm.ListMode = !vm.ListMode; Draw(); }));
        actions.Children.Add(IconBtn("\uE8CB", L("Sort", "ترتيب"), () => Run(async () =>
        {
            var p = Stack();
            var sort = Select(p, L("Sort", "ترتيب"), [L("Recent", "الأحدث"), "A → Z", "Z → A", L("Type", "النوع")], Array.IndexOf(new[] { "recent", "az", "za", "type" }, vm.Sort));
            if (await Dialog(L("Sort wallpapers", "ترتيب الخلفيات"), p, L("Apply", "تطبيق")))
            {
                vm.Sort = new[] { "recent", "az", "za", "type" }[sort.SelectedIndex];
                offset = 0;
                Draw();
            }
        })));
        var title = Row(10);
        title.Children.Add(Glyph("\uEB9F", 21));
        title.Children.Add(Txt(L("Library", "المكتبة"), 18, true));
        title.Children.Add(Txt(list.Count.ToString(), 13, false, muted));
        heading.Children.Add(Pair(title, actions));
        var filters = new List<UIElement>();
        foreach (var (id, name) in new[] { ("all", L("All", "الكل")), ("live", L("Live", "متحركة")), ("image", L("Static", "ثابتة")), ("video", L("Video", "فيديو")), ("gif", "GIF"), ("favorites", L("Favorites", "المفضلة")) })
            filters.Add(Act(name, () => { vm.Filter = id; offset = 0; Draw(); }, id == vm.Filter, id == "favorites" ? "\uE734" : null));
        heading.Children.Add(Strip(filters.ToArray()));
        if (list.Count == 0)
        {
            items.Children.Add(Box(Hint(L("Drop images, GIFs, MP4, WebM or MKV here, or change the current filter.", "اسحب صورًا أو ملفات GIF أو MP4 أو WebM أو MKV إلى هنا، أو غيّر الفلتر.")), 28));
            return;
        }
        vm.Selected = list.FirstOrDefault(w => w.Path == vm.Selected?.Path) ?? list[0];
        Inspector(vm.Selected);
        int cols = vm.ListMode ? 1 : Math.Clamp((int)(WidthAvailable / 212), 1, 5);
        int batch = cols * (vm.ListMode ? 14 : 6);
        if (offset >= list.Count)
            offset = 0;
        int current = list.IndexOf(vm.Selected);
        if (current < offset || current >= offset + batch)
            offset = current / batch * batch;
        double height = Math.Clamp((WidthAvailable / cols - 12) * .66, 132, 230);
        items.Children.Add(Across(list.Skip(offset).Take(batch).Select(w => Card(w, height)), cols));
        if (list.Count > batch)
        {
            var pager = Row();
            void Move(int n)
            {
                offset = n;
                vm.Selected = list[n];
                scroll.ChangeView(null, 0, null, true);
                Draw();
            }
            if (offset > 0)
                pager.Children.Add(Act(L("Previous", "السابق"), () => Move(Math.Max(0, offset - batch))));
            pager.Children.Add(Txt($"{offset + 1} – {Math.Min(offset + batch, list.Count)} / {list.Count}"));
            if (offset + batch < list.Count)
                pager.Children.Add(Act(L("Next", "التالي"), () => Move(offset + batch)));
            items.Children.Add(pager);
        }
    }
    FrameworkElement Card(Wall w, double h)
    {
        bool selected = w.Path == vm.Selected?.Path;
        bool active = S.O("walls").Any(k => k.Value is Obj obj && obj.S("source", obj.S("path")) == w.Path);
        var bg = new Grid { Background = Brush("#111623"), Height = vm.ListMode ? 78 : h, CornerRadius = new CornerRadius(9) };
        var thumb = Picture(w.Cover, bg.Height, vm.ListMode ? 135 : double.NaN);
        thumb.HorizontalAlignment = vm.ListMode ? HorizontalAlignment.Left : HorizontalAlignment.Stretch;
        if (thumb.Source == null)
            bg.Children.Add(Glyph("\uE714", 26));
        else
            bg.Children.Add(thumb);
        var text = Stack(3);
        text.Children.Add(Txt(w.Name, 14, true, "#FFFFFF"));
        text.Children.Add(Txt((w.Star ? "★  " : "") + TypeName(w.Type) + (w.Resolution == "" ? "" : "  ·  " + w.Resolution), 11, false, "#DAE0EC"));
        var menu = IconBtn("\uE712", L("Wallpaper options", "خيارات الخلفية"), () => { });
        menu.Foreground = Brush("#FFFFFF");
        menu.Flyout = WallMenu(w);
        var shade = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(0, 1) };
        shade.GradientStops.Add(new()
        {
            Color = Colour("#0C111C", 0),
            Offset = 0
        });
        shade.GradientStops.Add(new()
        {
            Color = Colour("#0C111C", 225),
            Offset = .84
        });
        var band = new Border { Child = Pair(text, menu), VerticalAlignment = VerticalAlignment.Bottom, Padding = new Thickness(vm.ListMode ? 148 : 12, 25, 4, 10), Background = vm.ListMode ? Brush("#151C28", 150) : shade };
        bg.Children.Add(band);
        if (active)
        {
            var check = Glyph("\uE73E", 14);
            check.Foreground = Brush("#FFFFFF");
            bg.Children.Add(new Border { Background = Brush(accent), CornerRadius = new(14), Child = check, Width = 28, Height = 28, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new(9) });
        }
        var frame = new Border { BorderBrush = Brush(selected ? accent : border), BorderThickness = new Thickness(selected ? 3 : 1), Child = bg, CornerRadius = new CornerRadius(11) };
        bg.Tapped += (_, e) => { if (vm.Page == "home") { vm.Selected = w; vm.Navigate("walls"); } else if (!selected) { vm.Selected = w; Draw(); } e.Handled = true; };
        frame.ContextFlyout = WallMenu(w);
        Tip(frame, w.Name);
        return frame;
    }
    MenuFlyout WallMenu(Wall w)
    {
        var menu = new MenuFlyout();
        void ActionItem(string label, Func<Task> act)
        {
            var mi = new MenuFlyoutItem { Text = label };
            mi.Click += (_, _) => Run(act);
            menu.Items.Add(mi);
        }
        ActionItem(w.Star ? L("Remove favorite", "إزالة من المفضلة") : L("Add favorite", "إضافة للمفضلة"), () => { db.Exec("UPDATE media SET star=1-star WHERE path=$p0", w.Path); Draw(); return Task.CompletedTask; });
        ActionItem(L("Rename / category", "تغيير الاسم والفئة"), async () =>
        {
            var p = Stack();
            var n = Field(p, L("Name", "الاسم"), w.Name);
            var c = Field(p, L("Category", "الفئة"), w.Category);
            if (await Dialog(L("Wallpaper details", "بيانات الخلفية"), p, L("Save", "حفظ")) && n.Text.Trim().Length > 0)
            {
                db.Exec("UPDATE media SET name=$p0,category=$p1 WHERE path=$p2", n.Text.Trim(), c.Text.Trim(), w.Path);
                Draw();
            }
        });
        ActionItem(L("Add to slideshow", "إضافة لعرض الشرائح"), async () => { var arr = S.A("playlist"); if (!arr.Any(v => v?.ToString() == w.Path)) arr.Add(w.Path); await Save(); });
        ActionItem(L("Open containing folder", "فتح موقع الملف"), () => { Open(Path.GetDirectoryName(w.Path)!); return Task.CompletedTask; });
        ActionItem(L("Remove from library", "إزالة من المكتبة"), async () =>
        {
            if (await Confirm(L("Remove this item from the library and slideshow? The original file stays on disk.", "إزالة العنصر من المكتبة وعرض الشرائح مع الاحتفاظ بالملف الأصلي؟")))
            {
                var arr = S.A("playlist");
                for (int i = arr.Count - 1; i >= 0; i--)
                    if (arr[i]?.ToString() == w.Path)
                        arr.RemoveAt(i);
                await Save(null, false);
                db.Exec("DELETE FROM media WHERE path=$p0", w.Path);
                vm.Selected = null;
                Draw();
            }
        });
        return menu;
    }
    string[] DisplayNames(bool all) => vm.Displays.OfType<Obj>().Select((x, i) => $"{i + 1}   ·   {x.I("width")} × {x.I("height")}" + (x.B("primary") ? L("   Main", "   الأساسية") : "")).Prepend(all ? L("All displays", "كل الشاشات") : L("Primary display", "الشاشة الأساسية")).ToArray();
    string[] DisplayKeys(bool all) => vm.Displays.OfType<Obj>().Select(x => x.S("id")).Prepend(all ? "*" : "").ToArray();
    void Inspector(Wall w)
    {
        inspector.Visibility = Visibility.Visible;
        var p = details;
        var keys = DisplayKeys(true);
        if (!keys.Contains(wallKey))
            wallKey = "*";
        if (optionsId != w.Path + wallKey)
        {
            optionsId = w.Path + wallKey;
            wallOptions = S.O("walls").O(wallKey).Copy();
            wallOptions["path"] = w.Path;
            wallOptions["source"] = w.Path;
            if (w.Type != "image" && wallOptions.S("mode") == "tile")
                wallOptions["mode"] = "fill";
            if (wallKey != "*" && wallOptions.S("mode") == "span")
                wallOptions["mode"] = "fill";
        }
        var o = wallOptions;
        p.Children.Add(Round(Picture(w.Cover, 144)));
        ButtonFull(p, L("Preview", "معاينة"), () => Preview(w), false, "\uE768");
        p.Children.Add(Pair(Txt(w.Name, 16, true), IconBtn(w.Star ? "\uE735" : "\uE734", L("Favorite", "المفضلة"), () => { db.Exec("UPDATE media SET star=1-star WHERE path=$p0", w.Path); Draw(); })));
        p.Children.Add(Hint(TypeName(w.Type) + "   ·   " + w.Resolution + "   " + w.Category));
        ButtonFull(p, L("Set as wallpaper", "تعيين كخلفية"), async () =>
        {
            if (!File.Exists(w.Path))
                throw new FileNotFoundException(L("File no longer exists.", "الملف لم يعد موجودًا."));
            var changed = S.Copy();
            if (wallKey == "*")
                changed["walls"] = new Obj();
            var walls = changed.O("walls");
            if (!changed.ContainsKey("walls"))
                changed["walls"] = walls;
            if (wallKey != "*" && walls.O("*").S("mode") == "span")
                walls.Remove("*");
            var options = o.Copy();
            if (Path.GetExtension(w.Path).Equals(".webp", StringComparison.OrdinalIgnoreCase))
                options["path"] = await ConvertWebp(w.Path);
            walls[wallKey] = options;
            await Save(changed, false);
            db.Exec("UPDATE media SET used=$p0 WHERE path=$p1", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), w.Path);
            Draw();
        }, true, "\uE7F4");
        Line(p);
        p.Children.Add(Txt(L("Wallpaper properties", "خصائص الخلفية"), 14, true));
        Select(p, L("Display", "الشاشة"), DisplayNames(true), Array.IndexOf(keys, wallKey), i => { wallKey = keys[i]; Draw(); });
        var modes = new List<string> { "fill", "fit", "stretch", "center" };
        if (w.Type == "image")
            modes.Add("tile");
        if (wallKey == "*")
            modes.Add("span");
        string[] translated = Ar ? ["ملء", "احتواء", "تمديد", "توسيط", "تجانب", "امتداد"] : ["Fill", "Fit", "Stretch", "Center", "Tile", "Span"];
        Choice(p, L("Display mode", "وضع العرض"), o, "mode", modes.ToArray(), modes.Select(m => translated[Array.IndexOf(new[] { "fill", "fit", "stretch", "center", "tile", "span" }, m)]).ToArray());
        if (w.Type != "image")
        {
            Bool(p, L("Loop", "تكرار"), o, "loop", true);
            if (w.Type == "video")
                Choice(p, L("React to", "التفاعل مع"), o, "reaction", ["none", "mouse", "audio"], Ar ? ["بدون", "حركة المؤشر", "مستوى صوت الجهاز"] : ["None", "Mouse position", "Audio output level"]);
            if (w.Type == "video")
            {
                Bool(p, L("Mute audio", "كتم الصوت"), o, "mute", true);
                Num(p, L("Volume %", "مستوى الصوت %"), o, "volume", 30, 0, 100);
            }
            Num(p, L("Speed %", "سرعة التشغيل %"), o, "speed", 100, 25, 200);
            int[] fps = [15, 24, 30, 60];
            Select(p, "FPS", fps.Select(x => x.ToString()).ToArray(), Array.IndexOf(fps, o.I("fps", 30)), i => o["fps"] = fps[i]);
        }
        Line(p);
        p.Children.Add(Txt(L("General", "عام"), 14, true));
        foreach (var (key, en, ar) in new[] { ("pauseFull", "Pause in full screen", "إيقاف عند ملء الشاشة"), ("pauseBattery", "Pause on battery", "إيقاف على البطارية") })
        {
            Toggle(p, L(en, ar), S.B(key, true), v => Run(async () => { S[key] = v; await Save(); }));
        }
        ButtonFull(p, L($"Slideshow ({S.A("playlist").Count})", $"عرض الشرائح ({S.A("playlist").Count})"), Slideshow);
        ButtonFull(p, L("Manage theme packages", "إدارة حزم الثيمات"), () => { vm.Navigate("themes"); return Task.CompletedTask; });
    }
    async Task<string> ConvertWebp(string path)
    {
        var dir = Path.Combine(Library.Root, "Converted");
        Directory.CreateDirectory(dir);
        var dest = Path.Combine(dir, Access.Id() + ".png");
        using var input = await (await StorageFile.GetFileFromPathAsync(path)).OpenReadAsync();
        var decoder = await BitmapDecoder.CreateAsync(input);
        if ((long)decoder.PixelWidth * decoder.PixelHeight > 70000000)
            throw new IOException("Image too large");
        using var bitmap = await decoder.GetSoftwareBitmapAsync();
        using var output = File.Create(dest).AsRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, output);
        encoder.SetSoftwareBitmap(bitmap);
        await encoder.FlushAsync();
        return dest;
    }
    async Task Slideshow()
    {
        var p = Stack();
        var data = S.Copy();
        var list = data.A("playlist");
        Num(p, L("Minutes between changes · 0 disables", "الفاصل بالدقائق، 0 للإيقاف"), data, "interval", 0, 0, 10080);
        Bool(p, L("Change at Windows sign-in", "تغيير عند تسجيل الدخول"), data, "changeStartup");
        var chosen = new Dictionary<string, CheckBox>();
        foreach (var w in vm.Walls)
        {
            var check = new CheckBox { Content = w.Name, IsChecked = list.Any(v => v?.ToString() == w.Path) };
            p.Children.Add(check);
            chosen[w.Path] = check;
        }
        if (await Dialog(L("Slideshow", "عرض الشرائح"), p, L("Save", "حفظ")))
        {
            list.Clear();
            foreach (var pair in chosen)
                if (pair.Value.IsChecked == true)
                    list.Add(pair.Key);
            if (list.Count == 0)
                data["interval"] = 0;
            await Save(data);
        }
    }
}
