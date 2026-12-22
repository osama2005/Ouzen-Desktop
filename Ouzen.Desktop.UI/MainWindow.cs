global using Microsoft.UI.Xaml;
global using Microsoft.UI.Xaml.Controls;
global using Microsoft.UI.Xaml.Media;
global using Microsoft.UI.Xaml.Media.Imaging;
global using System.Diagnostics;
global using Windows.Storage;
global using Windows.Storage.Pickers;
global using Windows.ApplicationModel.DataTransfer;
global using System.Globalization;
global using System.Text;
global using System.Text.Json;
global using System.Runtime.InteropServices;
global using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Windowing;
using Windows.Graphics;
using Windows.UI;
using Microsoft.UI;

namespace Ouzen;

internal sealed partial class MainWindow : Window
{
    readonly DeskModel vm = new();
    Obj S => vm.State;
    Library db => vm.Db;
    bool Ar => vm.Arabic;
    string L(string en, string ar) => vm.L(en, ar);
    readonly Shell shell;
    readonly Grid root, rail, brand, body;
    readonly StackPanel nav, foot, heading, items, details, quick;
    readonly Border inspector; readonly TextBox search; readonly InfoBar banner; readonly ScrollViewer scroll;
    readonly DispatcherTimer delay = new() { Interval = TimeSpan.FromMilliseconds(230) };
    readonly DispatcherTimer polling = new();
    readonly nint hwnd;
    bool ready, busy, rendering, closed, refreshing, light, collapsed, modal, willExit;
    bool minimized, requestedMetrics;
    readonly Stack<string> backStack = new();
    readonly DispatcherTimer layoutDelay = new() { Interval = TimeSpan.FromMilliseconds(120) };
    int bucket = -1;
    string accent = "#287EFF", surface = "#252932", border = "#373C46", muted = "#A9AFBA", fg = "#F4F5F7", elevated = "#2D313B";
    string tab = ""; double zoom = 1;
    double WidthAvailable => Math.Max(300, root.ActualWidth - (collapsed ? 72 : 222) - (inspector.Visibility == Visibility.Visible ? 312 : 0) - 62);
    T Find<T>(string name) where T : class => shell.FindName(name) as T ?? throw new InvalidOperationException("Control not found: " + name);
    delegate nint WndProc(nint window, uint message, nint w, nint l, nuint id, nuint data);
    readonly WndProc handler;
    [DllImport("comctl32.dll")] static extern bool SetWindowSubclass(nint hwnd, WndProc fn, nuint id, nuint data);
    [DllImport("comctl32.dll")] static extern nint DefSubclassProc(nint h, uint m, nint w, nint l);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(nint hwnd);
    public MainWindow(string page)
    {
        Title = "Ouzen Desktop";
        vm.Page = page;
        shell = new Shell();
        root = Find<Grid>("Root");
        Content = shell;
        rail = Find<Grid>("Rail");
        brand = Find<Grid>("Brand");
        body = Find<Grid>("Body");
        nav = Find<StackPanel>("Navigation");
        foot = Find<StackPanel>("Foot");
        heading = Find<StackPanel>("Heading");
        items = Find<StackPanel>("Items");
        details = Find<StackPanel>("Details");
        quick = Find<StackPanel>("Quick");
        inspector = Find<Border>("Inspector");
        search = Find<TextBox>("Search");
        banner = Find<InfoBar>("Banner");
        scroll = Find<ScrollViewer>("Scroll");
        hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        handler = (h, m, w, l, id, data) =>
        {
            if (Program.NavMessage != 0 && m == Program.NavMessage && w >= 0 && w < Program.Pages.Length)
            {
                DispatcherQueue.TryEnqueue(() => Go(Program.Pages[(int)w]));
                return 0;
            }
            if (m == 5 && minimized != (w == 1))
            {
                minimized = w == 1;
                DispatcherQueue.TryEnqueue(() => { if (!closed && ready) SchedulePolling(true); });
            }
            return DefSubclassProc(h, m, w, l);
        };
        SetWindowSubclass(hwnd, handler, 1, 0);
        try
        {
            AppWindow.SetIcon(Path.Combine(Library.Assets, "Ouzen.ico"));
        }
        catch (Exception ex) { Program.Log("Icon " + ex.Message); }
        try
        {
            var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
            double scale = GetDpiForWindow(hwnd) / 96d;
            var width = Math.Min((int)(1460 * scale), area.Width - 24);
            var height = Math.Min((int)(910 * scale), area.Height - 22);
            AppWindow.MoveAndResize(new RectInt32(area.X + (area.Width - width) / 2, area.Y + (area.Height - height) / 2, width, height));
            if (AppWindow.Presenter is OverlappedPresenter pres)
            {
                pres.PreferredMinimumWidth = Math.Min((int)(800 * scale), width);
                pres.PreferredMinimumHeight = Math.Min((int)(520 * scale), height);
            }
        }
        catch (Exception ex) { Program.Log("Window sizing " + ex.Message); }
        Find<Button>("Toggle").Click += (_, _) => Run(async () => { S["compact"] = !collapsed; await Save(); });
        vm.Redraw += () => { delay.Stop(); search.Text = ""; tab = ""; selectedId = ""; undo.Clear(); redo.Clear(); scroll.ChangeView(null, 0, null, true); Draw(); };
        search.TextChanged += (_, _) => { if (ready && !rendering) { delay.Stop(); delay.Start(); } };
        delay.Tick += (_, _) =>
        {
            delay.Stop();
            if (search.Text.Trim() == vm.Query)
                return;
            vm.Query = search.Text.Trim();
            if (vm.Page is not ("walls" or "widgets" or "themes" or "groups" or "dock"))
                vm.Page = "walls";
            Draw();
        };
        layoutDelay.Tick += (_, _) => { layoutDelay.Stop(); Draw(); };
        root.SizeChanged += (_, e) =>
        {
            var newBucket = (int)e.NewSize.Width / 80;
            if (ready && bucket != newBucket && (vm.Page == "walls" || collapsed != (S.B("compact") || e.NewSize.Width < 1160)))
            {
                bucket = newBucket;
                layoutDelay.Stop();
                layoutDelay.Start();
            }
        };
        try
        {
            root.AllowDrop = true;
        }
        catch (Exception ex) { Program.Log("Drag and drop " + ex.Message); }
        root.DragOver += (_, e) => { if (e.DataView.Contains(StandardDataFormats.StorageItems)) e.AcceptedOperation = DataPackageOperation.Copy; };
        root.Drop += (_, e) =>
        {
            if (busy || closed || !e.DataView.Contains(StandardDataFormats.StorageItems))
                return;
            var def = e.GetDeferral();
            var data = e.DataView;
            Run(async () => { try { var files = await data.GetStorageItemsAsync(); await OnDrop(files); } finally { def.Complete(); } });
        };
        polling.Tick += async (_, _) => await Poll();
        Closed += (_, _) => { closed = true; polling.Stop(); delay.Stop(); layoutDelay.Stop(); ReleaseMetrics(); vm.DisposeLibrary(); };
        AppWindow.Closing += (_, e) =>
        {
            if (ready && !willExit && !S.B("tray", true) && File.Exists(Path.Combine(Library.Root, "running.lock")))
            {
                e.Cancel = true;
                Run(async () => { if (!S.B("confirmExit", true) || await Confirm(L("Exit Ouzen and restore Windows settings?", "الخروج واستعادة إعدادات ويندوز؟"))) await ExitAll(); });
            }
        };
        root.Loaded += Start;
        root.Background = Brush("#191C24");
        rail.Background = Brush("#222630");
        inspector.Visibility = Visibility.Collapsed;
        items.Children.Add(new ProgressRing { IsActive = true, Width = 40, Height = 40, Margin = new Thickness(20) });
    }
    async void Start(object sender, RoutedEventArgs args)
    {
        root.Loaded -= Start;
        try
        {
            Program.Log("Connecting to engine");
            await vm.Read(true);
            if (closed)
                return;
            ready = true;
            Draw();
            if (!Program.Ready())
            {
                willExit = true;
                Close();
                return;
            }
            await Seed();
            if (closed)
                return;
            if (vm.Page is "walls" or "home")
                Draw();
            Program.Log("Library ready, " + vm.Walls.Count + " entries");
            if (db.Recovery != null)
                Warn(L("An unreadable library was backed up under Recovery. Your original media is unchanged.", "حُفظت نسخة من المكتبة التالفة في مجلد Recovery. ملفاتك الأصلية لم تتغيّر."));
            if (S.B("autoUpdates") && S.S("feed").Length > 0)
                await CheckUpdate(false);
        }
        catch (Exception e) { Program.Log(e.ToString()); if (closed) return; if (!Program.Launched && Program.Supervised) { willExit = true; Close(); return; } Warn(e.Message); if (!ready) { items.Children.Clear(); items.Children.Add(Btn(L("Reconnect", "إعادة الاتصال"), async () => { await vm.Read(true); ready = true; Draw(); await Seed(); Draw(); }, true)); } }
    }
    async Task ExitAll()
    {
        willExit = true;
        try
        {
            await Pipe.Ask(new() { { "cmd", "exit" } });
        }
        catch { willExit = false; throw; }
        if (!closed)
            Close();
    }
    void Go(string page, bool remember = true)
    {
        if (!ready || busy || closed || modal)
            return;
        if (remember && page != vm.Page)
        {
            if (backStack.Count >= 64)
                backStack.Clear();
            backStack.Push(vm.Page);
        }
        delay.Stop();
        vm.NavigateCommand.Execute(page);
    }
    async void ReleaseMetrics()
    {
        if (!requestedMetrics)
            return;
        requestedMetrics = false;
        try
        {
            await Pipe.Ask(new() { { "cmd", "idle" } });
        }
        catch { }
    }
    void SchedulePolling(bool immediate)
    {
        polling.Stop();
        bool monitor = vm.Page is "home" or "monitor" || S.B("history");
        if (closed || minimized || !monitor)
            ReleaseMetrics();
        if (closed || (minimized && !S.B("history")) || (!monitor && vm.Page != "walls"))
            return;
        polling.Interval = TimeSpan.FromSeconds(monitor ? Math.Clamp(S.I("rate", 2), 1, 30) : 8);
        polling.Start();
        if (immediate && monitor)
            _ = Poll();
    }
    async void Run(Func<Task> operation)
    {
        if (busy || closed)
            return;
        busy = true;
        try
        {
            await operation();
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { if (!closed) { if (ready) Draw(); Warn(e.Message); } }
        finally { busy = false; }
    }
    void Warn(string text, bool success = false)
    {
        if (closed)
            return;
        banner.Message = text;
        banner.Severity = success ? InfoBarSeverity.Success : InfoBarSeverity.Warning;
        banner.IsOpen = !string.IsNullOrEmpty(text);
    }
    async Task Save(Obj? change = null, bool redraw = true)
    {
        await vm.Change("save", change);
        if (redraw)
            Draw();
        if (vm.Warning.Length > 0)
            Warn(vm.Warning);
    }
    async Task Command(string cmd, bool value = false)
    {
        await vm.Change(cmd, null, value);
        Draw();
    }
    async Task Refresh()
    {
        await vm.Read(true);
        optionsId = "";
        Draw();
    }
    void Draw()
    {
        if (!ready || rendering || closed)
            return;
        rendering = true;
        try
        {
            polling.Stop();
            liveCards.Clear();
            plot = null;
            banner.IsOpen = false;
            foreach (var p in new[] { nav, foot, heading, items, details, quick })
                p.Children.Clear();
            brand.Children.Clear();
            collapsed = S.B("compact") || root.ActualWidth < 1160;
            light = S.S("appearance") == "light" || S.S("appearance") == "system" && Application.Current.RequestedTheme == ApplicationTheme.Light;
            zoom = Math.Clamp(S.I("scale", 100), 85, 135) / 100d;
            accent = ValidColor(S.S("accent")) ? S.S("accent") : "#287EFF";
            surface = light ? "#FFFFFF" : "#252932";
            border = light ? "#D5D9E2" : "#373C46";
            muted = light ? "#545C6B" : "#A9AFBA";
            fg = light ? "#181B21" : "#F4F5F7";
            elevated = light ? "#E7EDF8" : "#2D313B";
            root.RequestedTheme = light ? ElementTheme.Light : ElementTheme.Dark;
            root.FlowDirection = Ar ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            root.Language = Ar ? "ar" : "en-US";
            root.ColumnDefinitions[0].Width = new GridLength(collapsed ? 68 : 222);
            root.Background = Brush(light ? "#F3F5F9" : "#191C24");
            rail.Background = Brush(light ? "#E9EDF4" : "#222630");
            try
            {
                if (AppWindowTitleBar.IsCustomizationSupported())
                {
                    var t = AppWindow.TitleBar;
                    t.BackgroundColor = Colour(light ? "#F3F5F9" : "#191C24");
                    t.ButtonBackgroundColor = t.BackgroundColor;
                    t.ForegroundColor = Colour(fg);
                    t.ButtonForegroundColor = Colour(fg);
                }
            }
            catch (Exception ex) { Program.Log("Title bar " + ex.Message); }
            inspector.Background = Brush(surface);
            inspector.BorderBrush = Brush(border);
            inspector.Visibility = Visibility.Collapsed;
            inspector.Width = root.ActualWidth < 1000 ? 248 : 286;
            var name = Stack(2);
            name.Children.Add(Txt("Ouzen Desktop", 16, true));
            name.Children.Add(Txt("Your Desktop, Your Rules.", 11, false, muted));
            var row = Row(10);
            row.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(Picture(Path.Combine(Library.Assets, "Ouzen.png"), 36, 36));
            if (!collapsed)
                row.Children.Add(name);
            brand.Children.Add(row);
            string[] labels = Ar ? ["الرئيسية", "الخلفيات", "الويدجت", "شريط التطبيقات", "تنظيم سطح المكتب", "الثيمات", "التخصيص", "الأوضاع الذكية", "مراقبة النظام", "الإعدادات", "حول البرنامج"] :
             ["Home", "Wallpapers", "Widgets", "Dock", "Desktop organization", "Themes", "Personalization", "Smart profiles", "System monitor", "Settings", "About"];
            string[] icons = ["\uE80F", "\uEB9F", "\uECA5", "\uE7F4", "\uE8B7", "\uE790", "\uE771", "\uE945", "\uE9D9", "\uE713", "\uE946"];
            for (int i = 0; i < labels.Length; i++)
            {
                var page = Program.Pages[i];
                var selected = page == vm.Page;
                var b = IconBtn(icons[i], labels[i], () => Go(page), !collapsed);
                b.Height = 43;
                b.HorizontalAlignment = HorizontalAlignment.Stretch;
                b.HorizontalContentAlignment = collapsed ? HorizontalAlignment.Center : HorizontalAlignment.Left;
                b.Background = selected ? Brush(light ? "#CFE1FF" : "#2D4568") : Brush("#000000", 0);
                b.BorderBrush = Brush(accent);
                b.BorderThickness = selected ? new Thickness(3, 0, 0, 0) : new Thickness(0);
                if (i == 10)
                {
                    foot.Children.Add(Txt("v1.0.2", 11, false, muted));
                    foot.Children.Add(IconBtn("\uE895", L("Check for updates", "التحقق من التحديثات"), () => Run(() => CheckUpdate(true)), !collapsed));
                }
                (i == 10 ? foot : nav).Children.Add(b);
            }
            search.PlaceholderText = vm.Page == "walls" ? L("Search wallpapers…", "ابحث عن خلفية…") : L("Search library…", "بحث في المكتبة…");
            search.Background = Brush(elevated);
            search.BorderBrush = Brush(border);
            ToolTipService.SetToolTip(Find<Button>("Toggle"), L("Collapse sidebar", "طي القائمة"));
            if (backStack.Count > 0)
                quick.Children.Add(IconBtn(Ar ? "\uE76C" : "\uE72B", L("Back", "رجوع"), () => { if (!busy && !modal && backStack.Count > 0) Go(backStack.Pop(), false); }));
            quick.Children.Add(IconBtn("\uE72C", L("Refresh", "تحديث"), () => Run(Refresh)));
            quick.Children.Add(IconBtn(S.B("pause") ? "\uE768" : "\uE769", L("Pause / play live wallpapers", "إيقاف أو تشغيل الخلفيات المتحركة"), () => Run(async () => { S["pause"] = !S.B("pause"); await Save(); })));
            quick.Children.Add(IconBtn("\uE713", labels[9], () => Go("settings")));
            if (vm.Page != "walls")
                heading.Children.Add(Txt(labels[Math.Max(0, Array.IndexOf(Program.Pages, vm.Page))], 23, true));
            switch (vm.Page)
            {
                case "walls":
                    WallPage();
                    break;
                case "home":
                    Dashboard();
                    break;
                case "widgets":
                case "dock":
                case "groups":
                    Panels();
                    break;
                case "themes":
                    Themes();
                    break;
                case "personal":
                    Personalize();
                    break;
                case "profiles":
                    Profiles();
                    break;
                case "monitor":
                    Monitor();
                    break;
                case "settings":
                    Settings();
                    break;
                case "about":
                    About();
                    break;
            }
            if (vm.Safe)
                Warn(L("Safe mode is active. Use Settings to resume.", "الوضع الآمن مفعّل. يمكنك إيقافه من الإعدادات."));
            else if (vm.Warning.Length > 0)
                Warn(vm.Warning);
            SchedulePolling(true);
        }
        catch (Exception e) { Program.Log(e.ToString()); if (!Program.Launched && Program.Supervised) throw; Warn(e.Message); }
        finally { rendering = false; }
    }
}
