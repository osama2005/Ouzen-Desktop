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
    FlowDirection Reading => Ar ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
    bool widgetEditor;
    bool ready, busy, rendering, closed, refreshing, light, collapsed, modal, willExit;
    bool minimized, requestedMetrics;
    const double AutoSidebarWidth = 850;
    static bool SidebarCollapsed(double width, bool compact, bool allowNarrowExpansion)
        => compact || (width < AutoSidebarWidth && !allowNarrowExpansion);
    bool SidebarCollapsed(double width) => SidebarCollapsed(width,AppearanceStyle.B("compact"),AppearanceStyle.B("expandSidebarOnNarrow"));
    readonly Stack<string> backStack = new();
    readonly DispatcherTimer layoutDelay = new() { Interval = TimeSpan.FromMilliseconds(120) };
    int bucket = -1;
    string accent = "#5CC8FF", surface = "#161E2D", border = "#2B3950", muted = "#9BA9BF", fg = "#F2F6FC", elevated = "#1E283B";
    string tab = ""; double zoom = 1;
    double WidthAvailable => CanvasWidth;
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
        InitializeOrganizerInline();
        handler = (h, m, w, l, id, data) =>
        {
            // Top 5px borderless resize handle when not maximized.
            if (m == 0x0084 /* WM_NCHITTEST */ && HandleTopEdgeResizeHitTest(l, out nint hit))
                return hit;
            // A hosted test desktop can be 1024 pixels wide. Let the test size its own
            // window beyond that work area, without changing display or DPI settings.
            if (m == 0x0024 && l != 0 && CheckLibrary)
            {
                var result = DefSubclassProc(h,m,w,l);
                Marshal.WriteInt32(l,32,4096);
                Marshal.WriteInt32(l,36,4096);
                return result;
            }
            if (Program.ReleaseMessage != 0 && m == Program.ReleaseMessage)
            {
                DispatcherQueue.TryEnqueue(() => { if(ready && !closed) _=ReleaseNotice(false); });
                return 0;
            }
            if (Program.NavMessage != 0 && m == Program.NavMessage && w >= 0 && w < Program.Pages.Length)
            {
                DispatcherQueue.TryEnqueue(() => Go(Program.Pages[(int)w]));
                return 0;
            }
            // Supported broadcasts for the native contrast-monitor fallback.
            // WM_SETTINGCHANGE, WM_SYSCOLORCHANGE, WM_THEMECHANGED: do not
            // intercept or alter normal Windows handling of these messages.
            if (m is 0x001A or 0x0015 or 0x031A)
                CaptionSystemColorsChanged();
            if (m == 5 && minimized != (w == 1))
            {
                minimized = w == 1;
                if(minimized)HideOrganizerInline();
                DispatcherQueue.TryEnqueue(() => { if (!closed && ready) SchedulePolling(true); });
            }
            return DefSubclassProc(h, m, w, l);
        };
        captionContrastMessageAvailable=SetWindowSubclass(hwnd, handler, 1, 0);
        try
        {
            AppWindow.SetIcon(Path.Combine(Library.Assets, "Ouzen.ico"));
        }
        catch (Exception ex) { Program.Log("Icon " + ex.Message); }
        try
        {
            var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
            double scale = GetDpiForWindow(hwnd) / 96d;
            var width = Math.Min((int)(1552 * scale), area.Width - 24);
            var height = Math.Min((int)(880 * scale), area.Height - 22);
            if (CheckLibrary)
            {
                width = 1552;
                height = 872;
            }
            AppWindow.MoveAndResize(new RectInt32(area.X + (area.Width - width) / 2, area.Y + (area.Height - height) / 2, width, height));
            if (AppWindow.Presenter is OverlappedPresenter pres)
            {
                pres.PreferredMinimumWidth = Math.Min((int)(800 * scale), width);
                pres.PreferredMinimumHeight = Math.Min((int)(520 * scale), height);
            }
        }
        catch (Exception ex) { Program.Log("Window sizing " + ex.Message); }
        InitializeWindowChrome();
        vm.Redraw += () => { ResetWindowsAccentIntent(); delay.Stop(); search.Text = ""; tab = ""; widgetEditor=false; wallDetail=false; selectedId = ""; undo.Clear(); redo.Clear(); scroll.ChangeView(null, 0, null, true); Draw(); };
        search.TextChanged += (_, _) => { if (ready && !rendering) { delay.Stop(); delay.Start(); } };
        delay.Tick += (_, _) =>
        {
            delay.Stop();
            if(vm.Page=="files"){FileFilterChanged(search.Text.Trim());return;}
            if(vm.Page=="settings"){SearchSettingsFromToolbar(search.Text.Trim());return;}
            if (search.Text.Trim() == vm.Query)
                return;
            vm.Query = search.Text.Trim();
            wallDetail=false;
            offset = 0;
            if(vm.Page=="widgets")widgetEditor=false;
            if (vm.Page is not ("walls" or "widgets" or "themes" or "groups" or "dock"))
                vm.Page = "walls";
            Draw();
        };
        layoutDelay.Tick += (_, _) => { layoutDelay.Stop(); Draw(); };
        root.SizeChanged += (_, e) =>
        {
            var newBucket = HashCode.Combine((int)e.NewSize.Width / 20, (int)e.NewSize.Height / 20, e.NewSize.Width < 1350);
            if (ready && bucket != newBucket)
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
        root.DragOver += (_, e) => { if (vm.Page!="files"&&e.DataView.Contains(StandardDataFormats.StorageItems)) e.AcceptedOperation = DataPackageOperation.Copy; };
        root.Drop += (_, e) =>
        {
            if (vm.Page=="files" || busy || closed || !e.DataView.Contains(StandardDataFormats.StorageItems))
                return;
            var def = e.GetDeferral();
            var data = e.DataView;
            Run(async () => { try { var files = await data.GetStorageItemsAsync(); await OnDrop(files); } finally { def.Complete(); } });
        };
        polling.Tick += async (_, _) => await Poll();
        Closed += (_, _) => { closed = true; ReleaseOrganizerInline(); polling.Stop(); delay.Stop(); layoutDelay.Stop(); ReleaseMetrics(); CloseFileManager(); vm.DisposeLibrary(); };
        AppWindow.Closing += (_, e) =>
        {
            // The native tray's Exit removes running.lock before asking this
            // installation's interface to close. Never turn that into a second Exit.
            if (!ready || willExit || !File.Exists(Path.Combine(Library.Root, "running.lock")))
                return;
            e.Cancel = true;
            if (busy || modal || fileBusy)
            {
                if (!modal) Warn(L("Wait for the current action to finish, then close the window.", "انتظر اكتمال العملية الحالية ثم أغلق النافذة."));
                return;
            }
            Run(async () =>
            {
                if (!S.B("tray", true))
                {
                    if (!S.B("confirmExit", true) || await Confirm(L("Exit Ouzen? Still wallpapers will remain. Live wallpapers and temporary desktop changes will stop.", "الخروج من أوزن؟ ستبقى الخلفيات الثابتة، وتتوقف الخلفيات المتحركة وتُستعاد تغييرات سطح المكتب المؤقتة.")))
                        await ExitAll();
                    return;
                }
                bool icon = false;
                try { icon = (await Pipe.Ask(new() { { "cmd", "trayStatus" } })).B("available"); }
                catch (Exception ex) { Program.Log("Tray availability " + ex.Message); }
                if (!icon && !await Confirm(L("The notification icon is unavailable. Close the interface anyway? You can reopen Ouzen from the Start menu or shortcut.", "أيقونة أوزن بجوار الساعة غير متاحة. هل تريد إغلاق الواجهة رغم ذلك؟ يمكنك إعادة فتح أوزن من قائمة ابدأ أو الاختصار.")))
                    return;
                // Close only WinUI; the native engine, widgets, and organizer survive.
                if(!await PrepareOrganizerInlineClose())return;
                willExit = true;
                Close();
            });
        };
        RegisterShortcuts();
        root.Loaded += Start;
        root.Background = Brush("#0E1117");
        rail.Background = Brush("#141B27");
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
            if (closed)
                return;
            Program.Log("Library ready, " + db.Count() + " entries");
            _ = ReleaseNotice(false,true);
            if (CheckLibrary && Environment.GetEnvironmentVariable("OUZEN_CHECK_WORKSPACE")=="1") await CheckWorkspaceAsync();
            else if (CheckLibrary) await CheckLibraryAsync();
            if (db.Recovery != null)
                Warn(L("An unreadable library was backed up under Recovery. Your original media is unchanged.", "حُفظت نسخة من المكتبة التالفة في مجلد Recovery. ملفاتك الأصلية لم تتغيّر."));
            if (S.B("autoUpdates") && S.S("feed").Length > 0)
                await CheckUpdate(false);
        }
        catch (Exception e) { Program.Log(e.ToString()); if (closed) return; if (!Program.Launched && Program.Supervised) { willExit = true; Close(); return; } Warn(e.Message); if (!ready) { items.Children.Clear(); items.Children.Add(Btn(L("Reconnect", "إعادة الاتصال"), async () => { await vm.Read(true);  ready = true; Draw(); }, true)); } }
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
        if(page=="walls"&&vm.Page=="walls"&&wallDetail){wallDetail=false;JumpTop();return;}
        if (page == "walls" && vm.Page != "walls") gallery = false;
        if (page=="widgets" && vm.Page=="widgets" && widgetEditor) { widgetEditor=false;JumpTop();return; }
        if (remember && page != vm.Page)
        {
            if (backStack.Count >= 64)
                backStack.Clear();
            backStack.Push(vm.Page);
        }
        delay.Stop();
        var started=Stopwatch.GetTimestamp();
        var previous=vm.Page;
        if(previous=="groups"&&page!="groups")HideOrganizerInline();
        if(page=="groups")ResetOrganizerInlineRetry();
        if(previous=="files"&&page!="files")CancelFileLoads();
        vm.NavigateCommand.Execute(page);
        if(previous!=vm.Page) { Transition(started); PlayWorkspaceSound(); }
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
        if (closed || (minimized && !S.B("history")) || (!monitor && vm.Page is not ("walls" or "widgets" or "groups" or "dock")))
            return;
        // Starting/stopping the native organizer is asynchronous and does not
        // change persisted settings. Update its controls without metric demand,
        // manual refresh or a global settings-revision bump.
        polling.Interval = TimeSpan.FromSeconds(monitor ? Math.Clamp(S.I("rate", 2), 1, 30) : vm.Page=="groups" ? 2 : 8);
        polling.Start();
        if (immediate && monitor)
            _ = Poll();
    }
    async void Run(Func<Task> operation)
    {
        if (busy || closed)
            return;
        busy = true;
        ArmOperationIndicator();
        try
        {
            await operation();
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { if (!closed) { if (ready) Draw(); Warn(e.Message); } }
        finally { busy = false; HideOperationIndicator(); }
    }
    void Warn(string text, bool success = false)
    {
        if (closed)
            return;
        RecordQualityEvent(success?"success":"warning",text);
        banner.Message = text;
        banner.Severity = success ? InfoBarSeverity.Success : InfoBarSeverity.Warning;
        banner.IsOpen = !string.IsNullOrEmpty(text);
    }
    async Task Save(Obj? change = null, bool redraw = true,bool applyWallpaper=false)
    {
        await vm.Change("save", change,applyWallpaper:applyWallpaper);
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
        if(vm.Page=="files"){await ReloadFilePanes();return;}
        await vm.Read(true);
        optionsId = "";
        nexusDraft = null;
        nexusDraftRevision = -1;
        nexusDirty = false;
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
            RefreshTimedAppearanceStyle();
            MaintainAppearanceSession();
            SyncAppShortcuts();
            ClearOrganizerInlineSlot();
            liveCards.Clear();
            liveDraw.Clear();
            banner.IsOpen = false;
            refreshQualityEvents=null;
            foreach (var p in new[] { heading, items, details, quick })
                p.Children.Clear();

            collapsed = SidebarCollapsed(root.ActualWidth);
            light = AppearanceStyle.S("appearance","light") == "light" || AppearanceStyle.S("appearance") == "system" && Application.Current.RequestedTheme == ApplicationTheme.Light;
            zoom = Math.Clamp(AppearanceStyle.I("scale", 100), 85, 135) / 100d;
            var palette=Palette;
            accent=S.B("accessContrast")?palette.Accent:LimeTheme.FollowsPalette(PaletteId,AccentPreference)?palette.Accent:AccentPreference;
            (surface,border,muted,fg,elevated)=(palette.Surface,palette.Border,palette.Muted,palette.Text,palette.Elevated);
            UpdateAdaptiveGlass();
            root.RequestedTheme = light ? ElementTheme.Light : ElementTheme.Dark;
            root.FlowDirection = FlowDirection.LeftToRight;
            // Mirror the scrolling viewport and its content together. Mirroring just
            // the child can let WinUI measure an RTL image grid at its natural width.
            scroll.FlowDirection = items.FlowDirection = vm.Page is "walls" or "themes" ? FlowDirection.LeftToRight : Reading;
            ((ScrollViewer)inspector.Child).FlowDirection = details.FlowDirection = banner.FlowDirection = Reading;
            heading.FlowDirection = Reading;
            var workspace=Find<Grid>("WorkspacePanel");
            workspace.Background=Brush("#000000",0);
            workspace.BorderBrush=Brush(border);
            root.Language = Ar ? "ar" : "en-US";

            if (WorkspaceGradients && PaletteId == "glass" && !light)
            {
                var bg = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(1, 1) };
                bg.GradientStops.Add(new GradientStop { Offset = 0, Color = Colour("#0C131F") });
                bg.GradientStops.Add(new GradientStop { Offset = 0.52, Color = Colour("#0E1117") });
                bg.GradientStops.Add(new GradientStop { Offset = 1, Color = Colour("#141222") });
                root.Background = bg;
            }
            else
                root.Background = WorkspaceGradients?WorkspaceVeil(palette.Background,Tint(palette.Background,palette.Surface,.12)):Brush(palette.Background);
            search.FontFamily=InterfaceFont;
            if(shell.Resources["ToggleSwitchFillOn"] is SolidColorBrush onFill)onFill.Color=Colour(WorkspaceAccent);
            if(shell.Resources["ToggleSwitchStrokeOn"] is SolidColorBrush onStroke)onStroke.Color=Colour(WorkspaceAccent);
            if(shell.Resources["ToggleSwitchKnobFillOn"] is SolidColorBrush onKnob)onKnob.Color=Colour(OnFill(WorkspaceAccent));
            UpdateNativeTitleBar();
            inspector.Background = Brush(surface);
            inspector.BorderBrush = Brush(border);
            inspector.Visibility = Visibility.Collapsed;
            DrawNavigation();
            DrawWorkspaceIdentity();
            items.Spacing=WorkspaceContentSpacing;
            switch (vm.Page)
            {
                case "walls":
                    WallPage();
                    break;
                case "home":
                    AddQualityHomeActions();
                    AddFirstRunCard();
                    Dashboard();
                    break;
                case "widgets":
                    Panels();
                    break;
                case "dock":
                    NexusDockPage();
                    break;
                case "groups":
                    PecoFencePage();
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
                case "files":
                    FilePage();
                    break;
            }
            if (vm.Safe)
                Warn(L("Safe mode is active. Use Settings to resume.", "الوضع الآمن مفعّل. يمكنك إيقافه من الإعدادات."));
            else if (vm.Warning.Length > 0)
                Warn(vm.Warning);
            UpdateThemeMotion();
            SchedulePolling(true);
            SyncAppearanceClock();
            SyncAdaptiveMotion();
            if (CheckLibrary) Program.Log("Rendered " + vm.Page);
        }
        catch (Exception e) { Program.Log(e.ToString()); if (!Program.Launched && Program.Supervised) throw; Warn(e.Message); }
        finally { rendering = false; }
    }
}
