using Windows.System;
using Microsoft.UI.Xaml.Input;

namespace Ouzen;

internal sealed partial class MainWindow
{
    double RailWidth => collapsed ? 64 : Math.Clamp(Math.Round(root.ActualWidth * .158), Ar ? 158 : 174, 220);
    string RailBase => Contrast(Palette.Rail,"#FFFFFF")>=7 ? Palette.Rail : Tint(Palette.Rail,"#101311",.84);
    string RailHighlight => PaletteId=="graphite" && accent=="#2155E8"
        ? "#E9FF53" : Contrast(WorkspaceAccent,RailBase)>=4.5 ? WorkspaceAccent : Tint(WorkspaceAccent,"#FFFFFF",.63);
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
        new("home","Home","الرئيسية","\uE80F"),new("dock","Dock","شريط التطبيقات","\uE7F4"),
        new("groups","Desktop Organization","تنظيم سطح المكتب","\uE81E"),new("themes","Themes","الثيمات","\uE790"),
        new("personal","Personalization","التخصيص","\uE771"),new("walls","Wallpapers","الخلفيات","\uEB9F"),
        new("widgets","Widgets","الويدجت","\uECA5"),new("files","File Manager","مدير الملفات","\uE8B7"),
        new("profiles","Smart Profiles","الأوضاع الذكية","\uE945"),new("monitor","System Monitor","مراقبة النظام","\uE9D9"),
        new("settings","Settings","الإعدادات","\uE713",true),new("about","About","حول البرنامج","\uE946",true)];
    static IEnumerable<RailRoute> AllRailRoutes()
    {
        // Keep any new route integrated in Program.Pages, even before its
        // explicit bilingual label/glyph is added in the definition table.
        var known=ReferenceRoutes.Where(x=>Program.Pages.Contains(x.Page)).ToArray();
        foreach(var route in known.Where(x=>!x.Pinned))yield return route;
        foreach(var page in Program.Pages.Where(p=>!known.Any(x=>x.Page==p)))
            yield return new RailRoute(page,page,page,"\uE8A5");
        foreach(var route in known.Where(x=>x.Pinned))yield return route;
    }
    string RouteCaption(string page) {
        var entry=AllRailRoutes().FirstOrDefault(x=>x.Page==page);
        return entry.Page==null?page:L(entry.English,entry.Arabic);
    }
    string railSignature="";
    string lastFocusedRailPage="";
    Border RailDivider()=>new(){Height=1,Margin=new Thickness(7,4,7,4),Background=Brush("#FFFFFF",39),IsHitTestVisible=false};
    void DrawNavigation()
    {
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
        // Keep the root grid physically LTR (native caption and viewport layout
        // are not mirrored); swap positions and widths explicitly on language change.
        int railColumn = Ar ? 1 : 0;
        int workspaceColumn = 1 - railColumn;
        Grid.SetColumn(rail, railColumn);
        Grid.SetColumn(workspace, workspaceColumn);
        root.ColumnDefinitions[railColumn].Width = new GridLength(RailWidth);
        root.ColumnDefinitions[workspaceColumn].Width = new GridLength(1, GridUnitType.Star);
        double outside = WorkspaceDensity == "compact" ? 6 : 8;
        rail.Margin = Ar ? new Thickness(2,3,5,6) : new Thickness(5,3,2,6);
        workspace.Margin = Ar ? new Thickness(outside,5,2,outside) : new Thickness(2,5,outside,outside);
        var toolbar = Find<Grid>("Toolbar");
        toolbar.FlowDirection = Reading;
        toolbar.BorderBrush = Brush(border);
        UpdateRailMotion();
        // The rail is a continuous chassis, not a separate chevron-shaped
        // widget. Scroll the middle section and keep Settings/About reachable.
        brand.Height = 48;
        brand.Padding = new Thickness(3,4,3,5);
        rail.CornerRadius = new CornerRadius(0);
        rail.BorderThickness = new Thickness(0);
        nav.Spacing = WorkspaceDensity=="compact" ? 2 : 4;
        foot.Spacing = 2;
        var routes=AllRailRoutes().ToArray();
        string signature=$"{collapsed}|{Ar}|{light}|{zoom}|{accent}|{PaletteId}|{AppearanceStyle.S("arabicTypeface")}|{WorkspaceDensity}|{WorkspaceIconSize}|{WorkspaceIconColor}|{WorkspaceButtonShape}|{WorkspaceGlow}|{WorkspaceGradients}|{root.ActualHeight>=660}|{string.Join(",",routes.Select(r=>r.Page))}";
        if(railSignature!=signature)
        {
            nav.Children.Clear();foot.Children.Clear();brand.Children.Clear();railButtons.Clear();
            var brandRow = new Grid {ColumnSpacing=7,VerticalAlignment=VerticalAlignment.Center,
                FlowDirection=Reading,HorizontalAlignment=collapsed?HorizontalAlignment.Center:HorizontalAlignment.Stretch};
            brandRow.ColumnDefinitions.Add(new() {Width=GridLength.Auto});
            if(!collapsed)
            {
                brandRow.ColumnDefinitions.Add(new() {Width=new(1,GridUnitType.Star)});
                brandRow.ColumnDefinitions.Add(new() {Width=GridLength.Auto});
            }
            var badge=Picture(Path.Combine(Library.Assets,"Ouzen.png"),24,24);
            badge.Stretch=Stretch.Uniform;
            badge.IsHitTestVisible=false;
            brandRow.Children.Add(badge);
            if(!collapsed)
            {
                var name=Txt("Ouzen Desktop",11,true,"#F5F6F1");
                name.FontSize=Math.Clamp(13*zoom,12,16);
                name.LineHeight=20;name.HorizontalAlignment=HorizontalAlignment.Left;
                Grid.SetColumn(name,1);brandRow.Children.Add(name);
                bool arrowRight=Ar;
                var foldGlyph=Symbol(arrowRight?"\uE76C":"\uE76B",12,"#E8EBE5");
                foldGlyph.FlowDirection=FlowDirection.LeftToRight;
                Grid.SetColumn(foldGlyph,2);brandRow.Children.Add(foldGlyph);
            }
            var collapse=Act("",()=>Run(async()=>
            {
                if(appearanceDraft!=null&&OnAppearancePage)
                {
                    SetSidebarPreference(appearanceDraft,!collapsed);QueueAppearancePreview();return;
                }
                var draft=S.Copy();SetSidebarPreference(draft,!collapsed);await Save(draft);
            }));
            collapse.MinHeight=36;collapse.Padding=new Thickness(4);
            collapse.Background=Brush("#000000",0);collapse.BorderThickness=new Thickness(0);
            collapse.CornerRadius=new CornerRadius(10);
            collapse.HorizontalAlignment=collapsed?HorizontalAlignment.Center:HorizontalAlignment.Stretch;
            collapse.HorizontalContentAlignment=collapsed?HorizontalAlignment.Center:HorizontalAlignment.Stretch;
            collapse.Content=brandRow;
            Tip(collapse,collapsed?L("Expand sidebar","توسيع القائمة"):L("Collapse sidebar","طي القائمة"));
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(collapse,"Ouzen.Nav.Toggle");
            brand.Children.Add(collapse);
            brand.Children.Add(RailDivider());
            // Reference order first: Home, Dock, Desktop Organization,
            // Themes, Personalization. All other routes stay scrollable.
            foot.Children.Add(RailDivider());
            foreach(var route in routes)
            {
                string page=route.Page;
                string caption=L(route.English,route.Arabic);
                var b=Act("",()=>{if(page=="widgets"&&vm.Page==page){widgetEditor=false;Draw();}else Go(page);});
                var inner=new Grid{ColumnSpacing=7,VerticalAlignment=VerticalAlignment.Center,FlowDirection=Reading};
                inner.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
                if(!collapsed)inner.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});
                var icon=Glyph(route.Glyph,17);icon.HorizontalAlignment=HorizontalAlignment.Center;
                inner.Children.Add(icon);
                if(!collapsed)
                {
                    var label=Txt(caption,11,false,"#F5F6F1",true);
                    label.FontSize=Math.Clamp(13*zoom,12,17);
                    label.LineHeight=Math.Clamp(17*zoom,16,22);
                    label.MaxLines=2;
                    Grid.SetColumn(label,1);inner.Children.Add(label);
                }
                b.Content=inner;
                b.MinHeight=0;
                b.Padding=collapsed?new Thickness(5):new Thickness(8,3,8,3);
                b.HorizontalAlignment=HorizontalAlignment.Stretch;
                b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                inner.HorizontalAlignment=collapsed?HorizontalAlignment.Center:HorizontalAlignment.Stretch;
                b.BorderThickness=new Thickness(0);
                // The full pill selection remains a pill even when the optional
                // gallery/card button style is changed.
                b.CornerRadius=new CornerRadius(15);
                Tip(b,caption);
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(b,"Ouzen.Nav."+page);
                railButtons[route.Page]=b;
                (route.Pinned?foot:nav).Children.Add(b);
            }
            if(!collapsed && root.ActualHeight>=660)
            {
                var version=typeof(MainWindow).Assembly.GetName().Version;
                var number=Txt(version==null?"Ouzen Desktop":"v"+version.ToString(3),10,false,"#BAC0B8");
                number.Margin=new Thickness(9,2,9,0);
                foot.Children.Add(number);
            }
            railSignature=signature;
        }
        foreach(var route in routes)
        {
            var b=railButtons[route.Page];bool active=vm.Page==route.Page;
            b.Height=route.Pinned?36:Math.Clamp(Math.Floor((root.ActualHeight-167)/Math.Max(1,routes.Count(x=>!x.Pinned))),36,44);
            b.Background=active?RailSelection(Ar):Brush("#000000",0);
            b.BorderThickness=new Thickness(active&&WorkspaceGlow?1:0);
            b.BorderBrush=Brush(active?RailHighlight:"#000000",active&&WorkspaceGlow?(byte)200:(byte)0);
            b.Foreground=Brush(active?OnFill(RailHighlight):"#F5F6F1");
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetItemStatus(b,active?L("Current page","الصفحة الحالية"):"");
            foreach(var child in ((Grid)b.Content).Children)
            {
                if(child is TextBlock label){label.Foreground=b.Foreground;label.FontWeight=active?Microsoft.UI.Text.FontWeights.SemiBold:Microsoft.UI.Text.FontWeights.Normal;}
                if(child is FontIcon icon)icon.Foreground=active?b.Foreground:Brush(RailIconInk);
            }
        }
        // If a shortcut opens a route below the visible rail, make its selected
        // button reachable without changing the user’s saved navigation state.
        if(vm.Page is not ("settings" or "about") && railButtons.TryGetValue(vm.Page,out var selected) && lastFocusedRailPage!=vm.Page)
        {
            lastFocusedRailPage=vm.Page;
            DispatcherQueue.TryEnqueue(()=>{if(!closed&&railButtons.TryGetValue(vm.Page,out var current)&&ReferenceEquals(current,selected))
                selected.StartBringIntoView(new BringIntoViewOptions{AnimationDesired=IsMotionAllowed,VerticalAlignmentRatio=.5});});
        }
        shortcuts.Children.Add(IconBtn(Ar ? "\uE72A" : "\uE72B",L("Back","رجوع"), GoBack));
        shortcuts.Children[0].Visibility = backStack.Count>0 || widgetEditor || wallDetail ? Visibility.Visible : Visibility.Collapsed;
        shortcuts.Children.Add(IconBtn("\uE72C",L("Refresh","تحديث"), () => {if(vm.Page=="files")_=ReloadFilePanes();else Run(Refresh);}));
        shortcuts.Children.Add(QuickSearchButton());
        shortcuts.Children.Add(QuickToolsButton());
        if (width>1000)
            shortcuts.Children.Add(IconBtn(S.B("pause") ? "\uE768" : "\uE769",L("Pause / resume wallpapers","إيقاف الخلفيات أو استئنافها"),() => Run(async()=>{S["pause"]=!S.B("pause");await Save();})));
        foreach(var shortcut in shortcuts.Children.OfType<Button>())
        {
            shortcut.Background=Brush(elevated);
            shortcut.BorderBrush=Brush(border);
            shortcut.BorderThickness=new Thickness(1);
            shortcut.CornerRadius=new CornerRadius(21);
            shortcut.MinHeight=36;
        }
        search.PlaceholderText = vm.Page=="files" ? L("Filter active folder...", "تصفية المجلد الحالي...") : library ? L("Search wallpapers...", "ابحث عن خلفية...") : L("Search library...", "بحث في المكتبة...");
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
        // caption buttons no longer occupying client space.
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
        title.HorizontalAlignment=HorizontalAlignment.Left;
        string subtitle=vm.Page switch
        {
            "home"=>L("Customize your desktop and make it yours.", "تحكّم بسطح مكتبك وخصّصه بطريقتك."),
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
        string pageTitle=vm.Page=="home"?L("Welcome to Ouzen Desktop","مرحبًا بك في Ouzen Desktop"):
            vm.Page=="widgets"&&widgetEditor?L("Widget Editor","محرّر الويدجت"):RouteCaption(vm.Page);
        title.Children.Add(Txt(pageTitle,compact?23:28,true,fg,true));
        if(root.ActualHeight>=630)title.Children.Add(Txt(subtitle,14,false,muted));
        foreach(var label in title.Children.OfType<TextBlock>()) label.HorizontalAlignment = HorizontalAlignment.Left;
        heading.Children.Add(title);
    }
}
