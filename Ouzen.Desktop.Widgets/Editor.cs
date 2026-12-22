namespace Ouzen;

internal sealed partial class MainWindow
{
    readonly Stack<Obj> undo = new(), redo = new();
    string selectedId = "";
    string Kind => vm.Page == "dock" ? "docks" : vm.Page;
    static readonly (string id, string en, string ar, string glyph)[] Widgets = [
    ("clock","Digital clock","ساعة رقمية","\uE823"),("analog","Analog clock","ساعة عقارب","\uE121"),("date","Date","التاريخ","\uE787"),("calendar","Calendar","التقويم","\uE8BF"),
 ("weather","Weather","الطقس","\uE706"),("cpu","CPU usage","المعالج","\uE950"),("gpu","GPU usage","معالج الرسوميات","\uE7F4"),("ram","Memory","الذاكرة","\uE964"),
 ("storage","Storage","التخزين","\uEDA2"),("network","Network speed","سرعة الشبكة","\uE968"),("battery","Battery","البطارية","\uE850"),
 ("temperature","Temperature","الحرارة","\uE9CA"),("fps","FPS","إطارات الألعاب","\uE7FC"),("music","Music player","مشغل موسيقى","\uE8D6"),("media","Media controls","التحكم بالوسائط","\uE768"),
 ("notes","Notes","ملاحظات","\uE70B"),("todo","To-do list","المهام","\uE9D5"),("countdown","Countdown","عدّ تنازلي","\uE823"),("pomodoro","Pomodoro","مؤقت التركيز","\uE91E"),
 ("stopwatch","Stopwatch","ساعة إيقاف","\uE916"),("launcher","Quick launcher","اختصار سريع","\uE8A7"),("photo","Photo frame","إطار صورة","\uEB9F"),
 ("uptime","Uptime","وقت تشغيل النظام","\uE7E8"),("volume","Volume","الصوت","\uE767"),("clipboard","Clipboard preview","معاينة الحافظة","\uE77F"),
 ("recycle","Recycle Bin","سلة المحذوفات","\uE74D"),("disk","Disk I/O","قراءة وكتابة القرص","\uE958"),("text","Custom text","نص مخصص","\uE8D2"),
 ("world","World clock","ساعة عالمية","\uE774"),("actions","System actions","قفل وإعدادات وملفات","\uE713")];
    static readonly string[] DockStyles = ["modern", "macOS", "minimal", "floating", "transparent", "glass", "compact", "rounded", "classic", "borderless"];
    static readonly string[] Styles = ["minimal", "classic", "modern", "transparent", "glass", "compact", "outline", "solid"];
    static readonly string[] Swatches = ["#222630", "#080808", "#F8F8F8", "#132943", "#131822", "#526879", "#252932", "#25121D", "#EAF1FB", "#342042"];
    Obj? CurrentPanel() => S.A(Kind).OfType<Obj>().FirstOrDefault(x => x.S("id") == selectedId);
    async Task Mutate(Action<Arr> change)
    {
        var fresh = S.Copy();
        var previous = S.Copy();
        change(fresh.A(Kind));
        await Save(fresh, false);
        undo.Push(previous);
        redo.Clear();
        Draw();
    }
    async Task Step(Stack<Obj> from, Stack<Obj> to)
    {
        if (from.Count == 0)
            return;
        var previous = S.Copy();
        await Save(from.Peek(), false);
        from.Pop();
        to.Push(previous);
        Draw();
    }
    async Task CreatePanel(string type, string name)
    {
        int n = S.A(Kind).Count;
        var v = new Obj{{"id",Access.Id()},{"type",type},{"name",name},{"enabled",true},{"x",32+n%4*32},{"y",40+n%6*50},
   {"size",type switch{"calendar"=>15,"clock"=>36,"notes" or "todo" or "storage" or "clipboard" or "weather"=>15,_=>21}},
   {"width",type=="calendar"?280:292},{"height",type switch{"calendar"=>236,"notes" or "todo" or "group" or "photo" or "analog"=>246,_=>120}},{"items",new Arr()}};
        if (type == "clipboard" && !await Confirm(L("Show the first 160 characters of your clipboard on the desktop? Anyone looking at the screen can see it.", "عرض أول 160 حرفًا من الحافظة على سطح المكتب؟ قد يراها أي شخص ينظر للشاشة.")))
            return;
        if (type is "photo" or "music" or "launcher")
        {
            string[] ext = type == "photo" ? [".jpg", ".jpeg", ".bmp", ".png", ".webp"] : type == "music" ? [".mp3", ".wav"] : ["*"];
            var file = (await Pick(false, ext)).FirstOrDefault();
            if (file == null)
                return;
            v["file"] = file.Path;
        }
        if (type == "countdown")
            v["until"] = DateTimeOffset.Now.AddHours(1).ToUnixTimeSeconds().ToString();
        if (type == "weather" && !await Weather(v))
            return;
        if (type is "text" or "notes" or "todo")
        {
            var p = Stack();
            var t = Field(p, L("Text · one task per line", "النص، كل مهمة في سطر"), "", true);
            if (!await Dialog(name, p, L("Create", "إنشاء")))
                return;
            v["text"] = t.Text;
        }
        if (type == "dock")
        {
            v.A("items").Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"));
            v["style"] = "modern";
            v["edge"] = 10 + Math.Min(3, n) * 70;
        }
        if (type == "group")
        {
            var title = await Prompt(L("Group name", "اسم المجموعة"));
            if (title == null)
                return;
            v["name"] = title;
        }
        selectedId = v.S("id");
        await Mutate(a => a.Add(v));
    }
    async Task<bool> Weather(Obj obj)
    {
        var p = Stack();
        p.Children.Add(Hint(L("Fetch a snapshot from Open-Meteo. Only the coordinates you enter go to this provider. The snapshot stays local until you refresh.", "جلب قراءة من Open-Meteo باستخدام الإحداثيات التي تدخلها. تبقى القراءة محلية حتى تطلب تحديثها.")));
        var lat = Field(p, L("Latitude", "خط العرض"), obj.S("lat"));
        var lon = Field(p, L("Longitude", "خط الطول"), obj.S("lon"));
        if (!await Dialog(L("Weather", "الطقس"), p, L("Fetch", "جلب")))
            return false;
        double Parse(string s, int limit)
        {
            if (!double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) || !double.IsFinite(n) || Math.Abs(n) > limit)
                throw new InvalidDataException("Coordinates");
            return n;
        }
        var a = Parse(lat.Text, 90);
        var b = Parse(lon.Text, 180);
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };
        var url = FormattableString.Invariant($"https://api.open-meteo.com/v1/forecast?latitude={a:F3}&longitude={b:F3}&current=temperature_2m");
        var data = Node.Parse(await http.GetStringAsync(url))!;
        obj["text"] = $"{data["current"]!["temperature_2m"]} °C   ·   {DateTime.Now:g}\nOpen-Meteo";
        obj["lat"] = lat.Text;
        obj["lon"] = lon.Text;
        return true;
    }
    void Panels()
    {
        bool widgets = Kind == "widgets", dock = Kind == "docks";
        var array = S.A(Kind);
        var active = CurrentPanel() ?? array.OfType<Obj>().FirstOrDefault();
        if (active != null)
            selectedId = active.S("id");
        var a = Btn(L("Undo", "تراجع"), () => Step(undo, redo), false, "\uE7A7");
        a.IsEnabled = undo.Count > 0;
        var b = Btn(L("Redo", "إعادة"), () => Step(redo, undo), false, "\uE7A6");
        b.IsEnabled = redo.Count > 0;
        var bar = new List<UIElement> { a, b };
        if (!widgets)
            bar.Insert(0, Btn(dock ? L("Add dock", "إضافة شريط") : L("New group", "مجموعة جديدة"), () => CreatePanel(dock ? "dock" : "group", dock ? L("Dock", "شريط التطبيقات") : L("Group", "مجموعة")), true, "\uE710"));
        heading.Children.Add(Strip(bar.ToArray()));
        if (active != null)
            EditPanel(active, dock, widgets);
        var current = Section(L("On your desktop", "على سطح المكتب"), widgets ? L("Drag an unlocked widget, resize at its lower right, or right-click for options.", "اسحب الويدجت، غيّر حجمه من أسفل اليمين أو انقر بزر الفأرة الأيمن للخيارات.") : L("Drop files here or on the desktop panel. Shortcuts never move the original files.", "اسحب الملفات إلى هنا أو إلى المجموعة. تبقى الملفات في مكانها."));
        if (array.Count == 0)
            current.Children.Add(Hint(L("No items yet.", "لا توجد عناصر بعد.")));
        foreach (var obj in array.OfType<Obj>())
        {
            var v = obj;
            string id = v.S("id");
            var name = Act(v.S("name"), () => { selectedId = id; Draw(); }, id == selectedId);
            name.HorizontalAlignment = HorizontalAlignment.Stretch;
            name.HorizontalContentAlignment = HorizontalAlignment.Left;
            var switches = Row();
            var show = new ToggleSwitch { IsOn = v.B("enabled", true), OnContent = "", OffContent = "", MinWidth = 0, Width = 48 };
            show.Toggled += (_, _) => Run(() => Mutate(arr => arr[array.IndexOf(v)]!["enabled"] = show.IsOn));
            switches.Children.Add(show);
            switches.Children.Add(IconBtn("\uE8C8", L("Duplicate", "نسخ"), () => Run(async () => { var copy = v.Copy(); selectedId = Access.Id(); copy["id"] = selectedId; copy["x"] = v.I("x") + 28; copy["y"] = v.I("y") + 28; copy["edge"] = v.I("edge", 10) + 64; await Mutate(arr => arr.Add(copy)); })));
            switches.Children.Add(IconBtn("\uE74D", L("Remove", "إزالة"), () => Run(async () => { if (await Confirm(L("Remove this desktop item? Original files are preserved.", "إزالة هذا العنصر؟ ستبقى ملفاتك الأصلية محفوظة."))) await Mutate(arr => arr.RemoveAt(array.IndexOf(v))); })));
            current.Children.Add(Pair(name, switches));
        }
        if (widgets)
        {
            var lib = Section(L("Widget library", "مكتبة الويدجت"));
            string[] categories = Ar ? ["الكل", "الوقت", "النظام", "الوسائط", "الإنتاجية", "الأدوات", "التخصيص"] : ["All", "Time", "System", "Media", "Productivity", "Tools", "Personal"];
            int Category(string t) => t switch
            {
                "clock" or "analog" or "date" or "world" or "calendar" => 1,
                "cpu" or "gpu" or "ram" or "storage" or "network" or "battery" or "temperature" or "fps" or "disk" or "uptime" => 2,
                "media" or "volume" or "music" => 3,
                "notes" or "todo" or "pomodoro" or "stopwatch" or "countdown" => 4,
                "text" or "photo" => 6,
                _ => 5
            };
            int.TryParse(tab, out int which);
            Select(lib, "", categories, which, i => { tab = i.ToString(); Draw(); });
            var cards = new List<UIElement>();
            foreach (var (id, en, ar, glyph) in Widgets)
            {
                if ((which != 0 && Category(id) != which) || !(en + " " + ar).Contains(vm.Query, StringComparison.CurrentCultureIgnoreCase))
                    continue;
                var caption = L(en, ar);
                var btn = Btn(caption, () => CreatePanel(id, caption), false, glyph);
                btn.HorizontalAlignment = HorizontalAlignment.Stretch;
                btn.HorizontalContentAlignment = HorizontalAlignment.Left;
                if (id is "temperature" or "fps")
                {
                    btn.IsEnabled = false;
                    Tip(btn, L("No supported source", "لا يوجد مصدر مدعوم"));
                }
                cards.Add(btn);
            }
            lib.Children.Add(Across(cards, Math.Clamp((int)(WidthAvailable / 215), 1, 3)));
            lib.Children.Add(Hint(L("Temperature and game FPS require a provider. Both are unavailable in this build.", "قراءات الحرارة وإطارات الألعاب تحتاج مصدرًا مدعومًا وهما غير متاحتين في هذا البناء.")));
        }
        else
        {
            if (active != null)
                Links(active, dock);
            if (!dock)
                Layouts();
        }
    }
    void EditPanel(Obj v, bool dock, bool widget)
    {
        var p = Inspect(L("Properties", "الخصائص"));
        var o = v.Copy();
        int i = S.A(Kind).IndexOf(v);
        string type = o.S("type");
        ButtonFull(p, L("Apply changes", "تطبيق التغييرات"), () => Mutate(arr => arr[i] = o.Copy()), true, "\uE73E");
        SetText(p, L("Name", "الاسم"), o, "name");
        Choice(p, L("Display", "الشاشة"), o, "screen", DisplayKeys(false), DisplayNames(false));
        var profiles = ProfileList();
        Choice(p, L("Visible in", "يظهر في"), o, "profile", profiles.ids.Prepend("").ToArray(), profiles.labels.Prepend(L("All profiles", "جميع الأوضاع")).ToArray());
        if (dock)
        {
            Choice(p, L("Position", "الموقع"), o, "side", ["bottom", "top", "left", "right"], Ar ? ["أسفل", "أعلى", "يسار", "يمين"] : ["Bottom", "Top", "Left", "Right"]);
            Num(p, L("Icon size", "حجم الأيقونات"), o, "icon", 38, 16, 128);
            Num(p, L("Icon spacing", "المسافات"), o, "spacing", 14, 4, 48);
            Num(p, L("From edge", "البعد عن الحافة"), o, "edge", 10, 0, 300);
            Bool(p, L("Auto-hide", "إخفاء تلقائي"), o, "autohide");
            Bool(p, L("Show running apps", "عرض التطبيقات المفتوحة"), o, "running");
            Bool(p, L("Running indicator", "تمييز التطبيقات النشطة"), o, "indicator", true);
            Bool(p, L("Zoom on hover", "تكبير عند المرور"), o, "zoom", true);
            Bool(p, L("Labels · horizontal", "الأسماء عند العرض الأفقي"), o, "labels");
        }
        else
        {
            if (type is "notes" or "todo" or "text")
                SetText(p, L("Content", "المحتوى"), o, "text", "", true);
            if (type == "pomodoro")
                Num(p, L("Minutes", "الدقائق"), o, "minutes", 25, 1, 180);
            if (type == "countdown")
            {
                var target = DateTimeOffset.FromUnixTimeSeconds(long.TryParse(o.S("until"), out long t) ? t : 0).ToLocalTime();
                var pick = new CalendarDatePicker { Date = target };
                var time = new TimePicker { Time = target.TimeOfDay, ClockIdentifier = "24HourClock" };
                p.Children.Add(pick);
                p.Children.Add(time);
                void Update()
                {
                    if (pick.Date != null)
                        o["until"] = new DateTimeOffset(pick.Date.Value.Date + time.Time).ToUnixTimeSeconds().ToString();
                }
                pick.DateChanged += (_, _) => Update();
                time.TimeChanged += (_, _) => Update();
            }
            if (type == "world")
                Num(p, L("UTC offset in minutes", "فرق التوقيت بالدقائق"), o, "offset", 0, -720, 840);
            if (type == "weather")
                ButtonFull(p, L("Refresh weather", "تحديث الطقس"), async () => { if (await Weather(o)) await Mutate(arr => arr[i] = o.Copy()); });
            if (type is "clock" or "world")
                Bool(p, L("Show seconds", "عرض الثواني"), o, "seconds", true);
            if (type is "pomodoro" or "stopwatch")
                p.Children.Add(Hint(L("Click the timer to start or pause. Right-click to reset.", "انقر للتشغيل أو الإيقاف، وانقر بالزر الأيمن للتصفير.")));
            if (widget)
                Bool(p, L("Show title", "عرض العنوان"), o, "title", true);
            else
                Bool(p, L("Collapse", "طي المحتويات"), o, "collapsed");
            Bool(p, L("Lock position", "تثبيت الموقع"), o, "locked");
            Bool(p, L("Click through", "تمرير النقرات"), o, "through");
            Bool(p, L("Snap to grid", "محاذاة للشبكة"), o, "snap", true);
            Num(p, L("Width", "العرض"), o, "width", 260, 96, 1600);
            Num(p, L("Height", "الارتفاع"), o, "height", 120, 52, 1600);
            Num(p, "X", o, "x", 32, -8192, 32768);
            Num(p, "Y", o, "y", 32, -8192, 32768);
            ButtonFull(p, L("Reset position", "إعادة الموقع"), () => Mutate(arr => { arr[i]!["x"] = 32; arr[i]!["y"] = 40; arr[i]!["screen"] = ""; }));
        }
        Line(p);
        var styles = dock ? DockStyles : Styles;
        Select(p, L("Style", "النمط"), styles, Array.IndexOf(styles, o.S("style", "modern")), j =>
        {
            var style = styles[j];
            o["style"] = style;
            o["radius"] = style switch
            {
                "classic" => 2,
                "rounded" => 45,
                "minimal" => 0,
                "macOS" => 23,
                _ => 14
            };
            o["border"] = style is "glass" or "outline" or "macOS";
            o["shadow"] = style is "floating" or "macOS";
            if (style == "compact")
            {
                o["icon"] = 26;
                o["spacing"] = 6;
                o["pad"] = 6;
                o["size"] = 14;
            }
            if (dock || style == "compact")
                o["bg"] = Swatches[j];
            if (!rendering)
                Run(() => Mutate(arr => arr[i] = o.Copy()));
        });
        Num(p, L("Opacity %", "الشفافية، نسبة الظهور"), o, "opacity", 98, 12, 100);
        Num(p, L("Corner radius", "استدارة الزوايا"), o, "radius", 14, 0, 90);
        SetText(p, L("Background", "لون الخلفية"), o, "bg", "#20242E");
        SetText(p, L("Text color", "لون النص"), o, "fg", "#F4F5F7");
        SetText(p, L("Accent", "لون التمييز"), o, "accent", accent);
        if (widget)
        {
            SetText(p, L("Font", "الخط"), o, "font", "Segoe UI");
            Num(p, L("Font size", "حجم الخط"), o, "size", 20, 9, 136);
        }
        if (!dock)
            Num(p, L("Padding", "الهوامش الداخلية"), o, "pad", 12, 0, 50);
        if (widget || dock)
            Num(p, L("Refresh · seconds", "التحديث بالثواني"), o, "refresh", dock ? 4 : 1, 1, 3600);
        Bool(p, L("Border", "الحدود"), o, "border");
        Bool(p, L("Shadow", "الظل"), o, "shadow");
        ButtonFull(p, L("Save", "حفظ"), () => Mutate(arr => arr[i] = o.Copy()), true);
    }
}
