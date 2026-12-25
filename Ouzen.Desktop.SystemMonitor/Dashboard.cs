using Microsoft.UI.Xaml.Shapes;
using Microsoft.UI.Xaml.Automation;
using Windows.Foundation;
using Path = System.IO.Path;
namespace Ouzen;

internal sealed partial class MainWindow
{
    readonly Dictionary<string, TextBlock> liveCards = new();
    readonly Queue<Obj> recent = new();
    readonly List<Action<Obj>> liveDraw = new();
    string lastWarning = "";
    long uiCpuAt;
    TimeSpan uiCpuTime;
    string UiResources(){
        using var process=Process.GetCurrentProcess();
        var now=Stopwatch.GetTimestamp();var cpu=process.TotalProcessorTime;
        string utilization="—";
        if(uiCpuAt>0&&now>uiCpuAt&&cpu>=uiCpuTime){
            var elapsed=Stopwatch.GetElapsedTime(uiCpuAt,now).TotalMilliseconds;
            if(elapsed>0)utilization=Math.Clamp(100*(cpu-uiCpuTime).TotalMilliseconds/elapsed/Math.Max(1,Environment.ProcessorCount),0,100).ToString("F1",CultureInfo.CurrentCulture)+"%";
        }
        uiCpuAt=now;uiCpuTime=cpu;
        return utilization+" · "+(process.WorkingSet64/1048576)+" MB";
    }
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
            if (vm.Page=="groups")
            {
                // The native child may become ready after the UI connected;
                // that has no persisted revision. Watch only lifecycle changes
                // while displaying organization. A stable inactive page is not
                // redrawn for standalone mutex/availability changes, preserving
                // a user's uncommitted legacy group edits.
                var status=await Pipe.Ask(new Obj{{"cmd","status"},{"includeOrganizer",true}});
                if(closed||busy||modal||vm.Page!="groups")return;
                bool LifecycleChanged(Obj next)=>next.Count>0&&new[]{"active","ready","stopping","pid"}
                    .Any(key=>next.S(key)!=vm.Organizer.S(key));
                if(LifecycleChanged(status.O("organizer")))
                {
                    var full=await Pipe.Ask(new Obj{{"cmd","get"}});
                    if(closed||busy||modal||vm.Page!="groups")return;
                    // Recheck the actual full reply, not the earlier status,
                    // in case a very short transition ended before we read it.
                    if(LifecycleChanged(full.O("organizer")))
                    {
                        vm.Accept(full);
                        Draw();
                        Program.Log("Organizer native lifecycle status updated");
                        return;
                    }
                }
                // Keep the user's opt-in history sampler at its existing rate.
                if(!S.B("history"))return;
            }
            if ((vm.Page is "walls" or "widgets" or "dock") && !S.B("history"))
            {
                // Status-only polling exposes delayed native application
                // results without collecting metrics or requiring F5.
                string page=vm.Page;
                var data = await Pipe.Ask(new Obj { { "cmd", "status" } });
                if (closed || busy || modal || vm.Page != page)
                    return;
                // Do not redraw an active widget editor or dirty Nexus draft over uncommitted
                // control changes when another desktop surface saves settings.
                if (data.I("revision") != vm.Revision && !(page=="widgets"&&widgetEditor) && !(page=="dock"&&nexusDirty))
                {
                    var full = await Pipe.Ask(new() { { "cmd", "get" } });
                    if (closed || busy || modal || vm.Page != page)
                        return;
                    vm.Accept(full);
                    optionsId = "";
                    Draw();
                }
                string warning=data.S("warning");
                string previousWarning=vm.Warning;
                vm.Warning=warning;
                if(warning!=lastWarning || warning!=previousWarning){
                    lastWarning=warning;
                    if(warning.Length>0)Warn(warning);
                    else if(previousWarning.Length>0&&banner.IsOpen&&banner.Message==previousWarning)
                        Warn("");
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
            var coreCpu=double.TryParse(m.S("engineCpu"),NumberStyles.Float,CultureInfo.InvariantCulture,out var value)&&value>=0?value.ToString("F1",CultureInfo.CurrentCulture)+"%":"—";
            Set("ouzenCore",coreCpu+" · "+V("engineMB"," MB"));
            Set("ouzenUi",UiResources());
            Set("adaptiveMode",m.B("autoBatteryActive")?L("Battery saver active","توفير البطارية نشط"):
                m.B("adaptivePressure")?L("Motion reduced under CPU pressure","الحركة مخفّضة بسبب ضغط المعالج"):L("Normal selected mode","الوضع المختار المعتاد"));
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
    string MetricColor(string key) => key switch {
        "cpu" => PaletteId == "glass" && !light ? "#5CC8FF" : accent,
        "gpu" => "#34D399",
        "disk" => "#F6AD36",
        _ => "#8B7BFF"
    };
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
        var historyHint=Hint(L("Gathering readings…","جارٍ جمع القراءات…"));
        pane.Children.Add(historyHint);
        void Render()
        {
            if(graph.ActualWidth<82)return;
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
            int observed=values.Count(v=>v is int n && n>=0);
            historyHint.Text=observed==0?L("No available reading yet","لا توجد قراءة متاحة بعد"):
                S.B("history")?L("Local saved readings","القراءات المحلية المحفوظة"):
                L("Current session readings","قراءات الجلسة الحالية");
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
        var cards=new List<UIElement>();
        foreach(var (key,name,icon,info) in new[]{
            ("cpu",L("Processor","المعالج"),"\uE950","frequency"),("ram",L("Memory","الذاكرة"),"\uE964","ramShort"),
            ("gpu",L("Graphics","بطاقة الرسوميات"),"\uE7F4","gpuShort"),("disk",L("Storage","القرص"),"\uEDA2","diskShort")})
        {
            var p=Stack(8);
            p.Children.Add(SectionHeader(name,icon,15));
            var metricValue=Live(key,28);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(metricValue,"Ouzen.Monitor.Metric."+key);
            p.Children.Add(metricValue);
            var usage=new ProgressBar{Minimum=0,Maximum=100,Value=0,Height=6,
                Foreground=Brush(WorkspaceAccent),Background=Brush(border),
                FlowDirection=FlowDirection.LeftToRight,Visibility=Visibility.Collapsed};
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(usage,name+" "+L("usage","الاستخدام"));
            p.Children.Add(usage);
            var infoLabel=Live(info,12,true);infoLabel.Foreground=Brush(muted);
            infoLabel.MaxLines=2;infoLabel.TextTrimming=TextTrimming.CharacterEllipsis;
            p.Children.Add(infoLabel);
            liveDraw.Add(m=>{
                int n=m.I(key,-1);
                usage.Visibility=n>=0&&n<=100?Visibility.Visible:Visibility.Collapsed;
                if(n>=0&&n<=100)usage.Value=n;
            });
            cards.Add(Box(p,15));
        }
        items.Children.Add(Across(cards,SectionColumns(WidthAvailable,175,4),12));
        items.Children.Add(Txt(L("Performance history","سجل الأداء"),17,true,fg,true));
        items.Children.Add(Across(new[]{HistoryChart("cpu",L("CPU usage","استخدام المعالج")),HistoryChart("ram",L("Memory usage","استخدام الذاكرة"))},SectionColumns(WidthAvailable,300,2),12));
        LocalSystemOverview();
        var usageCard=Section(L("Ouzen resources","موارد أوزن"),
            L("CPU is normalized across logical processors. RAM is each process working set, not private memory or system-wide totals. No reading is estimated.","استهلاك المعالج نسبة إلى جميع الأنوية المنطقية. الذاكرة هي الذاكرة العاملة لكل عملية وليست الذاكرة الخاصة أو الإجمالي. لا تُخمن القراءات."));
        foreach(var (key,title) in new[]{("ouzenCore",L("Core CPU / RAM","معالج وذاكرة المحرك")),("ouzenUi",L("Interface CPU / RAM","معالج وذاكرة الواجهة")),("adaptiveMode",L("Adaptive state","الحالة التكيفية"))}){
            var reading=Live(key,15,true);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(reading,"Ouzen.Performance."+key);
            usageCard.Children.Add(Pair(Txt(title,13,true,null,true),reading));
        }
        var more=new List<UIElement>();
        foreach(var (id,title,icon,c) in new[]{("network",L("Network","الشبكة"),"\uE968",accent),("power",L("Battery","البطارية"),"\uE850","#36B37E"),("io",L("Disk I/O","نشاط القرص"),"\uE958","#F2AC40")})
        {
            var card=Stack(8);
            card.Children.Add(SectionHeader(title,icon,15));
            card.Children.Add(Live(id,14,true));
            more.Add(Box(card,14));
        }
        items.Children.Add(Across(more,SectionColumns(WidthAvailable,185,3),12));
        var widgetCosts=Section(L("Widget rendering","رسم الويدجت"),
            L("Measure actual render time for visible widgets for 10 seconds. Shared engine costs, CPU and RAM are not attributed to individual widgets.", "قياس زمن الرسم الفعلي للويدجت الظاهرة لمدة ١٠ ثوانٍ. لا يُنسب استهلاك المحرك المشترك أو CPU أو RAM لكل ويدجت."));
        ButtonFull(widgetCosts,L("Compare widget render costs","مقارنة تكلفة رسم الويدجت"),
            async ()=>{await Pipe.Ask(new Obj{{"cmd","widgetDiagnostics"}});},true,"\uE9D9");
        var pHistory=Stack(0);
        Toggle(pHistory,L("Save readings locally for seven days while the window is open","حفظ القراءات محليًا لسبعة أيام أثناء فتح النافذة"),S.B("history"),v=>Run(async()=>{S["history"]=v;await Save();}));
        items.Children.Add(Box(pHistory,12));
        var section = Section(L("Hardware and activity", "العتاد والنشاط"), L("A dash means Windows did not return a value. GPU shows the busiest graphics engine. CPU frequency is nominal.", "الشرطة تعني أن ويندوز لم يوفّر قراءة. يعرض GPU أنشط محرك رسومي وتردد المعالج اسمي."));
        var hardware=new List<UIElement>();
        foreach (var (id, en, ar) in new[] { ("processor", "CPU", "المعالج"), ("graphics", "Graphics adapter", "بطاقة الرسوميات"), ("memory", "Memory", "الذاكرة"), ("power", "Power", "الطاقة"), ("network", "Network speed", "سرعة الشبكة"), ("adapter", "Interface totals", "إجمالي الواجهات"), ("drives", "Storage", "الأقراص"), ("io", "Disk I/O", "قراءة وكتابة"), ("engine", "Ouzen memory · Core / UI", "ذاكرة المحرك والواجهة") })
        {
            if(id is "power" or "network" or "io")continue;
            var card=Stack(5);
            card.Children.Add(Txt(L(en, ar), 13, true, muted,true));
            card.Children.Add(Live(id, 14, true));
            hardware.Add(new Border{Child=card,Background=Brush(elevated),BorderBrush=Brush(border),
                BorderThickness=new(1),CornerRadius=new(WorkspaceTileRadius*.75),Padding=new(12)});
        }
        section.Children.Add(Across(hardware,SectionColumns(WidthAvailable-42,260,2),10));
        section.Children.Add(Hint(L("CPU/GPU temperatures, GPU clock and game FPS are unavailable without a supported source.", "حرارة المعالج وبطاقة الرسوميات وتردد البطاقة وإطارات الألعاب غير متاحة دون مصدر مدعوم.")));
    }
    // Home follows the reference composition. All figures come from the
    // existing engine poll and every navigation tile opens a real route.
    Border HomeIcon(string glyph,double size=44)
    {
        var bg=Tint(elevated,WorkspaceAccent,light?.05:.10);
        var ink=Contrast(WorkspaceAccent,bg)>=3?WorkspaceAccent:fg;
        return new Border{Width=size,Height=size,CornerRadius=new(13),VerticalAlignment=VerticalAlignment.Center,
            Background=Brush(bg),BorderBrush=Brush(border),BorderThickness=new(1),
            Child=Symbol(glyph,size*.43,ink)};
    }
    Button HomeAction(string id,string title,string subtitle,string glyph,Action open)
    {
        var label=Stack(3);
        label.VerticalAlignment=VerticalAlignment.Center;
        label.Children.Add(Txt(title,18,true,fg,true));
        label.Children.Add(Txt(subtitle,13,false,muted,true));
        var grid=new Grid{FlowDirection=Reading,ColumnSpacing=12};
        grid.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        grid.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
        grid.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        var icon=Symbol(glyph,30,fg);grid.Children.Add(icon);
        grid.Children.Add(label);Grid.SetColumn(label,1);
        var next=Symbol(Ar?"\uE76B":"\uE76C",17,muted);grid.Children.Add(next);Grid.SetColumn(next,2);
        var tile=Tile(title,grid,open,false,13);
        tile.MinHeight=62;
        tile.BorderThickness=new(1);
        tile.Background=WorkspaceSurfaceBrush();
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(tile,"Ouzen.Home."+id);
        return tile;
    }
    FrameworkElement HomePreviewBackdrop()
    {
        // Decorative placeholder only when no Ouzen wallpaper is available.
        // It is not silently installed as a desktop wallpaper.
        bool glassDark=PaletteId=="glass"&&!light;
        var art=new Canvas{Width=600,Height=300,
            Background=glassDark?WorkspaceVeil("#0B1526","#131024"):WorkspaceVeil(Palette.Background,Tint(Palette.Background,"#000000",.34)),
            FlowDirection=FlowDirection.LeftToRight,IsHitTestVisible=false};
        void Wave(Point start,Point a,Point b,Point end,Point c,Point d,Point tail,string top,string bottom,byte alpha=255)
        {
            var figure=new PathFigure{StartPoint=start,IsClosed=true,Segments=new PathSegmentCollection()};
            figure.Segments.Add(new BezierSegment{Point1=a,Point2=b,Point3=end});
            figure.Segments.Add(new BezierSegment{Point1=c,Point2=d,Point3=tail});
            figure.Segments.Add(new LineSegment{Point=new Point(600,300)});
            figure.Segments.Add(new LineSegment{Point=new Point(0,300)});
            var geometry=new PathGeometry{Figures=new PathFigureCollection()};geometry.Figures.Add(figure);
            var fill=new LinearGradientBrush{StartPoint=new(0,0),EndPoint=new(1,1)};
            fill.GradientStops.Add(new GradientStop{Offset=0,Color=Colour(top,alpha)});
            fill.GradientStops.Add(new GradientStop{Offset=1,Color=Colour(bottom,alpha)});
            art.Children.Add(new Microsoft.UI.Xaml.Shapes.Path{Data=geometry,Fill=fill,
                Stroke=Brush(NeonEdge(glassDark?"#5CC8FF":border,.75),glassDark?(byte)115:(byte)150),StrokeThickness=neonPolicyStrength>0?1.05:.7});
        }
        if(glassDark)
        {
            Wave(new Point(0,59),new Point(138,4),new Point(192,245),new Point(360,213),
                new Point(452,193),new Point(528,47),new Point(600,86),
                "#1C4D7A","#3A2B6D",185);
            Wave(new Point(0,152),new Point(110,92),new Point(215,310),new Point(338,225),
                new Point(417,168),new Point(482,110),new Point(600,145),
                "#5CC8FF","#1A2A48",115);
            Wave(new Point(0,220),new Point(144,242),new Point(194,306),new Point(320,268),
                new Point(436,208),new Point(493,196),new Point(600,228),
                "#8B7BFF","#0E1117",135);
        }
        else
        {
            Wave(new Point(0,59),new Point(138,4),new Point(192,245),new Point(360,213),
                new Point(452,193),new Point(528,47),new Point(600,86),
                Tint(Palette.Background,WorkspaceAccent,.19),Tint(Palette.Background,WorkspaceAccent,.66));
            Wave(new Point(0,162),new Point(110,100),new Point(215,323),new Point(338,237),
                new Point(417,174),new Point(482,119),new Point(600,153),
                Tint(surface,WorkspaceAccent,.16),Tint(Palette.Background,"#000000",.56));
            Wave(new Point(0,225),new Point(144,246),new Point(194,312),new Point(320,273),
                new Point(436,213),new Point(493,200),new Point(600,231),
                Tint(surface,"#FFFFFF",.03),Tint(Palette.Background,"#000000",.40));
        }
        return new Viewbox{Child=art,Stretch=Stretch.Fill,IsHitTestVisible=false};
    }

    bool HomePanelVisible(Obj panel,Obj? display,string kind)
    {
        if(display==null||vm.Safe||vm.Active=="gaming"||(kind=="widgets"&&S.B("pauseWidgets"))||
            (kind=="docks"&&S.B("hideDock")))return false;
        return panel.B("enabled",true)&&(panel.S("screen")==""||panel.S("screen")==display.S("id"))&&
            (panel.S("profile")==""||panel.S("profile")==vm.Active);
    }

    FrameworkElement HomePreview(double height,out bool photo,out bool hasWidgets)
    {
        var display=vm.Displays.OfType<Obj>().FirstOrDefault(d=>d.B("primary"))??vm.Displays.OfType<Obj>().FirstOrDefault();
        var imagePath=DesktopImage(display);
        photo=imagePath.Length>0;
        hasWidgets=S.A("widgets").OfType<Obj>().Any(w=>HomePanelVisible(w,display,"widgets"));
        double cardRadius=Math.Max(18,WorkspaceTileRadius);
        var preview=new Grid{Height=height-58,Background=Brush(Palette.Background),CornerRadius=new(cardRadius,cardRadius,0,0),
            FlowDirection=FlowDirection.LeftToRight};
        if(photo)
            preview.Children.Add(Picture(imagePath,preview.Height));
        else
            preview.Children.Add(HomePreviewBackdrop());
        preview.Children.Add(new Border{Background=Brush("#000000",22)});
        // Existing desktop panel projections show only matching, enabled,
        // profile-visible items on the selected display. This is an approximate
        // layout preview, not a screenshot or manufactured desktop state.
        DesktopPanels(preview,display);
        var previewTag=Txt(photo?L("Wallpaper layout preview","معاينة تخطيط الخلفية"):
            L("No wallpaper selected in Ouzen","لم تُحدّد خلفية في أوزن"),11,false,"#FFFFFF",true);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(previewTag,"Ouzen.Home.PreviewLabel");
        var tag=new Border{HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Bottom,
            CornerRadius=new(10),Padding=new Thickness(9,4,9,4),Margin=new(9),Background=Brush("#101724",210),
            BorderBrush=Brush("#2F415E",160),BorderThickness=new(1),Child=previewTag};
        preview.Children.Add(tag);

        var foot=new Grid{Height=58,Padding=new Thickness(14,5,14,5),ColumnSpacing=10,
            Background=Brush(surface,light?(byte)242:(byte)214),CornerRadius=new(0,0,cardRadius,cardRadius),FlowDirection=Reading};
        foot.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
        foot.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        var caption=Stack(1);
        caption.VerticalAlignment=VerticalAlignment.Center;
        caption.Children.Add(Txt(L("Desktop preview","معاينة سطح المكتب"),15,true,fg,true));
        caption.Children.Add(Txt(L("Your current layout in Ouzen.","تخطيط سطح مكتبك الحالي في أوزن."),11,false,muted,true));
        var customize=Act(L("Customize","تخصيص"),()=>Go("personal"),true,"\uE70F");
        AutomationProperties.SetAutomationId(customize,"Ouzen.Home.Customize");
        customize.VerticalAlignment=VerticalAlignment.Center;
        foot.Children.Add(caption);foot.Children.Add(customize);Grid.SetColumn(customize,1);
        var body=Stack(0);body.Children.Add(preview);body.Children.Add(foot);
        var frame=new Border{Background=WorkspaceSurfaceBrush(),BorderBrush=Brush(NeonEdge(border,.82)),BorderThickness=new(1),
            CornerRadius=new(cardRadius),Child=body};
        neonHomeFrame=frame;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(frame,"Ouzen.Home.DesktopPreview");
        return frame;
    }

    FrameworkElement HomeRingGauge(string color,out Action<double?> setValue,double size=42)
    {
        var host=new Grid{Width=size,Height=size,FlowDirection=FlowDirection.LeftToRight};
        double cx=size/2, cy=size/2, r=size/2-4;
        static Point ArcPoint(double cx,double cy,double r,double pct)
        {
            double angle=(-90+Math.Clamp(pct,0,100)*3.6)*Math.PI/180;
            return new Point(cx+r*Math.Cos(angle),cy+r*Math.Sin(angle));
        }
        var track=new Polyline{Points=new PointCollection(),Stroke=Brush(light?"#DCE5F2":"#28364C"),StrokeThickness=4};
        for(int i=0;i<=60;i++)track.Points.Add(ArcPoint(cx,cy,r,i*100d/60));
        var arc=new Polyline{Points=new PointCollection(),Stroke=Brush(color),StrokeThickness=4,
            StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
        host.Children.Add(track);
        host.Children.Add(arc);
        setValue=pct=>{
            arc.Points.Clear();
            if(pct is not double v || v<=0)return;
            int steps=Math.Max(2,(int)Math.Ceiling(Math.Clamp(v,0,100)*0.6));
            for(int i=0;i<=steps;i++)arc.Points.Add(ArcPoint(cx,cy,r,Math.Clamp(v,0,100)*i/steps));
        };
        return host;
    }

    FrameworkElement HomeSparkline()
    {
        var plot=new Canvas{Height=37,MinWidth=64,FlowDirection=FlowDirection.LeftToRight};
        string sparkColor=MetricColor("cpu");
        void Render()
        {
            double w=plot.ActualWidth,h=plot.Height;if(w<15)return;
            plot.Children.Clear();
            var points=DashboardMetricLogic.Recent(recent,"cpu");
            var segment=new List<Point>();
            void Flush()
            {
                if(segment.Count<2){segment.Clear();return;}
                var area=new Polygon{Points=new PointCollection(),Fill=WorkspaceVeil(Tint(surface,sparkColor,.30),surface)};
                area.Points.Add(new Point(segment[0].X,h));
                foreach(var p in segment)area.Points.Add(p);
                area.Points.Add(new Point(segment[^1].X,h));
                plot.Children.Add(area);
                var line=new Polyline{Points=new PointCollection(),Stroke=Brush(sparkColor),StrokeThickness=1.9,StrokeLineJoin=PenLineJoin.Round};
                foreach(var p in segment)line.Points.Add(p);
                plot.Children.Add(line);segment.Clear();
            }
            for(int i=0;i<points.Length;i++)
            {
                if(points[i] is not double p){Flush();continue;}
                segment.Add(new Point(2+(w-4)*i/Math.Max(1,points.Length-1),2+(h-4)*(1-p/100)));
            }
            Flush();
        }
        plot.SizeChanged+=(_,_)=>Render();
        liveDraw.Add(_=>Render());
        return plot;
    }
    void HomeBind(Action<Obj> update)
    {
        liveDraw.Add(update);
        if(recent.LastOrDefault() is Obj actual)update(actual);
    }
    Button HomeMetricTile(string id,string title,string glyph,FrameworkElement body,Action action,TextBlock? titleLabel=null)
    {
        var p=Stack(9);
        var top=Pair(titleLabel??Txt(title,16,true,fg,true),HomeIcon(glyph,37),7);top.FlowDirection=Reading;
        p.Children.Add(top);p.Children.Add(body);
        var tile=Tile(title,p,action,false,13);
        tile.MinHeight=118;tile.Background=WorkspaceSurfaceBrush();
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(tile,"Ouzen.Home."+id);
        return tile;
    }
    FrameworkElement HomeCpu()
    {
        var value=Txt("—",24,true);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(value,"Ouzen.Home.CpuReading");
        var ring=HomeRingGauge(MetricColor("cpu"),out var setRing,42);
        var body=new Grid{ColumnSpacing=8,FlowDirection=FlowDirection.LeftToRight};
        body.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        body.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        body.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
        var graph=HomeSparkline();
        body.Children.Add(ring);
        body.Children.Add(value);Grid.SetColumn(value,1);
        body.Children.Add(graph);Grid.SetColumn(graph,2);
        HomeBind(m=>{
            var actual=DashboardMetricLogic.Percent(m,"cpu");
            value.Text=actual is double n?$"{n:0}%":"—";
            setRing(actual);
        });
        return HomeMetricTile("CPU",L("CPU usage","المعالج (CPU)"),"\uE950",body,()=>Go("monitor"));
    }
    FrameworkElement HomeCapacity(bool memory)
    {
        var row=new Grid{ColumnSpacing=10,FlowDirection=FlowDirection.LeftToRight};
        row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        row.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
        string color=MetricColor(memory?"ram":"disk");
        var ring=HomeRingGauge(color,out var setRing,40);
        row.Children.Add(ring);
        var body=Stack(6);
        body.VerticalAlignment=VerticalAlignment.Center;
        var value=Txt("—",15,true,fg,true);
        string title=memory?L("Memory (RAM)","الذاكرة (RAM)"):L("Storage","التخزين");
        var titleLabel=Txt(title,16,true,fg,true);
        var meter=new ProgressBar{Minimum=0,Maximum=100,Value=0,Height=7,Foreground=Brush(color),
            Background=Brush(Tint(border,elevated,.42)),IsIndeterminate=false,Opacity=.55,FlowDirection=FlowDirection.LeftToRight};
        string key=memory?"Ram":"Disk";
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(value,"Ouzen.Home."+key+"Reading");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(meter,"Ouzen.Home."+key+"Meter");
        body.Children.Add(value);body.Children.Add(meter);
        Grid.SetColumn(body,1);row.Children.Add(body);

        string preferred=Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.System))??"";
        HomeBind(m=>{
            var data=memory?DashboardMetricLogic.Memory(m):DashboardMetricLogic.Storage(m,preferred);
            if(data is DashboardMetricLogic.Capacity c)
            {
                value.Text=$"{c.Used:N1} / {c.Total:N1} GiB";
                meter.Value=c.Percent;meter.Opacity=1;
                setRing(c.Percent);
                if(!memory)titleLabel.Text=title+" ("+c.Name.TrimEnd('\\','/')+")";
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(meter,$"{c.Percent:0}%");
            }
            else
            {
                value.Text="—";meter.Value=0;meter.Opacity=.55;setRing(null);titleLabel.Text=title;
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(meter,L("Reading unavailable","القراءة غير متوفّرة"));
            }
        });
        return HomeMetricTile(memory?"RAM":"Storage",title,
            memory?"\uE964":"\uEDA2",row,()=>Go("monitor"),titleLabel);
    }
    FrameworkElement HomeTheme()
    {
        var content=Stack(3);
        var name=PaletteId switch {
            "glass"=>L("Ouzen Glass","زجاج أوزن"),
            "lime"=>L("Ouzen Lime","أوزن ليموني"),
            "graphite"=>L("Graphite & lime","جرافيت وليموني"),
            "garnet"=>L("Garnet","عنّابي"),"cocoa"=>L("Cocoa","كاكاو"),
            "indigo"=>L("Indigo","نيلي"),"lagoon"=>L("Lagoon","فيروزي"),
            "clay"=>L("Clay","طيني"),"ink"=>L("Ink","حبري"),
            _=>AppearanceStyle.S("theme",L("Custom palette","ألوان مخصصة"))
        };
        content.Children.Add(Txt(name,16,true,fg,true));
        content.Children.Add(Txt(light?L("Light appearance","مظهر فاتح"):L("Dark appearance","مظهر داكن"),12,false,muted,true));
        return HomeMetricTile("Theme",L("System appearance","مظهر النظام"),"\uE790",content,()=>Go("themes"));
    }

    void HomeCalendar()
    {
        // Earlier home-calendar navigation is retained without crowding the
        // primary desktop preview. Expand it when needed.
        var culture=new CultureInfo(Ar?"ar-EG":"en-US");
        var week=Stack(6);var today=DateTime.Today;int shift=0;
        void Show()
        {
            week.Children.Clear();
            var start=today.AddDays(shift*7-(int)today.DayOfWeek);
            var fill=WorkspacePrimaryFill;
            var days=Enumerable.Range(0,7).Select(i=>{
                var day=start.AddDays(i);
                bool current=day==today;
                var item=Stack(3);
                item.Children.Add(CenterLabel(day.ToString("ddd",culture),11,false,current?OnFill(fill):muted));
                item.Children.Add(CenterLabel(day.Day.ToString(),15,true,current?OnFill(fill):fg));
                return new Border{CornerRadius=new(12),Padding=new Thickness(2,6,2,6),Child=item,Background=Brush(current?fill:elevated)};
            });
            week.Children.Add(Across(days,7,4));
            var nav=Row(6);nav.HorizontalAlignment=HorizontalAlignment.Center;
            nav.Children.Add(IconBtn("\uE76B",L("Previous week","الأسبوع السابق"),()=>{if(shift>-520)shift--;Show();}));
            nav.Children.Add(Act(shift==0?L("This week","هذا الأسبوع"):start.ToString("MMM yyyy",culture),()=>{shift=0;Show();}));
            nav.Children.Add(IconBtn("\uE76C",L("Next week","الأسبوع التالي"),()=>{if(shift<520)shift++;Show();}));
            week.Children.Add(nav);
        }
        Show();liveDraw.Add(_=>{if(today!=DateTime.Today){today=DateTime.Today;Show();}});
        var expander=new Expander{Header=Txt(L("Calendar","التقويم"),17,true),Content=week,
            IsExpanded=false,HorizontalAlignment=HorizontalAlignment.Stretch,HorizontalContentAlignment=HorizontalAlignment.Stretch};
        items.Children.Add(Box(expander,12));
    }
    FrameworkElement HomeToolStatus(string id,string caption,string status,string glyph,string action,bool enabled,Action open,FrameworkElement? trailingExtra=null)
    {
        var labels=Stack(1);labels.VerticalAlignment=VerticalAlignment.Center;
        labels.Children.Add(Txt(caption,16,true,fg,true));
        var state=new Grid{ColumnSpacing=5,FlowDirection=Reading};
        state.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        state.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
        state.Children.Add(Symbol(enabled?"\uE73E":"\uECCA",15,enabled?WorkspaceAccent:muted));
        var stateLabel=Txt(status,12,false,muted,true);
        state.Children.Add(stateLabel);Grid.SetColumn(stateLabel,1);labels.Children.Add(state);
        var trailing=Row(8);trailing.VerticalAlignment=VerticalAlignment.Center;
        if(trailingExtra!=null)trailing.Children.Add(trailingExtra);
        var actionButton=Act(action,open);actionButton.VerticalAlignment=VerticalAlignment.Center;
        AutomationProperties.SetAutomationId(actionButton,"Ouzen.Home.Status."+id+".Open");
        trailing.Children.Add(actionButton);
        var inner=new Grid{ColumnSpacing=9,FlowDirection=Reading};
        inner.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        inner.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
        inner.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        var icon=Symbol(glyph,27,enabled?WorkspaceAccent:fg);inner.Children.Add(icon);
        inner.Children.Add(labels);Grid.SetColumn(labels,1);
        inner.Children.Add(trailing);Grid.SetColumn(trailing,2);
        var box=Box(inner,12);box.MinHeight=74;
        AutomationProperties.SetAutomationId(box,"Ouzen.Home.Status."+id);
        return box;
    }
    void Dashboard()
    {
        double available=WidthAvailable;
        bool wide=available>=Math.Max(780,760*zoom);
        // At restored widths keep the entire quick-action region reachable;
        // the existing page scroll handles short displays and large text.
        double height=wide?Math.Clamp(root.ActualHeight*.60,290,465):Math.Clamp(root.ActualHeight*.34,205,300);
        var preview=HomePreview(height,out bool hasWallpaper,out bool hasWidgets);
        var nx=S.O("nexus");
        int nexusCount=nx.A("docks").OfType<Obj>().Count(d=>d.B("enabled",true));
        bool nexusEnabled=nx.B("enabled");
        bool hasDock=nexusEnabled&&nexusCount>0;
        bool pecoActive=vm.Organizer.B("ready")||vm.Organizer.B("active");
        var actions=new[]{
            HomeAction("ChangeWallpaper",L("Change wallpaper","تغيير الخلفية"),L("Choose a static or video background.","اختر خلفية ثابتة أو فيديو لسطح المكتب."),"\uEB9F",()=>Go("walls")),
            HomeAction("AddWidget",L("Edit widgets","تعديل الويدجت"),L("Add, remove and customize widgets.","إضافة أو إزالة وتخصيص الويدجت."),"\uECA5",()=>Go("widgets")),
            HomeAction("Organize",L("PecoFence","بيكو فنس"),
                pecoActive?L("Organizer active · open settings.","المنظّم يعمل · افتح الإعدادات."):L("Open desktop organizer settings.","فتح إعدادات بيكو فنس لسطح المكتب."),
                "\uE81E",()=>Go("groups"))
        };
        var quick=Stack(10);quick.FlowDirection=Reading;
        var hero=Stack(2);hero.Margin=new Thickness(0,0,0,5);
        hero.Children.Add(Txt(L("Your desktop","سطح مكتبك"),wide?32:27,true,fg,true));
        hero.Children.Add(Txt(L("Simple customization. Complete control.","تخصيص بسيط، تحكم كامل."),16,false,muted,true));
        quick.Children.Add(hero);
        foreach(var action in actions)quick.Children.Add(action);
        if(wide)
        {
            // Mirror the complete composition, not the physical preview or its
            // projected desktop icons. Arabic reference: preview right.
            items.Children.Add(Ar?SplitViewColumns(quick,preview,.38,16):SplitViewColumns(preview,quick,.62,16));
        }
        else
        {
            items.Children.Add(preview);
            items.Children.Add(quick);
        }
        var dockSwitch=new ToggleSwitch{IsOn=nexusEnabled,OnContent="",OffContent="",MinWidth=0,Width=44,VerticalAlignment=VerticalAlignment.Center};
        AutomationProperties.SetName(dockSwitch,L("Toggle Nexus Dock","تشغيل أو إيقاف نيكسوس دوك"));
        AutomationProperties.SetAutomationId(dockSwitch,"Ouzen.Home.DockToggle");
        dockSwitch.Toggled+=(_,_)=>{
            if(rendering)return;
            bool nextOn=dockSwitch.IsOn;
            Run(async()=>{
                var draft=S.Copy();
                var dnx=draft.O("nexus");
                if(!draft.ContainsKey("nexus"))draft["nexus"]=dnx;
                dnx["enabled"]=nextOn;
                await Save(draft);
            });
        };
        var states=Across(new[]{
            HomeToolStatus("Wallpaper",L("Wallpaper","الخلفية"),
                hasWallpaper?L("Selected in Ouzen","محددة في أوزن"):L("Not selected in Ouzen","لم تُحدّد في أوزن"),
                "\uEB9F",L("Change","تغيير"),hasWallpaper,()=>Go("walls")),
            HomeToolStatus("Widgets",L("Widgets","الويدجت"),
                hasWidgets?L("Enabled on display","مفعّلة على الشاشة"):L("None active","لا توجد مفعّلة"),
                "\uECA5",L("Manage","إدارة"),hasWidgets,()=>Go("widgets")),
            HomeToolStatus("Dock",L("Nexus Dock","نيكسوس دوك"),
                hasDock?L($"{nexusCount} dock(s) active",$"{nexusCount} شريط نشط"):L("Not active","غير مفعّل"),
                "\uE952",L("Customize","تخصيص"),hasDock,()=>Go("dock"),dockSwitch)
        },available>=Math.Max(690,700*zoom)?3:1,12);
        states.FlowDirection=Reading;items.Children.Add(states);

        // Detailed real metrics and all earlier shortcuts remain below the
        // key workspace actions, accessible by ordinary page scrolling.
        var cards=Across(new[]{HomeCpu(),HomeCapacity(true),HomeCapacity(false),HomeTheme()},
            available>=880?4:available>=460?2:1,10);
        cards.FlowDirection=Reading;
        items.Children.Add(cards);

        // Preserve the earlier quick desktop controls and profile settings.
        var quickSection=Section(L("More shortcuts","اختصارات أخرى"));
        var tools=new List<UIElement>();
        void Add(string icon,string label,Action clicked,bool selected=false)
        {
            var p=Stack(5);p.Children.Add(Symbol(icon,22,selected?WorkspaceAccent:fg));
            p.Children.Add(CenterLabel(label,13,true));
            tools.Add(Tile(label,p,clicked,selected,11));
        }
        Add("\uE952",L("Nexus Dock","نيكسوس دوك"),()=>Go("dock"));
        Add("\uE790",L("Apply theme","تطبيق ثيم"),()=>Go("themes"));
        Add("\uE890",S.B("hideIcons")?L("Show icons","إظهار الأيقونات"):L("Hide icons","إخفاء الأيقونات"),
            ()=>Run(async()=>{S["hideIcons"]=!S.B("hideIcons");await Save();}),S.B("hideIcons"));
        Add("\uE7FC",L("Gaming mode","وضع الألعاب"),
            ()=>Run(async()=>{S["profile"]=vm.Active=="gaming"?"desktop":"gaming";S["automatic"]=false;await Save();}),vm.Active=="gaming");
        quickSection.Children.Add(Across(tools,available>=690?4:2,7));
        ButtonFull(quickSection,S.B("pause")?L("Resume effects","استئناف المؤثرات"):L("Pause effects","إيقاف المؤثرات"),
            async()=>{var pause=!S.B("pause");S["pause"]=pause;S["pauseWidgets"]=pause;await Save();});

        var profile=Section(L("Current profile","الوضع الحالي"));
        var active=Live("profile",16);active.Text=ProfileName(vm.Active);
        profile.Children.Add(active);QuickProfile(profile);
        var graphics=Stack(5);
        graphics.Children.Add(Pair(Txt(L("Graphics (GPU)","بطاقة الرسوميات (GPU)"),16,true),
            IconBtn("\uE9D9",L("Monitor","المراقبة"),()=>Go("monitor"))));
        graphics.Children.Add(Live("gpu",22));
        graphics.Children.Add(Live("gpuShort",12,true));
        items.Children.Add(Box(graphics,13));

        var walls=db.All(64).Where(w=>File.Exists(w.Cover)).Take(4).ToList();
        if(walls.Count>0)
        {
            var section=Section(walls.Any(x=>x.Used>0)?L("Recent wallpapers","الخلفيات الأخيرة"):L("Wallpapers","الخلفيات"));
            section.Children.Add(Across(walls.Select(w=>Tile(w.Name,Round(Picture(w.Cover,100)),()=>{
                vm.Filter="all";vm.Selected=w;Go("walls");
            },false,2)),available>=690?4:2,8));
            section.Children.Add(Act(L("View all","عرض الكل"),()=>Go("walls")));
        }
        HomeCalendar();
        LocalSystemOverview();
    }
}
