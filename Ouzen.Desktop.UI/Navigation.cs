using Windows.System;
using Microsoft.UI.Xaml.Input;

namespace Ouzen;

internal sealed partial class MainWindow
{
    double RailWidth => collapsed ? 72 : Math.Clamp(Math.Round(root.ActualWidth * .178), 224, 272);
    double PanelWidth => Math.Clamp(Math.Round(root.ActualWidth * .224), 252, 344);
    double CanvasWidth => Math.Max(310, root.ActualWidth - RailWidth -
        (inspector.Visibility == Visibility.Visible ? PanelWidth + 13 : 0) - 36);
    bool gallery;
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
            var pages = new[] { "home","walls","widgets","dock","groups","themes","settings" };
            int current = Array.IndexOf(pages,vm.Page);
            Go(pages[(Math.Max(0,current)+step+pages.Length)%pages.Length]);
        }
        const VirtualKeyModifiers ctrl = VirtualKeyModifiers.Control;
        Bind(VirtualKey.F, ctrl, () => { search.Focus(FocusState.Keyboard); search.SelectAll(); });
        Bind(VirtualKey.Tab, ctrl, () => Cycle(1));
        Bind(VirtualKey.Tab, ctrl | VirtualKeyModifiers.Shift, () => Cycle(-1));
        Bind(VirtualKey.Left, VirtualKeyModifiers.Menu, () => { if (backStack.Count>0) Go(backStack.Pop(),false); });
        Bind(VirtualKey.F5, VirtualKeyModifiers.None, () => Run(Refresh));
        Bind(VirtualKey.O, ctrl, () => Run(async () => await AddFiles((await Pick(true, Extensions)).Select(item => item.Path))));
    }
    void DrawNavigation()
    {
        bool library = vm.Page == "walls";
        double width = root.ActualWidth;
        bool compact = width < 1350;
        var shelf = Find<Grid>("Shelf");
        shelf.Height = library ? compact ? 52 : 61 : 47;
        shelf.BorderBrush = Brush(border);
        shelf.Padding = new Thickness(compact ? 18 : 37, 0, 12, 0);
        quick.Spacing = library ? 24 : 6;
        var area = Find<Grid>("ContentArea");
        area.Margin = new Thickness(compact ? 17 : 27, library ? 13 : 16, 9, 0);
        heading.Margin = library ? new Thickness(0, compact ? 9 : 20, 0, compact ? 16 : 32) : new Thickness(0, 0, 0, 14);
        inspector.Width = PanelWidth;
        inspector.Padding = compact ? new Thickness(14,15,14,18) : new Thickness(20,22,18,20);
        inspector.Background = Brush(light ? "#FFFFFF" : "#22252E");
        details.Spacing = compact ? 8 : 11;
        root.ColumnDefinitions[0].Width = new GridLength(RailWidth);
        brand.Height = compact ? 84 : 99;
        brand.Padding = new Thickness(collapsed ? 12 : compact ? 12 : 20, 5, 6, 0);
        var name = Stack(2);
        name.Children.Add(Txt("Ouzen Desktop", compact ? 17 : 19, true));
        name.Children.Add(Txt(L("Desktop Customization","تخصيص سطح المكتب"), compact ? 12 : 14, false, muted));
        var brandRow = Row(13);
        brandRow.VerticalAlignment = VerticalAlignment.Center;
        brandRow.Children.Add(Picture(Path.Combine(Library.Assets, "Ouzen.png"), 42, 42));
        if (!collapsed) brandRow.Children.Add(name);
        var collapse = Act("", () => Run(async () => { expandNarrow = collapsed && width < 1120; S["compact"] = !collapsed; await Save(); }));
        collapse.Padding = new Thickness(1);
        collapse.Background = Brush("#000000", 0);
        collapse.BorderThickness = new Thickness(0);
        collapse.HorizontalAlignment = HorizontalAlignment.Left;
        collapse.Content = brandRow;
        Tip(collapse, collapsed ? L("Expand sidebar","توسيع القائمة") : L("Collapse sidebar","طي القائمة"));
        brand.Children.Add(collapse);
        if (!Program.Launched) collapse.Focus(FocusState.Programmatic);
        string[] labels = Ar ? ["الرئيسية", "الخلفيات", "الويدجت", "شريط التطبيقات", "تنظيم سطح المكتب", "الثيمات", "التخصيص", "الأوضاع الذكية", "مراقبة النظام", "الإعدادات", "حول البرنامج"] :
            ["Home", "Wallpapers", "Widgets", "Dock", "Desktop Organization", "Themes", "Personalization", "Smart Profiles", "System Monitor", "Settings", "About"];
        string[] icons = ["\uE80F","\uEB9F","\uECA5","\uE7F4","\uE81E","\uE790","\uE771","\uE945","\uE9D9","\uE713","\uE946"];
        foreach (int i in new[] {0,1,2,3,4,5,9,10})
        {
            string page = Program.Pages[i];
            bool selected = vm.Page == page || (i == 9 && vm.Page is "monitor" or "profiles" or "personal");
            if (i == 10 && !collapsed)
            {
                var number = Txt("v1.0.2",13,false,muted);
                number.Margin = new Thickness(20,0,0,0);
                foot.Children.Add(number);
            }
            var b = Act("", () => Go(page));
            var inner = Row(compact ? 15 : 22);
            inner.VerticalAlignment = VerticalAlignment.Center;
            inner.Children.Add(Glyph(icons[i], i == 10 ? 18 : compact ? 19 : 21));
            if (!collapsed)
                inner.Children.Add(Txt(labels[i], i == 10 ? 15 : compact ? 15 : 16));
            b.Content = inner;
            b.Height = i == 10 ? 36 : compact ? 41 : 46;
            b.Padding = new Thickness(collapsed ? 4 : compact ? 12 : 17, 0, 4, 0);
            b.HorizontalAlignment = HorizontalAlignment.Stretch;
            b.HorizontalContentAlignment = collapsed ? HorizontalAlignment.Center : HorizontalAlignment.Left;
            b.Background = selected ? Brush(light ? "#CFE1FF" : "#2D4568") : Brush("#000000",0);
            b.BorderBrush = selected ? Brush(light ? "#A4C6F5" : "#385377") : Brush("#000000",0);
            b.BorderThickness = new Thickness(1);
            Tip(b, labels[i]);
            var panel = new Grid();
            panel.Children.Add(b);
            if (selected) panel.Children.Add(new Border { Background = Brush(accent), Height = 23, Width = 4,
                CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false });
            (i == 10 ? foot : nav).Children.Add(panel);
        }
        search.PlaceholderText = library ? L("Search wallpapers...", "ابحث عن خلفية...") : L("Search library...", "بحث في المكتبة...");
        search.Background = Brush(light ? "#FFFFFF" : "#2B2E37");
        search.BorderBrush = Brush(border);
        search.Foreground = Brush(fg);
        search.FlowDirection = root.FlowDirection;
        Find<FontIcon>("SearchGlyph").Visibility = search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        Find<FontIcon>("SearchGlyph").HorizontalAlignment = Ar ? HorizontalAlignment.Left : HorizontalAlignment.Right;
        Find<Grid>("SearchBox").Width = Math.Clamp(width - RailWidth - 230, 160, 485);
        if (library)
        {
            foreach (bool isGallery in new[] {false, true})
            {
                bool isActive = gallery == isGallery;
                string caption = isGallery ? L("Gallery","المعرض") : L("Library","المكتبة");
                var b = Act("", () => {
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
                row.Children.Add(Glyph(isGallery ? "\uE774" : "\uEB9F", 20));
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
        if (backStack.Count > 0)
            quick.Children.Add(IconBtn(Ar ? "\uE76C" : "\uE72B", L("Back", "رجوع"), () => { if (!busy && !modal && backStack.Count > 0) Go(backStack.Pop(), false); }));
        quick.Children.Add(IconBtn("\uE72C", L("Refresh", "تحديث"), () => Run(Refresh)));
        quick.Children.Add(IconBtn(S.B("pause") ? "\uE768" : "\uE769", L("Pause / play live wallpapers", "إيقاف أو تشغيل الخلفيات المتحركة"), () => Run(async () => { S["pause"] = !S.B("pause"); await Save(); })));
        if (vm.Page is "settings" or "personal" or "profiles" or "monitor")
        {
            foreach(int j in new[]{9,6,7,8})
            {
                string target = Program.Pages[j];
                quick.Children.Add(IconBtn(icons[j],labels[j],()=>Go(target),width>1080));
            }
        }
        else quick.Children.Add(IconBtn("\uE713", labels[9], () => Go("settings")));
        heading.Children.Add(Txt(labels[Math.Max(0, Array.IndexOf(Program.Pages, vm.Page))], 23, true));
    }
}
