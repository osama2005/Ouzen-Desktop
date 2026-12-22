using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Path = System.IO.Path;
namespace Ouzen;

internal sealed partial class MainWindow
{
    readonly Dictionary<string, TextBlock> liveCards = new();
    readonly Queue<Obj> recent = new();
    Canvas? plot; string lastWarning = "";
    static string Rate(Obj s, string key)
    {
        if (!double.TryParse(s.S(key), NumberStyles.Float, CultureInfo.InvariantCulture, out double n))
            return "—";
        return n >= 1048576 ? $"{n / 1048576:N1} MB/s" : $"{n / 1024:N1} KB/s";
    }
    async Task Poll()
    {
        if (refreshing || closed || !ready || busy || modal || (minimized && !S.B("history")))
            return;
        refreshing = true;
        try
        {
            if (vm.Page == "walls" && !S.B("history"))
            {
                var data = await Pipe.Ask(new Obj { { "cmd", "status" } });
                if (closed || busy || modal || vm.Page != "walls")
                    return;
                if (data.I("revision") != vm.Revision)
                {
                    var full = await Pipe.Ask(new() { { "cmd", "get" } });
                    if (closed || busy || modal || vm.Page != "walls")
                        return;
                    vm.Accept(full);
                    optionsId = "";
                    Draw();
                }
                if (data.S("warning") != lastWarning)
                {
                    lastWarning = data.S("warning");
                    if (lastWarning != "")
                        Warn(lastWarning);
                }
                return;
            }
            requestedMetrics = true;
            var reply = await Pipe.Ask(new() { { "cmd", "metrics" } });
            if (closed)
                return;
            vm.Active = reply.S("active");
            var m = reply.O("metrics");
            if (reply.I("revision") != vm.Revision && !busy && !modal)
            {
                await vm.Read();
                Draw();
                return;
            }
            recent.Enqueue(m);
            if (recent.Count > 90)
                recent.Dequeue();
            if (S.B("history"))
                db.Sample(m);
            string V(string key, string suffix = "") => m[key] == null || m.S(key) == "-1" ? "—" : m.S(key) + suffix;
            void Set(string key, string val)
            {
                if (liveCards.TryGetValue(key, out var t))
                    t.Text = val;
            }
            foreach (var key in new[] { "cpu", "gpu", "ram", "battery" })
                Set(key, V(key, "%"));
            Set("network", "↓ " + Rate(m, "down") + "   ↑ " + Rate(m, "up"));
            Set("profile", ProfileName(vm.Active));
            Set("engine", V("engineMB", " MB") + "   ·   UI  " + (Process.GetCurrentProcess().WorkingSet64 / 1048576) + " MB");
            Set("processor", V("cpuName") + "\n" + V("cores") + L(" cores  ·  ", " أنوية  ·  ") + V("threads") + L(" logical  ·  ", " منطقية  ·  ") + V("mhz", " MHz"));
            Set("graphics", V("gpuName") + "    ·    VRAM  " + V("vram", " GB"));
            Set("memory", V("used") + " / " + V("total", " GB") + "    ·    " + V("free", " GB ") + L("available", "متاحة"));
            Set("power", m.I("battery", -1) < 0 ? L("No battery detected", "لم يتم اكتشاف بطارية") : V("battery", "%") + "   ·   " + (m.B("charging") ? L("Charging", "قيد الشحن") : m.B("ac") ? L("AC power", "على الشاحن") : L("On battery", "على البطارية")) + (m.I("seconds", -1) > 0 ? "   ·   " + TimeSpan.FromSeconds(m.I("seconds")).ToString(@"hh\:mm") : ""));
            Set("io", "R  " + Rate(m, "read") + "   ·   W  " + Rate(m, "write"));
            Set("drives", string.Join("\n", m.A("drives").OfType<Obj>().Select(d => d.S("drive") + "   " + d.S("free") + " / " + d.S("size") + " GB " + L("free", "متاحة"))));
            string Gig(string k) => long.TryParse(m.S(k), out var n) ? $"{n / 1073741824d:N2} GB" : "—";
            Set("adapter", V("adapter") + "   ·   ↓ " + Gig("rx") + "  ↑ " + Gig("tx"));
            if (plot != null)
                Graph();
        }
        catch (Exception e) { if (!closed) Warn(e.Message); }
        finally { refreshing = false; }
    }
    void Graph()
    {
        if (plot == null)
            return;
        var g = plot;
        g.Children.Clear();
        var width = g.ActualWidth;
        if (width < 10)
            return;
        for (int i = 0; i <= 4; i++)
            g.Children.Add(new Line { X1 = 0, X2 = width, Y1 = 36 * i, Y2 = 36 * i, Stroke = Brush(border), StrokeThickness = 1 });
        var data = S.B("history") ? db.History() : recent.Select(x => (time: 0L, cpu: x["cpu"]?.GetValue<int>(), ram: x["ram"]?.GetValue<int>(), gpu: x["gpu"]?.GetValue<int>())).ToList();
        for (int k = 0; k < 3; k++)
        {
            Polyline? line = null;
            for (int i = 0; i < data.Count; i++)
            {
                var d = data[i];
                int? val = k == 0 ? d.cpu : k == 1 ? d.ram : d.gpu;
                if (val == null)
                {
                    line = null;
                    continue;
                }
                if (line == null)
                {
                    line = new Polyline { Stroke = Brush(new[] { accent, "#36B37E", "#F0B44C" }[k]), StrokeThickness = 2 };
                    g.Children.Add(line);
                }
                line.Points.Add(new Point(i * width / Math.Max(1, data.Count - 1), 144 - val.Value * 1.44));
            }
        }
    }
    TextBlock Live(string key, int size = 20, bool wrap = false)
    {
        var t = Txt("—", size, true, null, wrap);
        liveCards[key] = t;
        return t;
    }
    void Cards()
    {
        var children = new List<UIElement>();
        foreach (var (key, name) in new[] { ("cpu", "CPU"), ("gpu", "GPU"), ("ram", "RAM"), ("battery", L("Battery", "البطارية")) })
        {
            var p = Stack(6);
            p.Children.Add(Txt(name, 13, false, muted));
            p.Children.Add(Live(key, 22));
            children.Add(Box(p));
        }
        items.Children.Add(Across(children, WidthAvailable > 570 ? 4 : 2));
    }
    void Monitor()
    {
        Cards();
        var p = Section(L("Recent samples · 0–100%", "القراءات الأخيرة · 0–100%"));
        var legend = Row(22);
        legend.Children.Add(Txt("CPU", 13, true, accent));
        legend.Children.Add(Txt("RAM", 13, true, "#36B37E"));
        legend.Children.Add(Txt("GPU", 13, true, "#F0B44C"));
        p.Children.Add(legend);
        plot = new Canvas { Height = 146, FlowDirection = FlowDirection.LeftToRight };
        plot.SizeChanged += (_, _) => Graph();
        p.Children.Add(plot);
        Toggle(p, L("Save samples locally for seven days while the UI is open", "حفظ القراءات محليًا لسبعة أيام أثناء فتح الواجهة"), S.B("history"), v => Run(async () => { S["history"] = v; await Save(); }));
        var section = Section(L("Hardware and activity", "العتاد والنشاط"), L("A dash means Windows did not return a value. GPU shows the busiest graphics engine. CPU frequency is nominal.", "الشرطة تعني أن ويندوز لم يوفّر قراءة. يعرض GPU أنشط محرك رسومي وتردد المعالج اسمي."));
        foreach (var (id, en, ar) in new[] { ("processor", "CPU", "المعالج"), ("graphics", "Graphics adapter", "بطاقة الرسوميات"), ("memory", "Memory", "الذاكرة"), ("power", "Power", "الطاقة"), ("network", "Network speed", "سرعة الشبكة"), ("adapter", "Interface totals", "إجمالي الواجهات"), ("drives", "Storage", "الأقراص"), ("io", "Disk I/O", "قراءة وكتابة"), ("engine", "Ouzen memory · Core / UI", "ذاكرة المحرك والواجهة") })
        {
            section.Children.Add(Txt(L(en, ar), 13, false, muted));
            section.Children.Add(Live(id, 14, true));
            Line(section);
        }
        section.Children.Add(Hint(L("CPU/GPU temperatures, GPU clock and game FPS are unavailable without a supported source.", "حرارة المعالج وبطاقة الرسوميات وتردد البطاقة وإطارات الألعاب غير متاحة دون مصدر مدعوم.")));
    }
    void Dashboard()
    {
        var p = Inspect(L("Current profile", "الوضع الحالي"));
        p.Children.Add(Live("profile"));
        QuickProfile(p);
        Line(p);
        p.Children.Add(Txt(L("Network", "الشبكة"), 14, true));
        p.Children.Add(Live("network", 13, true));
        p.Children.Add(Txt(L("Theme", "الثيم"), 14, true));
        p.Children.Add(Hint(S.S("theme", "Ouzen Blue")));
        ButtonFull(p, L("Pause / resume effects", "إيقاف أو استئناف المؤثرات"), async () => { var pause = !S.B("pause"); S["pause"] = pause; S["pauseWidgets"] = pause; await Save(); });
        ButtonFull(p, L("Hide / restore icons", "إخفاء أو استعادة الأيقونات"), async () => { S["hideIcons"] = !S.B("hideIcons"); await Save(); });
        ButtonFull(p, L("Gaming mode", "وضع الألعاب"), async () => { S["profile"] = vm.Active == "gaming" ? "desktop" : "gaming"; S["automatic"] = false; await Save(); });
        var display = vm.Displays.OfType<Obj>().FirstOrDefault(d => d.B("primary"));
        var walls = S.O("walls");
        var w = walls.O(display.S("id"));
        if (w.Count == 0)
            w = walls.O("*");
        string file = w.S("source", w.S("path", display.S("current")));
        var catalogue = vm.Walls;
        var wall = catalogue.FirstOrDefault(x => x.Path == file);
        var preview = new Grid { Height = 252, Background = Brush(surface), CornerRadius = new(11) };
        if (file.Length != 0)
            preview.Children.Add(Picture(wall?.Type == "video" ? wall.Cover : file, 252));
        var info = Stack(5);
        info.VerticalAlignment = VerticalAlignment.Bottom;
        info.Margin = new(14);
        info.HorizontalAlignment = HorizontalAlignment.Left;
        info.Children.Add(Txt(wall?.Name ?? Path.GetFileNameWithoutExtension(file), 16, true, "#FFFFFF"));
        info.Children.Add(Txt($"{S.A("widgets").Count} " + L("widgets", "ويدجت") + "  ·  " + S.A("docks").Count + " Dock  ·  " + S.A("groups").Count + " " + L("groups", "مجموعات"), 13, false, "#DFE8FB"));
        var band = new Border { Background = Brush("#111723", 205), Child = info, VerticalAlignment = VerticalAlignment.Bottom };
        preview.Children.Add(band);
        DesktopPanels(preview, display);
        items.Children.Add(preview);
        items.Children.Add(Across(new[] { Act(L("Wallpaper", "الخلفية"), () => Go("walls"), true, "\uEB9F"), Act(L("Widgets", "الويدجت"), () => Go("widgets"), false, "\uE710"), Act(L("Dock", "الشريط"), () => Go("dock"), false, "\uE7F4"), Act(L("Themes", "الثيمات"), () => Go("themes"), false, "\uE790") }, WidthAvailable > 550 ? 4 : 2));
        Cards();
        var recent = catalogue.Where(w => w.Used > 0).Take(3).ToList();
        if (recent.Count > 0)
        {
            items.Children.Add(Txt(L("Recently used", "استُخدمت مؤخرًا"), 16, true));
            items.Children.Add(Across(recent.Select(w => Card(w, 135)), 3));
        }
    }
}
