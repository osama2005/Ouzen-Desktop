using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Input;
using ThemeSettings = Microsoft.UI.System.ThemeSettings;
using Windows.UI.ViewManagement;

namespace Ouzen;

internal sealed partial class MainWindow
{
    Grid? captionBand, topDragLeft, topDragRight;
    StackPanel? topBrand;
    Button? winMinBtn, winMaxBtn, winCloseBtn, topQuickSearchBtn;
    FontIcon? winMinGlyph, winMaxGlyph, winCloseGlyph;
    TextBlock? captionTitle, captionRouteText;
    Border? captionRoutePill, topChromeDivider;
    Image? captionLogo;
    ThemeSettings? titleAccessibility;
    bool captionContrastSubscribed, captionContrastMessageAvailable, captionContrastRefreshPending;
    bool captionAttached, captionMetricsPending;
    bool captionActive = true;
    string? appliedCaptionPalette;
    string? captionModeDiagnostic;
    long lastTitlePressTick;

    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern nint SendMessageW(nint hWnd, uint msg, nint wParam, nint lParam);
    [DllImport("user32.dll")] static extern bool PostMessageW(nint hWnd, uint msg, nint wParam, nint lParam);
    [DllImport("user32.dll")] static extern uint GetMessagePos();
    [DllImport("user32.dll")] static extern bool ShowWindow(nint hWnd, int nCmdShow);
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint hWnd, out RECT rect);
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }

    void ReportCaptionMode(string mode, string reason)
    {
        string next = $"Caption mode={mode} reason={reason}";
        if (captionModeDiagnostic == next) return;
        captionModeDiagnostic = next;
        Program.Log(next);
    }

    void InitializeWindowChrome()
    {
        try
        {
            captionBand = Find<Grid>("TopBar");
            topBrand = Find<StackPanel>("TopBrand");
            topDragLeft = Find<Grid>("TopDragLeft");
            topDragRight = Find<Grid>("TopDragRight");
            captionLogo = Find<Image>("TopLogo");
            captionTitle = Find<TextBlock>("TopTitle");
            captionRoutePill = Find<Border>("TopRoutePill");
            captionRouteText = Find<TextBlock>("TopRouteText");
            topQuickSearchBtn = Find<Button>("TopQuickSearchBtn");
            topChromeDivider = Find<Border>("TopChromeDivider");
            winMinBtn = Find<Button>("WinMinBtn");
            winMaxBtn = Find<Button>("WinMaxBtn");
            winCloseBtn = Find<Button>("WinCloseBtn");
            winMinGlyph = Find<FontIcon>("WinMinGlyph");
            winMaxGlyph = Find<FontIcon>("WinMaxGlyph");
            winCloseGlyph = Find<FontIcon>("WinCloseGlyph");

            string logoPath = Path.Combine(Library.Assets, "Ouzen.png");
            if (File.Exists(logoPath) && captionLogo != null)
            {
                captionLogo.Source = new BitmapImage(new Uri(Path.GetFullPath(logoPath))) { DecodePixelWidth = 64 };
            }

            if (topQuickSearchBtn != null)
            {
                topQuickSearchBtn.Click += (_, _) => { if (ready && !busy && !modal && !closed) _ = OpenQuickSearch(); };
                Tip(topQuickSearchBtn, L("Quick search (Ctrl+K)", "بحث سريع (Ctrl+K)"));
            }

            if (winMinBtn != null)
            {
                winMinBtn.Click += (_, _) =>
                {
                    if (AppWindow.Presenter is OverlappedPresenter p) p.Minimize();
                    else ShowWindow(hwnd, 6 /* SW_MINIMIZE */);
                };
                AttachChromeHover(winMinBtn, winMinGlyph, false);
            }
            if (winMaxBtn != null)
            {
                winMaxBtn.Click += (_, _) => ToggleWindowMaximize();
                AttachChromeHover(winMaxBtn, winMaxGlyph, false);
            }
            if (winCloseBtn != null)
            {
                // Route through WM_CLOSE so AppWindow.Closing always enforces tray/confirmExit/busy/modal/organizer checks.
                winCloseBtn.Click += (_, _) => PostMessageW(hwnd, 0x0010 /* WM_CLOSE */, 0, 0);
                AttachChromeHover(winCloseBtn, winCloseGlyph, true);
            }

            // Native borderless frame drag & double-click maximize on top bar chrome regions.
            void AttachDrag(UIElement el)
            {
                el.PointerPressed += (_, e) =>
                {
                    var pt = e.GetCurrentPoint(el);
                    if (!pt.Properties.IsLeftButtonPressed) return;
                    long now = Environment.TickCount64;
                    if (now - lastTitlePressTick <= 320)
                    {
                        lastTitlePressTick = 0;
                        ToggleWindowMaximize();
                        e.Handled = true;
                        return;
                    }
                    lastTitlePressTick = now;
                    ReleaseCapture();
                    nint pos = (nint)(int)GetMessagePos();
                    SendMessageW(hwnd, 0x00A1 /* WM_NCLBUTTONDOWN */, 2 /* HTCAPTION */, pos);
                };
                el.DoubleTapped += (_, e) =>
                {
                    lastTitlePressTick = 0;
                    ToggleWindowMaximize();
                    e.Handled = true;
                };
            }
            if (topBrand != null) AttachDrag(topBrand);
            if (topDragLeft != null) AttachDrag(topDragLeft);
            if (topDragRight != null) AttachDrag(topDragRight);

            // Switch native window chrome to borderless overlapped frame while retaining resize borders & snap.
            try
            {
                if (AppWindow.Presenter is OverlappedPresenter presenter)
                {
                    presenter.SetBorderAndTitleBar(true, false);
                    captionAttached = true;
                    ReportCaptionMode("in-app", "overlapped-borderless");
                }
                else
                {
                    ReportCaptionMode("system", "presenter-unavailable");
                }
            }
            catch (Exception ex)
            {
                Program.Log($"In-app borderless title bar {ex.GetType().Name} 0x{ex.HResult:X8}: {ex.Message}");
                ReportCaptionMode("system", "borderless-api-error");
            }

            try
            {
                titleAccessibility = ThemeSettings.CreateForWindowId(AppWindow.Id);
                titleAccessibility.Changed += CaptionHighContrastChanged;
                captionContrastSubscribed = true;
            }
            catch (Exception ex)
            {
                Program.Log($"Caption contrast notification {ex.GetType().Name} 0x{ex.HResult:X8}: {ex.Message}");
            }

            AppWindow.Changed += CaptionWindowChanged;
            Activated += CaptionActivationChanged;
            Closed += (_, _) =>
            {
                if (captionContrastSubscribed && titleAccessibility != null)
                    titleAccessibility.Changed -= CaptionHighContrastChanged;
                titleAccessibility = null;
                AppWindow.Changed -= CaptionWindowChanged;
                Activated -= CaptionActivationChanged;
            };
            UpdateNativeTitleBar();
        }
        catch (Exception ex)
        {
            Program.Log($"Window chrome initialization {ex.GetType().Name} 0x{ex.HResult:X8}: {ex.Message}");
            ReportCaptionMode("system", "initialization-error");
        }
    }

    void ToggleWindowMaximize()
    {
        if (AppWindow.Presenter is OverlappedPresenter p)
        {
            if (p.State == OverlappedPresenterState.Maximized) p.Restore();
            else p.Maximize();
        }
        SyncMaximizeGlyph();
    }

    void SyncMaximizeGlyph()
    {
        if (winMaxBtn == null || winMaxGlyph == null) return;
        bool maximized = AppWindow.Presenter is OverlappedPresenter p && p.State == OverlappedPresenterState.Maximized;
        winMaxGlyph.Glyph = maximized ? "\uE923" : "\uE922";
        Tip(winMaxBtn, maximized ? L("Restore", "استعادة") : L("Maximize", "تكبير"));
    }

    void AttachChromeHover(Button btn, FontIcon? glyph, bool isClose)
    {
        btn.PointerEntered += (_, _) =>
        {
            btn.Background = isClose ? Brush("#E5484D", 235) : Brush(light ? "#000000" : "#FFFFFF", 28);
            if (glyph != null) glyph.Foreground = isClose ? Brush("#FFFFFF") : Brush(fg);
        };
        btn.PointerExited += (_, _) =>
        {
            btn.Background = Brush("#000000", 0);
            if (glyph != null) glyph.Foreground = Brush(light ? fg : "#D4DCE9");
        };
        btn.PointerPressed += (_, _) =>
        {
            btn.Background = isClose ? Brush("#C9363B", 245) : Brush(light ? "#000000" : "#FFFFFF", 42);
        };
    }

    bool? ReadCaptionHighContrast()
    {
        if (!captionContrastSubscribed && !captionContrastMessageAvailable) return null;
        try { if (titleAccessibility != null) return titleAccessibility.HighContrast; }
        catch (Exception ex) { Program.Log($"Caption ThemeSettings read {ex.GetType().Name} 0x{ex.HResult:X8}: {ex.Message}"); }
        try { return new AccessibilitySettings().HighContrast; }
        catch (Exception ex) { Program.Log($"Caption contrast read {ex.GetType().Name} 0x{ex.HResult:X8}: {ex.Message}"); return null; }
    }

    void CaptionHighContrastChanged(ThemeSettings sender, object args) => QueueCaptionContrastRefresh();
    void CaptionSystemColorsChanged()
    {
        if (captionContrastMessageAvailable && !captionContrastSubscribed) QueueCaptionContrastRefresh();
    }
    void QueueCaptionContrastRefresh()
    {
        if (closed || captionContrastRefreshPending) return;
        captionContrastRefreshPending = true;
        if (!DispatcherQueue.TryEnqueue(() =>
        {
            captionContrastRefreshPending = false;
            if (!closed) { UpdateNativeTitleBar(); if (ready) Draw(); }
        })) captionContrastRefreshPending = false;
    }

    void CaptionWindowChanged(AppWindow sender, AppWindowChangedEventArgs args) => QueueCaptionMetrics();
    void CaptionActivationChanged(object sender, WindowActivatedEventArgs args)
    {
        captionActive = args.WindowActivationState != WindowActivationState.Deactivated;
        if (!closed) UpdateNativeTitleBar();
    }
    void QueueCaptionMetrics()
    {
        if (captionMetricsPending || closed) return;
        captionMetricsPending = true;
        if (!DispatcherQueue.TryEnqueue(() =>
        {
            captionMetricsPending = false;
            if (!closed) SyncMaximizeGlyph();
        })) captionMetricsPending = false;
    }

    bool HandleTopEdgeResizeHitTest(nint lParam, out nint result)
    {
        result = 0;
        if (!captionAttached) return false;
        if (AppWindow.Presenter is OverlappedPresenter p && p.State == OverlappedPresenterState.Maximized)
            return false;
        int screenX = (short)(lParam.ToInt64() & 0xFFFF);
        int screenY = (short)((lParam.ToInt64() >> 16) & 0xFFFF);
        if (!GetWindowRect(hwnd, out var rect)) return false;
        double scale = Math.Max(1d, GetDpiForWindow(hwnd) / 96d);
        int borderY = (int)Math.Ceiling(5 * scale);
        int cornerX = (int)Math.Ceiling(10 * scale);
        if (screenY >= rect.Top && screenY < rect.Top + borderY && screenX >= rect.Left && screenX <= rect.Right)
        {
            if (screenX < rect.Left + cornerX) result = 13; // HTTOPLEFT
            else if (screenX > rect.Right - cornerX) result = 14; // HTTOPRIGHT
            else result = 12; // HTTOP
            return true;
        }
        return false;
    }

    void UpdateNativeTitleBar()
    {
        if (captionBand == null) return;
        try
        {
            // Keep reading order responsive: Arabic places Brand on right, Min/Max/Close on left.
            captionBand.FlowDirection = Reading;
            captionBand.Padding = Ar ? new Thickness(8, 0, 14, 0) : new Thickness(14, 0, 8, 0);
            if (topBrand != null) topBrand.FlowDirection = Reading;

            string barFill = captionActive
                ? (light ? Tint(Palette.Surface, "#FFFFFF", .16) : Tint(Palette.Background, Palette.Surface, .42))
                : (light ? Tint(Palette.Background, "#000000", .03) : Tint(Palette.Background, "#000000", .16));
            string barBorder = Tint(Palette.Border, WorkspaceAccent, light ? .06 : .14);
            string ink = light ? fg : "#F2F6FC";
            string chromeInk = light ? fg : "#D4DCE9";

            string key = $"{barFill}|{barBorder}|{ink}|{RailHighlight}|{Ar}|{captionActive}|{vm.Page}|{AppearanceStyle.S("arabicTypeface")}|{light}";
            if (appliedCaptionPalette == key)
            {
                SyncMaximizeGlyph();
                return;
            }

            captionBand.Background = Brush(barFill, light ? (byte)238 : (byte)228);
            captionBand.BorderBrush = Brush(barBorder, 195);
            if (captionTitle != null)
                captionTitle.Foreground = Brush(ink);

            if (captionRoutePill != null && captionRouteText != null)
            {
                string routeLabel = RouteCaption(vm.Page);
                captionRouteText.Text = routeLabel;
                captionRouteText.Foreground = Brush(RailHighlight);
                captionRouteText.FontFamily = ReadingFont(true);
                captionRoutePill.Background = Brush(Tint(barFill, RailHighlight, .16), 210);
                captionRoutePill.BorderBrush = Brush(RailHighlight, 110);
                captionRoutePill.Visibility = string.IsNullOrWhiteSpace(routeLabel) ? Visibility.Collapsed : Visibility.Visible;
            }

            if (topQuickSearchBtn != null)
            {
                topQuickSearchBtn.Background = Brush(elevated, 210);
                topQuickSearchBtn.BorderBrush = Brush(border, 200);
                if (topQuickSearchBtn.Content is TextBlock kbd)
                    kbd.Foreground = Brush(muted);
                Tip(topQuickSearchBtn, L("Quick search (Ctrl+K)", "بحث سريع (Ctrl+K)"));
            }
            if (topChromeDivider != null)
                topChromeDivider.Background = Brush(border, 190);
            if (winMinGlyph != null) winMinGlyph.Foreground = Brush(chromeInk);
            if (winMaxGlyph != null) winMaxGlyph.Foreground = Brush(chromeInk);
            if (winCloseGlyph != null) winCloseGlyph.Foreground = Brush(chromeInk);
            if (winMinBtn != null) Tip(winMinBtn, L("Minimize", "تصغير"));
            if (winCloseBtn != null) Tip(winCloseBtn, L("Close", "إغلاق"));
            SyncMaximizeGlyph();

            AutomationProperties.SetName(captionBand, L("Ouzen Desktop title bar", "شريط عنوان أوزن"));
            appliedCaptionPalette = key;
        }
        catch (Exception ex)
        {
            Program.Log($"In-app title bar update {ex.GetType().Name}: {ex.Message}");
        }
    }
}
