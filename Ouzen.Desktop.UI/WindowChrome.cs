using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml.Automation;
using ThemeSettings = Microsoft.UI.System.ThemeSettings;
using Windows.UI.ViewManagement;

namespace Ouzen;

internal sealed partial class MainWindow
{
    // A separate tall title strip, never part of the workspace toolbar.
    // Windows still renders and owns the three caption buttons, snapping,
    // click/double-click, keyboard commands, native animations and dragging.
    Grid? captionBand,captionDrag;
    Button? captionAppearance;
    FontIcon? captionAppearanceGlyph;
    TextBlock? captionAppearanceText;
    ColumnDefinition? captionLeft,captionRight;
    TextBlock? captionTitle,captionRouteText;
    Border? captionRoutePill;
    Image? captionLogo;
    ThemeSettings? titleAccessibility;
    bool captionContrastSubscribed,captionContrastMessageAvailable,captionContrastRefreshPending;
    bool captionAttached,captionMetricsPending,captionUnavailable;
    bool captionActive=true;
    string? appliedCaptionPalette;
    // Capability diagnostics are deliberately mode/reason only; no HWNDs,
    // personal paths, or synthetic test switch. They make the actual native
    // fallback distinguishable from a successfully attached custom caption.
    string? captionModeDiagnostic;
    void ReportCaptionMode(string mode,string reason)
    {
        string next=$"Caption mode={mode} reason={reason}";
        if(captionModeDiagnostic==next)return;
        captionModeDiagnostic=next;
        Program.Log(next);
    }
    Grid CreateWindowChrome(Shell view)
    {
        var outer=new Grid{FlowDirection=FlowDirection.LeftToRight};
        outer.RowDefinitions.Add(new(){Height=GridLength.Auto});
        outer.RowDefinitions.Add(new(){Height=new(1,GridUnitType.Star)});
        captionBand=new Grid{Height=40,Visibility=Visibility.Collapsed,
            Background=Brush("#111514"),BorderBrush=Brush("#38433B"),BorderThickness=new(0,0,0,1),
            FlowDirection=FlowDirection.LeftToRight,RequestedTheme=ElementTheme.Dark};
        captionLeft=new ColumnDefinition{Width=new(16)};
        captionRight=new ColumnDefinition{Width=new(150)};
        captionBand.ColumnDefinitions.Add(captionLeft);
        captionBand.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});
        captionBand.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        captionBand.ColumnDefinitions.Add(captionRight);

        // A dedicated noninteractive drag surface, with a real Button in a
        // distinct adjacent client region. The OS owns its caption insets.
        captionDrag=new Grid{Background=Brush("#000000",0)};
        var identity=new StackPanel{Orientation=Orientation.Horizontal,Spacing=8,HorizontalAlignment=HorizontalAlignment.Left,
            VerticalAlignment=VerticalAlignment.Center,Margin=new(12,0,8,0),IsHitTestVisible=false};
        captionLogo=Picture(Path.Combine(Library.Assets,"Ouzen.png"),26,26);
        captionLogo.Stretch=Stretch.Uniform;
        identity.Children.Add(captionLogo);
        captionTitle=new TextBlock{Text="Ouzen Desktop",FontFamily=new("Segoe UI"),FontSize=17,
            FontWeight=Microsoft.UI.Text.FontWeights.SemiBold,Foreground=Brush(LimeTheme.Foreground),
            VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
        identity.Children.Add(captionTitle);
        captionRouteText=new TextBlock{Text="",FontFamily=new("Segoe UI"),FontSize=11,
            FontWeight=Microsoft.UI.Text.FontWeights.SemiBold,Foreground=Brush(LimeTheme.Accent),
            VerticalAlignment=VerticalAlignment.Center};
        captionRoutePill=new Border{CornerRadius=new(8),Padding=new(8,2,8,2),Margin=new(4,0,0,0),
            BorderThickness=new(1),VerticalAlignment=VerticalAlignment.Center,Child=captionRouteText,Visibility=Visibility.Collapsed};
        identity.Children.Add(captionRoutePill);
        captionDrag.Children.Add(identity);
        Grid.SetColumn(captionDrag,1);
        captionBand.Children.Add(captionDrag);
        captionAppearance=new Button{Height=28,MinHeight=0,Padding=new(11,2,11,2),
            Margin=new(4,0,12,0),CornerRadius=new(7),BorderThickness=new(1),
            VerticalAlignment=VerticalAlignment.Center};
        var controlRow=Row(8);
        captionAppearanceGlyph=new FontIcon{Glyph="\uE9E9",FontSize=17,FontFamily=new("Segoe Fluent Icons, Segoe MDL2 Assets")};
        captionAppearanceText=new TextBlock{Text="Interface appearance",FontSize=15,VerticalAlignment=VerticalAlignment.Center};
        controlRow.Children.Add(captionAppearanceGlyph);controlRow.Children.Add(captionAppearanceText);
        captionAppearance.Content=controlRow;
        captionAppearance.Click+=(_,_)=>{if(ready&&!busy&&!modal&&!closed)OpenAppearanceCenter();};
        AutomationProperties.SetAutomationId(captionAppearance,"Ouzen.Toolbar.Appearance");
        AutomationProperties.SetItemStatus(captionAppearance,L("Custom title bar","شريط عنوان مخصص"));
        Grid.SetColumn(captionAppearance,2);
        captionBand.Children.Add(captionAppearance);
        AutomationProperties.SetName(captionBand,"Ouzen Desktop title bar");
        AutomationProperties.SetAutomationId(captionBand,"Ouzen.Window.Caption");
        outer.Children.Add(captionBand);
        Grid.SetRow(view,1);
        outer.Children.Add(view);
        return outer;
    }

    void InitializeWindowChrome()
    {
        try
        {
            var nativeWindow=AppWindow;
            // Desktop WinUI has no CoreWindow; AccessibilitySettings.HighContrastChanged
            // is specifically unsupported. ThemeSettings is the Windows App SDK
            // desktop event. If this optional subscription fails, the original
            // top-level HWND still receives supported Win32 setting/theme messages.
            // https://learn.microsoft.com/uwp/api/windows.ui.viewmanagement.accessibilitysettings.highcontrastchanged
            try
            {
                titleAccessibility=ThemeSettings.CreateForWindowId(nativeWindow.Id);
                titleAccessibility.Changed+=CaptionHighContrastChanged;
                captionContrastSubscribed=true;
            }
            catch(Exception ex)
            {
                Program.Log($"Caption contrast notification {ex.GetType().Name} 0x{ex.HResult:X8}: {ex.Message}");
            }
            nativeWindow.Changed+=CaptionWindowChanged;
            Activated+=CaptionActivationChanged;
            if(captionBand!=null)captionBand.SizeChanged+=CaptionSizeChanged;
            Closed+=(_,_)=>{
                if(captionContrastSubscribed&&titleAccessibility!=null)
                    titleAccessibility.Changed-=CaptionHighContrastChanged;
                titleAccessibility=null;
                nativeWindow.Changed-=CaptionWindowChanged;
                Activated-=CaptionActivationChanged;
                if(captionBand!=null)captionBand.SizeChanged-=CaptionSizeChanged;
            };
            UpdateNativeTitleBar();
        }
        catch(Exception ex){captionUnavailable=true;Program.Log($"Window chrome initialization {ex.GetType().Name} 0x{ex.HResult:X8}: {ex.Message}");RestoreSystemTitleBar();ReportCaptionMode("system","initialization-error");}
    }

    // The property itself is supported in desktop WinRT; only its old event
    // requires CoreWindow. Never assume high contrast is off if a read fails.
    bool? ReadCaptionHighContrast()
    {
        if(!captionContrastSubscribed&&!captionContrastMessageAvailable)return null;
        try {if(titleAccessibility!=null)return titleAccessibility.HighContrast;}
        catch(Exception ex){Program.Log($"Caption ThemeSettings read {ex.GetType().Name} 0x{ex.HResult:X8}: {ex.Message}");}
        try {return new AccessibilitySettings().HighContrast;}
        catch(Exception ex){Program.Log($"Caption contrast read {ex.GetType().Name} 0x{ex.HResult:X8}: {ex.Message}");return null;}
    }
    void CaptionHighContrastChanged(ThemeSettings sender,object args)=>QueueCaptionContrastRefresh();
    void CaptionSystemColorsChanged()
    {
        if(captionContrastMessageAvailable&&!captionContrastSubscribed)QueueCaptionContrastRefresh();
    }
    void QueueCaptionContrastRefresh()
    {
        if(closed||captionContrastRefreshPending)return;
        captionContrastRefreshPending=true;
        if(!DispatcherQueue.TryEnqueue(()=>{
            captionContrastRefreshPending=false;
            if(!closed){UpdateNativeTitleBar();if(ready)Draw();}
        }))captionContrastRefreshPending=false;
    }
    void CaptionWindowChanged(AppWindow sender,AppWindowChangedEventArgs args)=>QueueCaptionMetrics();
    void CaptionSizeChanged(object sender,SizeChangedEventArgs args)=>QueueCaptionMetrics();
    void CaptionActivationChanged(object sender,WindowActivatedEventArgs args)
    {
        captionActive=args.WindowActivationState!=WindowActivationState.Deactivated;
        QueueCaptionMetrics();
        if(!closed)UpdateNativeTitleBar();
    }
    void QueueCaptionMetrics()
    {
        if(!captionAttached||captionMetricsPending||closed)return;
        captionMetricsPending=true;
        if(!DispatcherQueue.TryEnqueue(()=>{
            captionMetricsPending=false;
            if(!closed&&captionAttached)RefreshCaptionMetrics();
        }))captionMetricsPending=false;
    }
    void RefreshCaptionMetrics()
    {
        try
        {
            if(captionBand==null||captionRight==null||captionLeft==null)return;
            var native=AppWindow.TitleBar;
            double scale=captionBand.XamlRoot?.RasterizationScale??Math.Max(1d,GetDpiForWindow(hwnd)/96d);
            // AppWindow metrics are physical pixels. Both insets are reserved,
            // with no interactive client controls underneath native buttons.
            if(native.Height>0)
            {
                double desired=native.Height/scale;
                if(Math.Abs(captionBand.Height-desired)>.2)captionBand.Height=desired;
            }
            double left=Math.Max(0,native.LeftInset/scale);
            double right=Math.Max(0,native.RightInset/scale);
            if(Math.Abs(captionLeft.Width.Value-left)>.2)captionLeft.Width=new(left);
            if(Math.Abs(captionRight.Width.Value-right)>.2)captionRight.Width=new(right);
            // When the OS draws its own reserved icon, avoid a duplicate.
            if(captionLogo!=null)captionLogo.Visibility=left>8?Visibility.Collapsed:Visibility.Visible;
            if(captionAppearanceText!=null)
                captionAppearanceText.Visibility=captionBand.ActualWidth-left-right<390?Visibility.Collapsed:Visibility.Visible;
        }
        catch(Exception ex){captionUnavailable=true;Program.Log($"Caption metrics {ex.GetType().Name} 0x{ex.HResult:X8}: {ex.Message}");RestoreSystemTitleBar();ReportCaptionMode("system","metrics-error");}
    }
    void RestoreSystemTitleBar()
    {
        bool wasAttached=captionAttached;
        captionAttached=false;
        appliedCaptionPalette=null;
        if(captionBand!=null)captionBand.Visibility=Visibility.Collapsed;
        try{SetTitleBar(null);}catch(Exception ex){Program.Log("System drag restore "+ex.Message);}
        try{ExtendsContentIntoTitleBar=false;}catch(Exception ex){Program.Log("System title restore "+ex.Message);}
        try{if(AppWindowTitleBar.IsCustomizationSupported())AppWindow.TitleBar.ResetToDefault();}
        catch(Exception ex){Program.Log("System title palette reset "+ex.Message);}
        if(wasAttached&&ready&&!closed&&!rendering)DispatcherQueue.TryEnqueue(()=>{if(!closed)Draw();});
    }

    void UpdateNativeTitleBar()
    {
        try
        {
            // Color support is partial on Windows 10. Keep the entire standard
            // caption there (and in high contrast), rather than trapping input
            // under custom controls or losing accessibility colors.
            // The OS build alone cannot prove WinUI title-bar customization
            // is available (notably some hosted Windows Server environments).
            // Report the exact runtime capability decision and keep the safe
            // native caption instead of manufacturing custom support.
            bool? highContrast=ReadCaptionHighContrast();
            string? fallbackReason= captionUnavailable?"runtime-unavailable":
                !OperatingSystem.IsWindowsVersionAtLeast(10,0,22000)?"older-os":
                !AppWindowTitleBar.IsCustomizationSupported()?"native-api-unsupported":
                highContrast==null?"accessibility-unavailable":
                highContrast==true?"high-contrast":
                captionBand==null||captionDrag==null?"missing-controls":null;
            if(fallbackReason!=null)
            {
                if(captionAttached||appliedCaptionPalette!="system")
                {RestoreSystemTitleBar();appliedCaptionPalette="system";}
                // Keep the first explicit error reason if async native metrics
                // already reported it. Never label an error as unsupported OS.
                if(fallbackReason!="runtime-unavailable"||captionModeDiagnostic==null)
                    ReportCaptionMode("system",fallbackReason);
                return;
            }

            var titleBar=AppWindow.TitleBar;
            string caption=Tint(RailBase,"#080B09",.36);
            string inactive=Tint(caption,"#000000",.15);
            string hover=Tint(caption,"#FFFFFF",.13);
            string pressed=Tint(caption,"#FFFFFF",.20);
            const string ink=LimeTheme.Foreground;
            if(new[]{caption,inactive,hover,pressed}.Any(bg=>Contrast(ink,bg)<4.5))
            {RestoreSystemTitleBar();appliedCaptionPalette="system";ReportCaptionMode("system","insufficient-contrast");return;}

            if(!captionAttached)
            {
                captionBand!.Visibility=Visibility.Visible;
                captionBand.Height=40;
                ExtendsContentIntoTitleBar=true;
                titleBar.PreferredHeightOption=TitleBarHeightOption.Standard;
                SetTitleBar(captionDrag);
                captionAttached=true;
                ReportCaptionMode("custom","native-api-supported");
                QueueCaptionMetrics();
            }

            var key=$"{caption}|{inactive}|{hover}|{pressed}|{RailHighlight}|{Ar}|{captionActive}|{vm.Page}|{AppearanceStyle.S("arabicTypeface")}";
            if(appliedCaptionPalette==key)return;
            titleBar.BackgroundColor=Colour(caption);
            titleBar.ForegroundColor=Colour(ink);
            titleBar.InactiveBackgroundColor=Colour(inactive);
            titleBar.InactiveForegroundColor=Colour(ink);
            titleBar.ButtonBackgroundColor=Colour(caption);
            titleBar.ButtonForegroundColor=Colour(ink);
            titleBar.ButtonHoverBackgroundColor=Colour(hover);
            titleBar.ButtonHoverForegroundColor=Colour(ink);
            titleBar.ButtonPressedBackgroundColor=Colour(pressed);
            titleBar.ButtonPressedForegroundColor=Colour(ink);
            titleBar.ButtonInactiveBackgroundColor=Colour(inactive);
            titleBar.ButtonInactiveForegroundColor=Colour(ink);
            captionBand!.Background=Brush(captionActive?caption:inactive);
            captionBand.BorderBrush=Brush(Tint(caption,ink,.19));
            captionTitle!.Foreground=Brush(ink);
            if(captionRoutePill!=null&&captionRouteText!=null)
            {
                string routeLabel=RouteCaption(vm.Page);
                captionRouteText.Text=routeLabel;
                captionRouteText.Foreground=Brush(RailHighlight);
                captionRouteText.FontFamily=ReadingFont(true);
                captionRoutePill.Background=Brush(Tint(caption,RailHighlight,.16));
                captionRoutePill.BorderBrush=Brush(RailHighlight,120);
                captionRoutePill.Visibility=string.IsNullOrWhiteSpace(routeLabel)?Visibility.Collapsed:Visibility.Visible;
            }
            if(captionDrag!.Children[0] is StackPanel identity)identity.HorizontalAlignment=Ar?HorizontalAlignment.Right:HorizontalAlignment.Left;
            captionAppearance!.Background=Brush(Tint(caption,"#FFFFFF",.10));
            captionAppearance.BorderBrush=Brush(Tint(caption,"#FFFFFF",.24));
            captionAppearance.Foreground=Brush(ink);
            ((StackPanel)captionAppearance.Content).FlowDirection=Reading;
            captionAppearanceText!.Text=L("Interface appearance","مظهر الواجهة");
            captionAppearanceText.FontFamily=ReadingFont(false);
            captionAppearanceText.FlowDirection=Reading;
            captionAppearanceText.Foreground=Brush(ink);
            captionAppearanceGlyph!.Foreground=Brush(ink);
            Tip(captionAppearance,captionAppearanceText.Text);
            AutomationProperties.SetItemStatus(captionAppearance,L("Custom title bar","شريط عنوان مخصص"));
            AutomationProperties.SetName(captionBand,L("Ouzen Desktop title bar","شريط عنوان أوزن"));
            appliedCaptionPalette=key;
        }
        catch(Exception ex){captionUnavailable=true;Program.Log($"Native title colors {ex.GetType().Name} 0x{ex.HResult:X8}: {ex.Message}");RestoreSystemTitleBar();appliedCaptionPalette="system";ReportCaptionMode("system","runtime-error");}
    }
}
