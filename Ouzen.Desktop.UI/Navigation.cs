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
        new("dock","Nexus Dock","نيكسوس دوك","\uE952"),new("files","File Manager","مدير الملفات","\uE8B7"),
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
        "dock"=>L("Nexus","نيكسوس"),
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
        double outside=WorkspaceDensity=="compact"?10:16;
        bool wideBottom=width>=1080;
        var divider=Find<Border>("BottomDockDivider");
        var toolbar=Find<Grid>("Toolbar");
        var searchBox=Find<Grid>("SearchBox");
        toolbar.FlowDirection=Reading;toolbar.BorderBrush=Brush("#000000",0);toolbar.BorderThickness=new(0);
        rail.Height=double.NaN;
        rail.Margin=new Thickness(outside,6,outside,WorkspaceDensity=="compact"?8:12);
        rail.Padding=wideBottom?new Thickness(10,6,10,6):new Thickness(10,8,10,8);
        rail.CornerRadius=new CornerRadius(22);
        rail.BorderThickness=new Thickness(1);
        string dockFill=light?Tint(surface,"#FFFFFF",.06):Tint(RailBase,"#0F1315",.35);
        rail.BorderBrush=Brush(light?border:Tint(border,WorkspaceAccent,.14));
        rail.Background=Brush(dockFill,light?(byte)242:(byte)238);
        divider.Background=Brush(border);
        divider.Visibility=wideBottom?Visibility.Visible:Visibility.Collapsed;
        if(wideBottom)
        {
            Grid.SetRow(toolbar,0);Grid.SetColumn(toolbar,3);Grid.SetColumnSpan(toolbar,1);
            toolbar.Margin=new Thickness(0);
            searchBox.MinWidth=145;searchBox.MaxWidth=Math.Clamp(width*.16,165,225);
        }
        else
        {
            Grid.SetRow(toolbar,1);Grid.SetColumn(toolbar,1);Grid.SetColumnSpan(toolbar,3);
            toolbar.Margin=new Thickness(0,6,0,0);
            searchBox.MinWidth=110;searchBox.MaxWidth=420;
        }
        workspace.Margin=new(0);
        workspace.CornerRadius=new(0);
        workspace.BorderThickness=new(0);
        nav.FlowDirection=Reading;
        var routes=AllRailRoutes().ToArray();
        var primary=routes.Where(x=>!x.Pinned).ToArray();
        var secondary=routes.Where(x=>x.Pinned).ToArray();
        double reservedUtility=wideBottom?Math.Clamp(width*.16,165,225)+195:0;
        double navAvailable=Math.Max(280,width-reservedUtility);
        var metrics=VisualDesignLogic.Navigation(navAvailable,outside,primary.Length+1,collapsed,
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
                    var text=Txt(label,13,false,light?fg:"#F5F6F1");
                    text.FontSize=Math.Clamp(13.5*zoom,11.5,18);
                    text.MaxLines=1;text.TextTrimming=TextTrimming.CharacterEllipsis;
                    text.MaxWidth=metrics.LabelWidth;
                    inner.Children.Add(text);
                }
                return inner;
            }
            void Shape(Button b)
            {
                b.Width=widthPer;b.Height=collapsed?38:42;b.MinHeight=0;b.MinWidth=0;b.Padding=collapsed?new(5):new(7,3,7,3);
                b.CornerRadius=new(14);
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
            string inactiveInk=light?muted:"#D0D6DC";
            string activeInk=light?fg:RailHighlight;
            string pillFill=Tint(dockFill,RailHighlight,light?.18:.15);
            b.Background=active?Brush(pillFill):Brush("#000000",0);
            b.BorderThickness=new Thickness(active?(S.B("accessContrast")?2:1):0);
            b.BorderBrush=Brush(active?RailHighlight:"#FFFFFF",active?(byte)(S.B("accessContrast")?255:110):(byte)0);
            b.Foreground=Brush(active?activeInk:inactiveInk);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetItemStatus(b,active?L("Current page","الصفحة الحالية"):"");
            foreach(var child in ((StackPanel)b.Content).Children)
            {
                if(child is TextBlock label){label.Foreground=b.Foreground;label.FontWeight=active?Microsoft.UI.Text.FontWeights.SemiBold:Microsoft.UI.Text.FontWeights.Normal;}
                if(child is FontIcon icon)icon.Foreground=active?Brush(RailHighlight):Brush(light?muted:RailIconInk);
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
            shortcut.CornerRadius=new CornerRadius(16);
            shortcut.MinHeight=ControlHeight-2;
        }
        search.PlaceholderText = vm.Page=="files" ? L("Filter active folder...", "تصفية المجلد الحالي...") : vm.Page=="settings" ? L("Search all settings...", "البحث في جميع الإعدادات...") : library ? L("Search wallpapers...", "ابحث عن خلفية...") : L("Search library...", "بحث في المكتبة...");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(search,search.PlaceholderText);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(search,"Ouzen.Toolbar.Search");
        search.Background = Brush(elevated);
        search.Padding = Ar ? new Thickness(36,2,13,3) : new Thickness(13,2,36,3);
        search.BorderBrush = Brush(border);
        search.Foreground = Brush(fg);
        search.CornerRadius = new CornerRadius(16);
        searchBox.FlowDirection = FlowDirection.LeftToRight;
        search.FlowDirection = Reading;
        Find<FontIcon>("SearchGlyph").Visibility = search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        Find<FontIcon>("SearchGlyph").HorizontalAlignment = Ar ? HorizontalAlignment.Left : HorizontalAlignment.Right;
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
        // Page heading badge & subtitle are rendered by DrawWorkspaceIdentity().
    }
}
