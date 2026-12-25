using Windows.System;
using Microsoft.UI.Xaml.Input;

namespace Ouzen;

internal sealed partial class MainWindow
{
    double RailWidth => 0; // Top navigation takes height, not content width.
    string RailBase => Contrast(Palette.Rail,"#FFFFFF")>=7 ? Palette.Rail : Tint(Palette.Rail,"#101311",.84);
    string RailHighlight => LimeTheme.FollowsPalette(PaletteId,AccentPreference) && (PaletteId is "graphite" or LimeTheme.Palette)
        ? WorkspacePrimaryFill : Contrast(WorkspaceAccent,RailBase)>=4.5 ? WorkspaceAccent : Tint(WorkspaceAccent,"#FFFFFF",.63);
    double PanelWidth => Math.Clamp(Math.Round(root.ActualWidth * .224), 252, 344);
    double CanvasWidth => Math.Max(310, root.ActualWidth - RailWidth -
        (inspector.Visibility == Visibility.Visible ? PanelWidth + 13 : 0) - (ContentInset*2+14));
    bool gallery;
    void SetSidebarPreference(Obj draft,bool compact)
    {
        draft["compact"]=compact;
        if (compact || root.ActualWidth<AutoSidebarWidth)
            draft["expandSidebarOnNarrow"]=!compact;
    }
    void GoBack()
    {
        if (busy || modal || closed || !ready) return;
        if (widgetEditor && vm.Page=="widgets") {widgetEditor=false;JumpTop();}
        else if (wallDetail && vm.Page=="walls") {wallDetail=false;JumpTop();}
        else if (backStack.Count>0) Go(backStack.Pop(),false);
    }
    void RegisterShortcuts()=>SyncAppShortcuts();
    readonly Dictionary<string,Button> railButtons=new(StringComparer.Ordinal);
    // One definition table for label, glyph and ordering. Additional integrated
    // page IDs remain reachable; explicit labels can be added to this table.
    readonly record struct RailRoute(string Page,string English,string Arabic,string Glyph,bool Pinned=false);
    static readonly RailRoute[] ReferenceRoutes=[
        new("home","Home","الرئيسية","\uE80F"),new("walls","Wallpapers","الخلفيات","\uEB9F"),
        new("widgets","Widgets","الويدجت","\uECA5"),new("groups","PecoFence","بيكو فنس","\uE81E"),
        new("dock","Dock","شريط التطبيقات","\uE952"),new("files","File Manager","مدير الملفات","\uE8B7"),
        new("settings","Settings","الإعدادات","\uE713"),
        new("themes","Themes","الثيمات","\uE790",true),new("personal","Personalization","التخصيص","\uE771",true),
        new("profiles","Smart Profiles","الأوضاع الذكية","\uE945",true),new("monitor","System Monitor","مراقبة النظام","\uE9D9",true),
        new("about","About","حول البرنامج","\uE946",true)];
    static IEnumerable<RailRoute> AllRailRoutes()
    {
        // Keep any new route integrated in Program.Pages, even before its
        // explicit bilingual label/glyph is added in the definition table.
        var known=ReferenceRoutes.Where(x=>Program.Pages.Contains(x.Page)).ToArray();
        foreach(var route in known.Where(x=>!x.Pinned))yield return route;
        foreach(var page in Program.Pages.Where(p=>!known.Any(x=>x.Page==p)))
            yield return new RailRoute(page,page,page,"\uE8A5",true);
        foreach(var route in known.Where(x=>x.Pinned))yield return route;
    }
    string RouteCaption(string page) {
        var entry=AllRailRoutes().FirstOrDefault(x=>x.Page==page);
        return entry.Page==null?page:L(entry.English,entry.Arabic);
    }
    string railSignature="";
    string lastFocusedRailPage="";
    Button? navMore;
    readonly Dictionary<string,MenuFlyoutItem> overflowRoutes=new(StringComparer.Ordinal);
    void OpenNavRoute(string page)
    {
        if(busy||closed||modal||!ready)return;
        if(page=="widgets"&&vm.Page==page){widgetEditor=false;Draw();}else Go(page);
    }
    string ShortRouteCaption(RailRoute r)=>r.Page switch
    {
        "groups"=>L("PecoFence","بيكو فنس"),
        "files"=>L("Files","الملفات"),
        "profiles"=>L("Profiles","الأوضاع"),
        "monitor"=>L("Monitor","المراقبة"),
        "dock"=>L("Dock","الشريط"),
        _=>L(r.English,r.Arabic)
    };
    void DrawNavigation()
    {
        if(!OnAppearancePage)neonStatus=null;
        if(vm.Page!="home")neonHomeFrame=null;
        RefreshNeonPolicy(false);
        bool library = vm.Page == "walls";
        double width = root.ActualWidth;
        bool compact = width < 1350;
        var shelf = Find<Grid>("Shelf");
        shelf.FlowDirection = Reading;
        shelf.Visibility = library ? Visibility.Visible : Visibility.Collapsed;
        shelf.Height = compact ? 44 : 50;
        var shortcuts = Find<StackPanel>("Shortcuts");
        shortcuts.Children.Clear();
        var subrail=Find<ScrollViewer>("Subrail");
        subrail.Visibility = Visibility.Collapsed;
        subrail.FlowDirection=Reading;
        Grid.SetColumn(subrail,Ar?2:0);
        Grid.SetColumn(inspector,Ar?0:2);
        subrail.Margin=Ar?new Thickness(16,0,0,12):new Thickness(0,0,16,12);
        inspector.Margin=Ar?new Thickness(0,1,13,8):new Thickness(13,1,0,8);
        Find<StackPanel>("Subnav").Children.Clear();
        shelf.BorderBrush = Brush(border);
        shelf.Padding = new Thickness(compact ? 18 : 37, 0, 12, 0);
        quick.Spacing = library ? 24 : 6;
        var area = Find<Grid>("ContentArea");
        area.Margin = new Thickness(ContentInset, library ? 10 : 8, ContentInset, 8);
        heading.Margin = library ? new Thickness(0, compact ? 5 : 12, 0, compact ? 13 : 22) : new Thickness(0, 0, 0, 14);
        inspector.Width = PanelWidth;
        inspector.Padding = compact ? new Thickness(14,15,14,18) : new Thickness(20,22,18,20);
        inspector.Background = Brush(surface);
        details.Spacing = compact ? 8 : 11;
        var workspace = Find<Grid>("WorkspacePanel");
        // Horizontal primary order exactly follows the approved workspace
        // design. Language controls physical reading order; captions remain
        // Windows-owned and are entirely outside this client navigation row.
        double outside=WorkspaceDensity=="compact"?6:8;
        rail.Margin=new(0);
        workspace.Margin=new(0);
        workspace.CornerRadius=new(0);
        workspace.BorderThickness=new(0);
        var toolbar=Find<Grid>("Toolbar");
        toolbar.FlowDirection=Reading;toolbar.BorderBrush=Brush(border);
        rail.Height=collapsed?53:59;
        rail.CornerRadius=new(0);
        rail.BorderThickness=new(0,0,0,1);
        rail.BorderBrush=Brush(light?Tint(RailBase,"#FFFFFF",.22):border);
        rail.Background=Brush(Tint(RailBase,"#000000",.10));
        nav.FlowDirection=Reading;
        var routes=AllRailRoutes().ToArray();
        var primary=routes.Where(x=>!x.Pinned).ToArray();
        var secondary=routes.Where(x=>x.Pinned).ToArray();
        // Normal windows show all seven names. Icons-only mode, requested
        // narrow expansion, scrolling, and More never make routes unreachable.
        var metrics=VisualDesignLogic.Navigation(width,outside,primary.Length+1,collapsed,
            WorkspaceDensity=="compact",zoom,WorkspaceIconSize);
        nav.Spacing=metrics.Gap;
        double widthPer=metrics.ButtonWidth;
        string signature=$"{collapsed}|{Ar}|{light}|{zoom}|{accent}|{PaletteId}|{AppearanceStyle.S("arabicTypeface")}|{WorkspaceDensity}|{WorkspaceIconSize}|{WorkspaceIconColor}|{WorkspaceButtonShape}|{WorkspaceGlow}|{WorkspaceGradients}|{widthPer}|{metrics.LabelWidth}|{string.Join(",",routes.Select(r=>r.Page))}";
        if(railSignature!=signature)
        {
            nav.Children.Clear();railButtons.Clear();overflowRoutes.Clear();
            FrameworkElement Inner(string iconText,string label)
            {
                var inner=Row(6);inner.FlowDirection=Reading;
                inner.Children.Add(Glyph(iconText,18));
                if(!collapsed)
                {
                    var text=Txt(label,14,false,"#F5F6F1");
                    text.FontSize=Math.Clamp(14*zoom,12,19);
                    text.MaxLines=1;text.TextTrimming=TextTrimming.CharacterEllipsis;
                    text.MaxWidth=metrics.LabelWidth;
                    inner.Children.Add(text);
                }
                return inner;
            }
            void Shape(Button b)
            {
                b.Width=widthPer;b.Height=collapsed?39:44;b.MinHeight=0;b.MinWidth=0;b.Padding=collapsed?new(5):new(7,3,7,3);
                b.CornerRadius=new(8);
                b.HorizontalContentAlignment=HorizontalAlignment.Center;
                b.VerticalContentAlignment=VerticalAlignment.Center;
                b.BorderThickness=new(1);
            }
            foreach(var route in primary)
            {
                string page=route.Page;
                var b=Act("",()=>OpenNavRoute(page));
                b.Content=Inner(route.Glyph,ShortRouteCaption(route));Shape(b);
                Tip(b,L(route.English,route.Arabic));
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(b,"Ouzen.Nav."+page);
                railButtons[page]=b;
                nav.Children.Add(b);
            }
            var more=Act("",()=>{});
            more.Content=Inner("\uE712",L("More","المزيد"));Shape(more);
            Tip(more,L("More pages","المزيد من الصفحات"));
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(more,"Ouzen.Nav.More");
            var overflow=new MenuFlyout();
            foreach(var route in secondary)
            {
                string page=route.Page;
                var choice=new MenuFlyoutItem{Text=L(route.English,route.Arabic),
                    Icon=new FontIcon{Glyph=route.Glyph,FontFamily=new("Segoe Fluent Icons, Segoe MDL2 Assets")}};
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(choice,"Ouzen.Nav."+page);
                choice.Click+=(_,_)=>OpenNavRoute(page);
                overflowRoutes[page]=choice;
                overflow.Items.Add(choice);
            }
            // All routes are also available from More if an expanded narrow
            // strip needs horizontal scroll, not only the secondary five.
            overflow.Items.Add(new MenuFlyoutSeparator());
            foreach(var route in primary)
            {
                string page=route.Page;
                var choice=new MenuFlyoutItem{Text=L(route.English,route.Arabic),
                    Icon=new FontIcon{Glyph=route.Glyph,FontFamily=new("Segoe Fluent Icons, Segoe MDL2 Assets")}};
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(choice,"Ouzen.Nav.Overflow."+page);
                choice.Click+=(_,_)=>OpenNavRoute(page);overflow.Items.Add(choice);
            }
            overflow.Items.Add(new MenuFlyoutSeparator());
            var labelToggle=new MenuFlyoutItem{Text=collapsed?L("Show navigation labels","إظهار أسماء القوائم"):L("Show icons only","عرض الأيقونات فقط")};
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(labelToggle,"Ouzen.Nav.Toggle");
            labelToggle.Click+=(_,_)=>Run(async()=>
            {
                if(appearanceDraft!=null&&OnAppearancePage)
                {SetSidebarPreference(appearanceDraft,!collapsed);QueueAppearancePreview();return;}
                var draft=S.Copy();SetSidebarPreference(draft,!collapsed);await Save(draft);
            });
            overflow.Items.Add(labelToggle);
            more.Flyout=overflow;navMore=more;nav.Children.Add(more);
            railSignature=signature;
            lastFocusedRailPage="";
        }
        void Paint(Button b,bool active)
        {
            // Quiet navigation ink and a single moving underline. High
            // contrast preserves an additional solid outline even without glow.
            b.Background=Brush("#000000",0);
            b.BorderThickness=new Thickness(S.B("accessContrast")&&active?2:0);
            b.BorderBrush=Brush(active?RailHighlight:"#FFFFFF",active?(byte)255:(byte)0);
            b.Foreground=Brush(active?RailHighlight:"#F5F6F1");
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetItemStatus(b,active?L("Current page","الصفحة الحالية"):"");
            foreach(var child in ((StackPanel)b.Content).Children)
            {
                if(child is TextBlock label){label.Foreground=b.Foreground;label.FontWeight=active?Microsoft.UI.Text.FontWeights.SemiBold:Microsoft.UI.Text.FontWeights.Normal;}
                if(child is FontIcon icon)icon.Foreground=active?b.Foreground:Brush(RailIconInk);
            }
        }
        foreach(var route in primary)Paint(railButtons[route.Page],vm.Page==route.Page);
        var currentExtra=secondary.FirstOrDefault(r=>r.Page==vm.Page);
        bool extra=currentExtra.Page!=null;
        if(navMore!=null)
        {
            var content=(StackPanel)navMore.Content;
            ((FontIcon)content.Children[0]).Glyph=extra?currentExtra.Glyph:"\uE712";
            if(content.Children.Count>1)((TextBlock)content.Children[1]).Text=extra?ShortRouteCaption(currentExtra):L("More","المزيد");
            // Keep a stable accessible name so novice users can still open
            // the overflow even when its active secondary route is shown.
            Tip(navMore,extra?L("More pages","المزيد من الصفحات")+" — "+RouteCaption(vm.Page):L("More pages","المزيد من الصفحات"));
            Paint(navMore,extra);
        }
        foreach(var pair in overflowRoutes)Microsoft.UI.Xaml.Automation.AutomationProperties.SetItemStatus(pair.Value,
            pair.Key==vm.Page?L("Current page","الصفحة الحالية"):"");
        UpdateRailMotion();
        var selected=railButtons.TryGetValue(vm.Page,out var chosen)?chosen:navMore;
        UpdateNavigationWave(selected);
        if(selected!=null&&lastFocusedRailPage!=vm.Page)
        {
            var requested=vm.Page;
            lastFocusedRailPage=requested;
            DispatcherQueue.TryEnqueue(()=>{if(!closed&&vm.Page==requested&&lastFocusedRailPage==requested)
                selected.StartBringIntoView(new BringIntoViewOptions{AnimationDesired=IsMotionAllowed,HorizontalAlignmentRatio=.5});});
        }
        shortcuts.Children.Add(IconBtn(Ar ? "\uE72A" : "\uE72B",L("Back","رجوع"), GoBack));
        shortcuts.Children[0].Visibility = backStack.Count>0 || widgetEditor || wallDetail ? Visibility.Visible : Visibility.Collapsed;
        shortcuts.Children.Add(IconBtn("\uE72C",L("Refresh","تحديث"), () => {if(vm.Page=="files")_=ReloadFilePanes();else Run(Refresh);}));
        shortcuts.Children.Add(QuickSearchButton());
        if(!captionAttached)
        {
            var appearanceButton=width<740
                ?IconBtn("\uE790",L("Interface appearance","مظهر الواجهة"),()=>OpenAppearanceCenter())
                :Act(L("Interface appearance","مظهر الواجهة"),()=>OpenAppearanceCenter(),false,"\uE790");
            Tip(appearanceButton,L("Interface appearance","مظهر الواجهة"));
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(appearanceButton,"Ouzen.Toolbar.Appearance");
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetItemStatus(appearanceButton,L("System title bar toolbar","أدوات شريط عنوان النظام"));
            shortcuts.Children.Add(appearanceButton);
        }
        shortcuts.Children.Add(QuickToolsButton());
        if (width>1000)
            shortcuts.Children.Add(IconBtn(S.B("pause") ? "\uE768" : "\uE769",L("Pause / resume wallpapers","إيقاف الخلفيات أو استئنافها"),() => Run(async()=>{S["pause"]=!S.B("pause");await Save();})));
        foreach(var shortcut in shortcuts.Children.OfType<Button>())
        {
            shortcut.Background=Brush(elevated);
            shortcut.BorderBrush=Brush(border);
            shortcut.BorderThickness=new Thickness(1);
            shortcut.CornerRadius=new CornerRadius(21);
            shortcut.MinHeight=ControlHeight;
        }
        search.PlaceholderText = vm.Page=="files" ? L("Filter active folder...", "تصفية المجلد الحالي...") : vm.Page=="settings" ? L("Search all settings...", "البحث في جميع الإعدادات...") : library ? L("Search wallpapers...", "ابحث عن خلفية...") : L("Search library...", "بحث في المكتبة...");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(search,search.PlaceholderText);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(search,"Ouzen.Toolbar.Search");
        search.Background = Brush(elevated);
        search.Padding = Ar ? new Thickness(41,2,15,3) : new Thickness(15,2,41,3);
        search.BorderBrush = Brush(border);
        search.Foreground = Brush(fg);
        Find<Grid>("SearchBox").FlowDirection = FlowDirection.LeftToRight;
        search.FlowDirection = Reading;
        Find<FontIcon>("SearchGlyph").Visibility = search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        Find<FontIcon>("SearchGlyph").HorizontalAlignment = Ar ? HorizontalAlignment.Left : HorizontalAlignment.Right;
        // Search width is determined by the star column, with the native
        // caption buttons occupying only their separate title band.
        if (library)
        {
            foreach (bool isGallery in new[] {false, true})
            {
                bool isActive = gallery == isGallery;
                string caption = isGallery ? L("Starred","المفضّلة") : L("Library","المكتبة");
                var b = Act("", () => {
                    if(wallDetail){wallDetail=false;if(gallery==isGallery){JumpTop();return;}}
                    if (gallery == isGallery) return;
                    gallery = isGallery;
                    vm.Filter="all";
                    offset=0;
                    vm.Selected=null;
                    search.Text=vm.Query="";
                    scroll.ChangeView(null,0,null,true);
                    Draw();
                });
                var row = Row(11);
                row.Children.Add(Glyph(isGallery ? "\uE735" : "\uEB9F", 20));
                row.Children.Add(Txt(caption, 17, isActive));
                b.Content = row;
                b.Background = Brush("#000000",0);
                b.BorderThickness = new Thickness(0);
                b.Padding = new Thickness(10,0,10,0);
                b.VerticalAlignment = VerticalAlignment.Stretch;
                Tip(b, caption);
                var group = new Grid();
                group.Children.Add(b);
                if (isActive) group.Children.Add(new Border { Height=4, Background=Brush(accent), IsHitTestVisible=false, CornerRadius=new(3), VerticalAlignment=VerticalAlignment.Bottom });
                quick.Children.Add(group);
            }
            return;
        }
        var title = Stack(4);
        // The heading itself already uses Reading (RTL mirrors logical Left).
        title.HorizontalAlignment=HorizontalAlignment.Left;
        string subtitle=vm.Page switch
        {
            "home"=>L("Customize your Windows desktop your way.","تخصيص مظهر سطح مكتب Windows بالطريقة التي تناسبك."),
            "widgets" when widgetEditor=>L("Drag to move. Resize with the corner handle.", "اسحب الويدجت لتحريكه أو اسحب الزاوية لتغيير حجمه."),
            "widgets"=>L("Add useful tools to your desktop.", "أضف أدوات تفاعلية إلى سطح مكتبك."),
            "dock"=>L("Customize your application dock.", "رتّب تطبيقاتك واضبط شكل الشريط وموقعه."),
            "groups"=>L("Organize your files with virtual groups.", "نظّم اختصاراتك في مجموعات دون نقل الملفات."),
            "files"=>L("Browse local folders and manage files safely.", "تصفّح المجلدات المحلية وأدِر ملفاتك بأمان."),
            "themes"=>L("Choose a look for your entire desktop.", "اختر مظهرًا متناسقًا لسطح مكتبك."),
            "profiles"=>L("Switch desktop modes manually or automatically.", "بدّل إعدادات سطح المكتب حسب نشاطك."),
            "personal"=>L("Customize Windows appearance and desktop icons.", "خصّص مظهر ويندوز وأيقونات سطح المكتب."),
            "monitor"=>L("Live system performance and activity.", "تابع أداء جهازك وموارده لحظة بلحظة."),
            "settings"=>L("Configure Ouzen Desktop.", "خصّص تجربة استخدام البرنامج."),
            _=>"Your Desktop, Your Rules."
        };
        string pageTitle=vm.Page=="home"?L("Dashboard","لوحة التحكم الرئيسية"):
            vm.Page=="widgets"&&widgetEditor?L("Widget Editor","محرّر الويدجت"):RouteCaption(vm.Page);
        title.Children.Add(Txt(pageTitle,compact?23:28,true,fg,true));
        if(root.ActualHeight>=630&&vm.Page!="home")title.Children.Add(Txt(subtitle,14,false,muted,true));
        foreach(var label in title.Children.OfType<TextBlock>()) label.HorizontalAlignment = HorizontalAlignment.Left;
        if(vm.Page!="home")heading.Children.Add(title);
    }
}
