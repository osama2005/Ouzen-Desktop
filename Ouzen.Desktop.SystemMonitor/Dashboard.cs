using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Path = System.IO.Path;
namespace Ouzen;

internal sealed partial class MainWindow
{
    readonly Dictionary<string, TextBlock> liveCards = new();
    readonly Queue<Obj> recent = new();
    readonly List<Action<Obj>> liveDraw = new();
    string lastWarning = "";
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
            var firstDrive = m.A("drives").OfType<Obj>().FirstOrDefault();
            if(double.TryParse(firstDrive.S("size"),NumberStyles.Float,CultureInfo.InvariantCulture,out double total) && total>0 &&
               double.TryParse(firstDrive.S("free"),NumberStyles.Float,CultureInfo.InvariantCulture,out double free))
                m["disk"]=(int)Math.Round(100*(total-free)/total);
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
            foreach (var key in new[] { "cpu", "gpu", "ram", "battery", "disk" })
                Set(key, V(key, "%"));
            Set("network", "↓ " + Rate(m, "down") + "   ↑ " + Rate(m, "up"));
            Set("profile", ProfileName(vm.Active));
            Set("engine", V("engineMB", " MB") + "   ·   UI  " + (Process.GetCurrentProcess().WorkingSet64 / 1048576) + " MB");
            Set("processor", V("cpuName") + "\n" + V("cores") + L(" cores  ·  ", " أنوية  ·  ") + V("threads") + L(" logical  ·  ", " منطقية  ·  ") + V("mhz", " MHz"));
            Set("graphics", V("gpuName") + "    ·    VRAM  " + V("vram", " GB"));
            Set("memory", V("used") + " / " + V("total", " GB") + "    ·    " + V("free", " GB ") + L("available", "متاحة"));
            var supply = m.B("charging") ? L("Charging", "قيد الشحن")
                : m.I("powerSource", -1) switch { 1 => L("AC power", "على الشاحن"), 0 => L("On battery", "على البطارية"), _ => "—" };
            var battery = m.I("batteryPresence", -1) == 0 ? L("No battery detected", "لم يتم اكتشاف بطارية") : V("battery", "%");
            var powerSeconds = m.I("seconds", -1);
            Set("power", battery + "   ·   " + supply + (powerSeconds > 0 ? "   ·   " + TimeSpan.FromSeconds(powerSeconds).ToString(@"hh\:mm") : ""));
            Set("io", "R  " + Rate(m, "read") + "   ·   W  " + Rate(m, "write"));
            Set("drives", string.Join("\n", m.A("drives").OfType<Obj>().Select(d => d.S("drive") + "   " + d.S("free") + " / " + d.S("size") + " GB " + L("free", "متاحة"))));
            string Gig(string k) => long.TryParse(m.S(k), out var n) ? $"{n / 1073741824d:N2} GB" : "—";
            Set("adapter", V("adapter") + "   ·   ↓ " + Gig("rx") + "  ↑ " + Gig("tx"));
            Set("frequency", V("mhz"," MHz"));
            Set("ramShort", V("used")+" / "+V("total"," GB"));
            Set("gpuShort", V("gpuName"));
            Set("diskShort", firstDrive==null?"—":firstDrive.S("drive")+" · "+firstDrive.S("size")+" GB");
            foreach(var update in liveDraw.ToArray()) update(m);
        }
        catch (Exception e) { if (!closed) Warn(e.Message); }
        finally { refreshing = false; }
    }
    TextBlock Live(string key, int size = 20, bool wrap = false)
    {
        var t = Txt("—", size, true, null, wrap);
        liveCards[key] = t;
        return t;
    }
    string MetricColor(string key) => key switch { "cpu"=>accent, "gpu"=>"#23C8A2","disk"=>"#F6AD36", _=>"#9461FF"};
    FrameworkElement Gauge(string key)
    {
        var field=new Grid {Width=98,Height=91,FlowDirection=FlowDirection.LeftToRight};
        var bg=new Polyline { Points=new PointCollection(), Stroke=Brush(light?"#E5EAF3":"#303D54"),StrokeThickness=9,StrokeDashArray=new DoubleCollection{.34,.19} };
        var line=new Polyline { Points=new PointCollection(), Stroke=Brush(MetricColor(key)),StrokeThickness=9,StrokeDashArray=new DoubleCollection{.34,.19} };
        Point At(double value)
        {
            double angle=(142+value*2.56)*Math.PI/180;
            return new Point(49+39*Math.Cos(angle),48+39*Math.Sin(angle));
        }
        for(int i=0;i<=100;i++) bg.Points.Add(At(i));
        field.Children.Add(bg);
        field.Children.Add(line);
        var caption=Stack(1);
        caption.VerticalAlignment=VerticalAlignment.Center;
        caption.Margin=new Thickness(0,11,0,0);
        var percent=Live(key,18);
        percent.HorizontalAlignment=HorizontalAlignment.Center;
        caption.Children.Add(percent);
        caption.Children.Add(CenterLabel(key.ToUpperInvariant(),11,false,muted));
        field.Children.Add(caption);
        liveDraw.Add(m=>{
            int n=Math.Clamp(m.I(key,-1),-1,100);
            line.Points.Clear();
            for(int i=0;i<=n;i++)line.Points.Add(At(i));
        });
        return new Viewbox{Child=field,Stretch=Stretch.Uniform,Height=92};
    }
    FrameworkElement HistoryChart(string key,string title)
    {
        var pane=Stack(10);
        var read=Txt("—",17,true,MetricColor(key));
        pane.Children.Add(Pair(Txt(title,16,true),read));
        var graph=new Canvas{Height=Math.Clamp(root.ActualHeight*.20,122,215),FlowDirection=FlowDirection.LeftToRight};
        var container=new Grid {Padding=new Thickness(0,4,0,4)};
        container.Children.Add(graph);
        pane.Children.Add(container);
        void Render()
        {
            if(graph.ActualWidth<40)return;
            double width=graph.ActualWidth-48, height=graph.Height-24;
            graph.Children.Clear();
            for(int i=0;i<=4;i++)
            {
                double y=12+i*height/4;
                var axis=Txt((100-i*25)+"%",10,false,muted);
                Canvas.SetTop(axis,y-7);
                graph.Children.Add(axis);
                graph.Children.Add(new Line {X1=39,X2=width+42,Y1=y,Y2=y,Stroke=Brush(border),StrokeThickness=1});
            }
            var values=S.B("history")?db.History().Select(v=>key=="cpu"?v.cpu:v.ram).ToList():
                recent.Select(m=>m[key]==null?(int?)null:m.I(key)).ToList();
            Polyline? line=null;
            double x=0,yPoint=0;
            for(int i=0;i<values.Count;i++)
            {
                if(values[i] is not int number || number<0){line=null;continue;}
                if(line==null)
                {
                    line=new Polyline{Points=new PointCollection(),Stroke=Brush(MetricColor(key)),StrokeThickness=2.5};
                    graph.Children.Add(line);
                }
                x=42+width*i/Math.Max(14,values.Count-1);
                yPoint=12+height*(1-Math.Clamp(number,0,100)/100d);
                line.Points.Add(new Point(x,yPoint));
            }
            if(line!=null)
            {
                var dot=new Ellipse{Width=7,Height=7,Fill=Brush(MetricColor(key))};
                Canvas.SetLeft(dot,x-3.5);Canvas.SetTop(dot,yPoint-3.5);graph.Children.Add(dot);
            }
        }
        graph.SizeChanged+=(_,_)=>Render();
        liveDraw.Add(m=>{read.Text=m.I(key,-1)>=0?m.S(key)+"%":"—";Render();});
        return Box(pane,19);
    }
    void Monitor()
    {
        LocalSystemOverview();
        var cards=new List<UIElement>();
        foreach(var (key,name,icon,info) in new[]{
            ("cpu",L("Processor","المعالج"),"\uE950","frequency"),("ram",L("Memory","الذاكرة"),"\uE964","ramShort"),
            ("gpu",L("Graphics","بطاقة الرسوميات"),"\uE7F4","gpuShort"),("disk",L("Storage","القرص"),"\uEDA2","diskShort")})
        {
            var p=Stack(10);
            p.Children.Add(Pair(Txt(name,15,true),Symbol(icon,23,MetricColor(key))));
            p.Children.Add(Live(key,26));
            var infoLabel=Live(info,13);infoLabel.Foreground=Brush(muted);
            p.Children.Add(infoLabel);
            cards.Add(Box(p,18));
        }
        items.Children.Add(Across(cards,WidthAvailable>730?4:2,14));
        items.Children.Add(Across(new[]{HistoryChart("cpu",L("CPU usage","استخدام المعالج")),HistoryChart("ram",L("Memory usage","استخدام الذاكرة"))},WidthAvailable>675?2:1,14));
        var more=new List<UIElement>();
        foreach(var (id,title,icon,c) in new[]{("network",L("Network","الشبكة"),"\uE968",accent),("power",L("Battery","البطارية"),"\uE850","#36B37E"),("io",L("Disk I/O","نشاط القرص"),"\uE958","#F2AC40")})
        {
            var card=Stack(10);
            card.Children.Add(Pair(Txt(title,15,true),Symbol(icon,22,c)));
            card.Children.Add(Live(id,14,true));
            more.Add(Box(card));
        }
        items.Children.Add(Across(more,WidthAvailable>640?3:1,14));
        var widgetCosts=Section(L("Widget rendering","رسم الويدجت"),
            L("Measure actual render time for visible widgets for 10 seconds. Shared engine costs, CPU and RAM are not attributed to individual widgets.", "قياس زمن الرسم الفعلي للويدجت الظاهرة لمدة ١٠ ثوانٍ. لا يُنسب استهلاك المحرك المشترك أو CPU أو RAM لكل ويدجت."));
        ButtonFull(widgetCosts,L("Compare widget render costs","مقارنة تكلفة رسم الويدجت"),
            async ()=>{await Pipe.Ask(new Obj{{"cmd","widgetDiagnostics"}});},true,"\uE9D9");
        var pHistory=Stack(0);
        Toggle(pHistory,L("Save readings locally for seven days while the window is open","حفظ القراءات محليًا لسبعة أيام أثناء فتح النافذة"),S.B("history"),v=>Run(async()=>{S["history"]=v;await Save();}));
        items.Children.Add(Box(pHistory,12));
        var section = Section(L("Hardware and activity", "العتاد والنشاط"), L("A dash means Windows did not return a value. GPU shows the busiest graphics engine. CPU frequency is nominal.", "الشرطة تعني أن ويندوز لم يوفّر قراءة. يعرض GPU أنشط محرك رسومي وتردد المعالج اسمي."));
        foreach (var (id, en, ar) in new[] { ("processor", "CPU", "المعالج"), ("graphics", "Graphics adapter", "بطاقة الرسوميات"), ("memory", "Memory", "الذاكرة"), ("power", "Power", "الطاقة"), ("network", "Network speed", "سرعة الشبكة"), ("adapter", "Interface totals", "إجمالي الواجهات"), ("drives", "Storage", "الأقراص"), ("io", "Disk I/O", "قراءة وكتابة"), ("engine", "Ouzen memory · Core / UI", "ذاكرة المحرك والواجهة") })
        {
            if(id is "power" or "network" or "io")continue;
            section.Children.Add(Txt(L(en, ar), 13, false, muted));
            section.Children.Add(Live(id, 14, true));
            Line(section);
        }
        section.Children.Add(Hint(L("CPU/GPU temperatures, GPU clock and game FPS are unavailable without a supported source.", "حرارة المعالج وبطاقة الرسوميات وتردد البطاقة وإطارات الألعاب غير متاحة دون مصدر مدعوم.")));
    }
    void Dashboard()
    {
        double height=Math.Clamp(root.ActualHeight*.424,240,445);
        var display=vm.Displays.OfType<Obj>().FirstOrDefault(d=>d.B("primary"));
        var preview=new Grid{Height=height,Background=Brush(surface),CornerRadius=new(13),FlowDirection=FlowDirection.LeftToRight};
        string imagePath=DesktopImage(display);
        bool photo=imagePath.Length>0;
        if(photo)
        {
            preview.Children.Add(Picture(imagePath,height));
            preview.Children.Add(new Border {Background=Brush("#061023",75)});
        }
        else preview.CornerRadius=new(24);
        var clock=Stack(3);
        clock.HorizontalAlignment=HorizontalAlignment.Center;
        clock.VerticalAlignment=VerticalAlignment.Center;
        var time=CenterLabel(DateTime.Now.ToString("HH:mm"),Math.Clamp(height*.14,35,58),false,photo?"#FFFFFF":fg);
        var date=CenterLabel(DateTime.Now.ToString(Ar?"dddd، d MMMM":"dddd, MMMM d",new CultureInfo(Ar?"ar-EG":"en-US")),16,false,photo?"#F4F6FE":muted);
        clock.Children.Add(time);
        clock.Children.Add(date);
        if(!photo && !S.A("widgets").OfType<Obj>().Any(w=>w.B("enabled",true)) && WidthAvailable>=510)
        {
            var week=Stack(6);
            week.Margin=new Thickness(0,12,0,0);
            week.Width=Math.Clamp(WidthAvailable*.51,327,510);
            var culture=new CultureInfo(Ar?"ar-EG":"en-US");
            var today=DateTime.Today;
            int shift=0;
            void ShowWeek()
            {
                week.Children.Clear();
                var start=today.AddDays(shift*7-(int)today.DayOfWeek);
                var days=Enumerable.Range(0,7).Select(i=>{
                    var day=start.AddDays(i);
                    bool active=day==today;
                    var col=Stack(3);
                    col.Children.Add(CenterLabel(day.ToString("ddd",culture),12,false,active?"#FFFFFF":muted));
                    col.Children.Add(CenterLabel(day.Day.ToString(),17,true,active?"#FFFFFF":fg));
                    return new Border{CornerRadius=new(22),Padding=new(0,7,0,7),Child=col,Background=Brush(active?accent:light?"#F2F5FB":"#222D40")};
                });
                week.Children.Add(Across(days,7,5));
                var nav=Row(8);
                nav.HorizontalAlignment=HorizontalAlignment.Center;
                nav.Children.Add(IconBtn("",L("Previous week","الأسبوع السابق"),()=>{if(shift> -520)shift--;ShowWeek();}));
                nav.Children.Add(Act(shift==0?L("This week","هذا الأسبوع"):start.ToString("MMM yyyy",culture)+" · "+L("Today","اليوم"),()=>{shift=0;ShowWeek();}));
                nav.Children.Add(IconBtn("",L("Next week","الأسبوع التالي"),()=>{if(shift<520)shift++;ShowWeek();}));
                week.Children.Add(nav);
            }
            ShowWeek();
            liveDraw.Add(_=>{if(today!=DateTime.Today){today=DateTime.Today;ShowWeek();}});
            clock.Children.Add(week);
        }
        if(!S.A("widgets").OfType<Obj>().Any(w=>w.B("enabled",true) && w.S("type")=="clock"))preview.Children.Add(clock);
        liveDraw.Add(_=>{time.Text=DateTime.Now.ToString("HH:mm"); date.Text=DateTime.Now.ToString(Ar?"dddd، d MMMM":"dddd, MMMM d",new CultureInfo(Ar?"ar-EG":"en-US"));});
        DesktopPanels(preview,display);
        var change=IconBtn("\uEB9F",L("Change wallpaper","تغيير الخلفية"),()=>Go("walls"));
        change.HorizontalAlignment=HorizontalAlignment.Left;change.VerticalAlignment=VerticalAlignment.Bottom;
        change.Margin=new Thickness(12);change.Foreground=Brush("#FFFFFF");
        change.Background=photo?Brush("#091424",158):Brush(accent);
        preview.Children.Add(change);
        var right=Stack(12);
        right.FlowDirection=Reading;
        var overview=Stack(10);
        overview.Children.Add(Pair(Txt(L("System overview","نظرة على النظام"),16,true),IconBtn("\uE9D9",L("Monitor","المراقبة"),()=>Go("monitor"))));
        overview.Children.Add(Across(new[]{Gauge("cpu"),Gauge("ram"),Gauge("gpu")},3,4));
        overview.Children.Add(CenterLabel(L("Network speed","سرعة الشبكة"),12,false,muted));
        var network=Live("network",13,true);
        network.HorizontalAlignment=HorizontalAlignment.Center;
        overview.Children.Add(network);
        right.Children.Add(Box(overview,15));
        var profile=Stack(7);
        profile.Children.Add(Pair(Txt(L("Current profile","الوضع الحالي"),14,true),Live("profile",14)));
        QuickProfile(profile);
        right.Children.Add(Box(profile,15));
        var left=Stack(14);
        left.Children.Add(preview);
        var recentWalls=vm.Walls.Where(w=>File.Exists(w.Cover)).Take(4).ToList();
        if(recentWalls.Count>0)
        {
            left.Children.Add(Pair(Txt(recentWalls.Any(x=>x.Used>0)?L("Recent wallpapers","الخلفيات الأخيرة"):L("Wallpapers","الخلفيات"),17,true),
                Act(L("View all","عرض الكل"),()=>Go("walls"))));
            left.Children.Add(Across(recentWalls.Select(w=>Tile(w.Name,Round(Picture(w.Cover,Math.Clamp(height*.24,70,108))),()=>{
                vm.Filter="all"; vm.Selected=w; Go("walls");
            },false,1)),4,10));
        }
        if(WidthAvailable>=780)items.Children.Add(SplitViewColumns(left,right,.65));
        else {items.Children.Add(left);items.Children.Add(right);}
        LocalSystemOverview();
        items.Children.Add(Txt(L("Quick actions","إجراءات سريعة"),17,true));
        var tools=new List<UIElement>();
        void Add(string icon,string name,Action clicked,bool current=false)
        {
            var col=Stack(8);
            col.Children.Add(Symbol(icon,22,current?accent:fg));
            col.Children.Add(CenterLabel(name,13,true));
            tools.Add(Tile(name,col,clicked,current,13));
        }
        Add("\uEB9F",L("Change wallpaper","تغيير الخلفية"),()=>Go("walls"));
        Add("\uECA5",L("Add widget","إضافة ويدجت"),()=>Go("widgets"));
        Add("\uE7F4",L("Edit dock","تعديل الشريط"),()=>Go("dock"));
        Add("\uE790",L("Apply theme","تطبيق ثيم"),()=>Go("themes"));
        Add("\uE890",S.B("hideIcons")?L("Show icons","إظهار الأيقونات"):L("Hide icons","إخفاء الأيقونات"),()=>Run(async()=>{S["hideIcons"]=!S.B("hideIcons");await Save();}),S.B("hideIcons"));
        Add("\uE7FC",L("Gaming mode","وضع الألعاب"),()=>Run(async()=>{S["profile"]=vm.Active=="gaming"?"desktop":"gaming";S["automatic"]=false;await Save();}),vm.Active=="gaming");
        items.Children.Add(Across(tools,WidthAvailable>880?6:3));
        items.Children.Add(Pair(Hint(L("Theme","الثيم")+"  ·  "+S.S("theme","Ouzen Blue")),Btn(S.B("pause")?L("Resume effects","استئناف المؤثرات"):L("Pause effects","إيقاف المؤثرات"),async()=>{var pause=!S.B("pause");S["pause"]=pause;S["pauseWidgets"]=pause;await Save();})));
    }
}
