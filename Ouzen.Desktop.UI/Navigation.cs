using Windows.System;
using Microsoft.UI.Xaml.Input;

namespace Ouzen;

internal sealed partial class MainWindow
{
    double RailWidth => collapsed ? 84 : Math.Clamp(Math.Round(root.ActualWidth * .188), 225, 272);
    string RailBase => Contrast(Palette.Rail,"#FFFFFF")>=7 ? Palette.Rail : Tint(Palette.Rail,"#101311",.72);
    string RailHighlight => PaletteId=="graphite" && accent=="#2155E8"
        ? "#E9FF53" : Contrast(WorkspaceAccent,RailBase)>=4.5 ? WorkspaceAccent : Tint(WorkspaceAccent,"#FFFFFF",.63);
    double PanelWidth => Math.Clamp(Math.Round(root.ActualWidth * .224), 252, 344);
    double CanvasWidth => Math.Max(310, root.ActualWidth - RailWidth -
        (inspector.Visibility == Visibility.Visible ? PanelWidth + 13 : 0) - (root.ActualWidth<1200 ? 34 : 56));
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
    void RegisterShortcuts()
    {
        void Bind(VirtualKey key, VirtualKeyModifiers modifiers, Action invoke)
        {
            var accelerator = new KeyboardAccelerator { Key = key, Modifiers = modifiers };
            accelerator.Invoked += (_, e) =>
            {
                if (modal || busy || !ready || closed) return;
                invoke();
                e.Handled = true;
            };
            root.KeyboardAccelerators.Add(accelerator);
        }
        void Cycle(int step)
        {
            var pages = Program.Pages.Where(p=>p!="about").ToArray();
            int current = Array.IndexOf(pages,vm.Page);
            Go(pages[(Math.Max(0,current)+step+pages.Length)%pages.Length]);
        }
        const VirtualKeyModifiers ctrl = VirtualKeyModifiers.Control;
        Bind(VirtualKey.F, ctrl, () => { search.Focus(FocusState.Keyboard); search.SelectAll(); });
        Bind(VirtualKey.K, ctrl, () => _ = OpenQuickSearch());
        Bind(VirtualKey.Tab, ctrl, () => Cycle(1));
        Bind(VirtualKey.Tab, ctrl | VirtualKeyModifiers.Shift, () => Cycle(-1));
        Bind(VirtualKey.Left, VirtualKeyModifiers.Menu, GoBack);
        Bind(VirtualKey.F5, VirtualKeyModifiers.None, () => {if(vm.Page=="files")_=ReloadFilePanes();else Run(Refresh);});
        Bind(VirtualKey.O, ctrl, () => {if(vm.Page=="files")_=ChooseFileFolder(activeFilePane);else Run(async () => await AddFiles((await Pick(true, Extensions)).Select(item => item.Path)));});
    }
    readonly List<Button> railButtons=new();
    string railSignature="";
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
        area.Margin = new Thickness(compact ? 17 : 28, library ? 10 : 9, compact ? 17 : 28, 14);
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
        double outside = compact ? 8 : 12;
        rail.Margin = Ar ? new Thickness(2,12,outside,12) : new Thickness(outside,12,2,12);
        workspace.Margin = Ar ? new Thickness(outside,12,0,12) : new Thickness(0,12,outside,12);
        var toolbar = Find<Grid>("Toolbar");
        toolbar.FlowDirection = Reading;
        toolbar.BorderBrush = Brush(border);
        UpdateRailMotion();
        brand.Height = root.ActualHeight < 700 ? 70 : 89;
        brand.Padding = collapsed ? new Thickness(0,5,0,0) : new Thickness(compact?7:10,5,compact?7:10,0);
        rail.CornerRadius = new CornerRadius(collapsed ? 38 : 27);
        nav.Spacing = collapsed ? 6 : 4;
        string signature=$"{collapsed}|{compact}|{Ar}|{light}|{zoom}|{accent}|{PaletteId}|{AppearanceStyle.S("arabicTypeface")}";
        string[] labels = Ar ? ["الرئيسية", "الخلفيات", "الويدجت", "شريط التطبيقات", "تنظيم سطح المكتب", "الثيمات", "التخصيص", "الأوضاع الذكية", "مراقبة النظام", "الإعدادات", "حول البرنامج", "مدير الملفات"] :
            ["Home", "Wallpapers", "Widgets", "Dock", "Desktop Organization", "Themes", "Personalization", "Smart Profiles", "System Monitor", "Settings", "About", "File Manager"];
        if(railSignature!=signature){
        nav.Children.Clear();foot.Children.Clear();brand.Children.Clear();railButtons.Clear();
        var name = Stack(1);
        name.Children.Add(Txt("Ouzen Desktop",compact?17:19,true,"#F5F6F1"));
        name.Children.Add(Txt(L("Desktop workspace","مساحة سطح المكتب"),compact?12:13,false,"#D4D8CE"));
        var brandRow = new Grid {ColumnSpacing=8,VerticalAlignment=VerticalAlignment.Center,
            FlowDirection=Reading,HorizontalAlignment=collapsed?HorizontalAlignment.Center:HorizontalAlignment.Stretch};
        if (!collapsed)
        {
            brandRow.ColumnDefinitions.Add(new() { Width=GridLength.Auto });
            brandRow.ColumnDefinitions.Add(new() { Width=new(1,GridUnitType.Star) });
            brandRow.ColumnDefinitions.Add(new() { Width=GridLength.Auto });
            brandRow.Children.Add(Picture(Path.Combine(Library.Assets, "Ouzen.png"), 34, 34));
            Grid.SetColumn(name,1);
            brandRow.Children.Add(name);
        }
        // The icon-only state makes the expand affordance unmistakable; the
        // chevron points toward the side into which the user can expand/fold.
        bool arrowRight = Ar ? !collapsed : collapsed;
        var foldGlyph=Symbol(arrowRight ? "\uE76C" : "\uE76B", collapsed ? 20 : 14, RailHighlight);
        foldGlyph.FlowDirection=FlowDirection.LeftToRight;
        var foldBadge = new Border{Width=collapsed?40:26,Height=collapsed?40:30,
            CornerRadius=new CornerRadius(collapsed?20:10),Background=Brush("#FFFFFF",23),Child=foldGlyph};
        if(!collapsed)Grid.SetColumn(foldBadge,2);
        brandRow.Children.Add(foldBadge);
        var collapse = Act("", () => Run(async () =>
        {
            if(appearanceDraft!=null && OnAppearancePage)
            {
                SetSidebarPreference(appearanceDraft,!collapsed);
                QueueAppearancePreview();
                return;
            }
            var draft=S.Copy();
            SetSidebarPreference(draft, !collapsed);
            await Save(draft);
        }));
        collapse.Padding = new Thickness(2);
        collapse.MinHeight = 44;
        collapse.Background = Brush("#000000", 0);
        collapse.BorderThickness = new Thickness(0);
        collapse.CornerRadius = new CornerRadius(12);
        collapse.HorizontalAlignment = collapsed ? HorizontalAlignment.Center : HorizontalAlignment.Stretch;
        collapse.HorizontalContentAlignment = collapsed ? HorizontalAlignment.Center : HorizontalAlignment.Stretch;
        collapse.Content = brandRow;
        Tip(collapse, collapsed ? L("Expand sidebar","توسيع القائمة") : L("Collapse sidebar","طي القائمة"));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(collapse,"Ouzen.Nav.Toggle");
        brand.Children.Add(collapse);
        brand.Children.Add(new Border { Height=1,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(10,0,10,0),Background=Brush("#FFFFFF",25),IsHitTestVisible=false });
        if (!Program.Launched) collapse.Focus(FocusState.Programmatic);
        string[] icons = ["\uE80F","\uEB9F","\uECA5","\uE7F4","\uE81E","\uE790","\uE771","\uE945","\uE9D9","\uE713","\uE946","\uE8B7"];
        for(int i=0;i<labels.Length;++i)
        {
            string page = Program.Pages[i];

            if (i == 10 && !collapsed)
            {
                var version=typeof(MainWindow).Assembly.GetName().Version;
                var number = Txt(version==null?"Ouzen Desktop":"v"+version.ToString(3),13,false,"#D4D8CE");
                number.Margin = new Thickness(20,0,0,0);
                foot.Children.Add(number);
            }
            var b = Act("", () => { if(page=="widgets" && vm.Page==page){widgetEditor=false;Draw();} else Go(page); });
            // A star-measured label can actually ellipsize at high text
            // scale and at the user's explicit narrow expanded width.
            // A horizontal StackPanel measured every label at infinite width.
            var inner = new Grid {ColumnSpacing=compact?9:13,VerticalAlignment=VerticalAlignment.Center,
                FlowDirection=Reading};
            inner.ColumnDefinitions.Add(new() {Width=GridLength.Auto});
            if(!collapsed)inner.ColumnDefinitions.Add(new() {Width=new(1,GridUnitType.Star)});
            inner.Children.Add(Glyph(icons[i], i == 10 ? 18 : compact ? 19 : 21));
            if (!collapsed)
            {
                var label=Txt(labels[i],i==10?14:compact?14:15);
                Grid.SetColumn(label,1);
                inner.Children.Add(label);
            }
            var entry = new Grid { ColumnSpacing=collapsed?0:10 };
            entry.FlowDirection=Reading;
            entry.ColumnDefinitions.Add(new() { Width=GridLength.Auto });
            entry.ColumnDefinitions.Add(new() { Width=new(1,GridUnitType.Star) });
            var marker = new Border { Width=3,Height=15,CornerRadius=new(2),Background=Brush(RailHighlight),VerticalAlignment=VerticalAlignment.Center,Visibility=Visibility.Collapsed,IsHitTestVisible=false };
            entry.Children.Add(marker);
            Grid.SetColumn(inner,1);
            entry.Children.Add(inner);
            b.Content = entry;
            b.MinHeight=35;
            double leadingPadding = collapsed ? 4 : compact ? 10 : 13;
            b.Padding = Ar ? new Thickness(4, 0, leadingPadding, 0) : new Thickness(leadingPadding, 0, 4, 0);
            b.HorizontalAlignment = HorizontalAlignment.Stretch;
            b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            inner.HorizontalAlignment=collapsed?HorizontalAlignment.Center:HorizontalAlignment.Stretch;
            b.BorderThickness = new Thickness(1);
            b.CornerRadius = new CornerRadius(collapsed?24:21);
            if(i is 2 or 6 or 9)
                nav.Children.Add(new Border{Height=1,Margin=new Thickness(9,3,9,3),Background=Brush("#FFFFFF",23),IsHitTestVisible=false});
            Tip(b,labels[i]);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(b,"Ouzen.Nav."+page);
            railButtons.Add(b);
            (i==10?foot:nav).Children.Add(b);
        }
        railSignature=signature;
        }
        for(int i=0;i<railButtons.Count;i++){
            var b=railButtons[i];bool active=vm.Page==Program.Pages[i];
            b.Height=i==10?35:Math.Clamp(Math.Floor((root.ActualHeight-215)/11),36,49);
            b.Background = active ? RailSelection(Ar) : Brush("#000000",0);
            b.BorderBrush = active ? Brush(RailHighlight,156) : Brush("#000000",0);
            b.Foreground = Brush("#F5F6F1");
            var entry=(Grid)b.Content;
            var marker=(Border)entry.Children[0];
            marker.Visibility=active?Visibility.Visible:Visibility.Collapsed;
            marker.Background=Brush(RailHighlight);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetItemStatus(b,active?L("Current page","الصفحة الحالية"):"");
            foreach(var child in ((Grid)entry.Children[1]).Children)
            {
                if(child is TextBlock label)label.Foreground=b.Foreground;
                if(child is FontIcon icon)icon.Foreground=active?Brush(RailHighlight):b.Foreground;
            }
        }
        shortcuts.Children.Add(IconBtn(Ar ? "\uE72A" : "\uE72B",L("Back","رجوع"), GoBack));
        shortcuts.Children[0].Visibility = backStack.Count>0 || widgetEditor || wallDetail ? Visibility.Visible : Visibility.Collapsed;
        shortcuts.Children.Add(IconBtn("\uE72C",L("Refresh","تحديث"), () => {if(vm.Page=="files")_=ReloadFilePanes();else Run(Refresh);}));
        shortcuts.Children.Add(QuickSearchButton());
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
            vm.Page=="widgets"&&widgetEditor?L("Widget Editor","محرّر الويدجت"):labels[Math.Max(0, Array.IndexOf(Program.Pages, vm.Page))];
        title.Children.Add(Txt(pageTitle,compact?23:28,true));
        if(root.ActualHeight>=630)title.Children.Add(Txt(subtitle,14,false,muted));
        foreach(var label in title.Children.OfType<TextBlock>()) label.HorizontalAlignment = HorizontalAlignment.Left;
        heading.Children.Add(title);
    }
}
