using Windows.UI;
using Microsoft.UI;
using Microsoft.UI.Xaml.Automation;
namespace Ouzen;

internal sealed partial class MainWindow
{
    FontFamily InterfaceFont=>ReadingFont(false);
    FontFamily StrongFont=>ReadingFont(true);
    static bool ValidColor(string s) => s.Length == 7 && s[0] == '#' && uint.TryParse(s[1..], NumberStyles.HexNumber, null, out _);
    static Color Colour(string s, byte a = 255)
    {
        if (!ValidColor(s))
            s = "#287EFF";
        var n = uint.Parse(s[1..], NumberStyles.HexNumber);
        return Color.FromArgb(a, (byte)(n >> 16), (byte)(n >> 8), (byte)n);
    }
    static SolidColorBrush Brush(string s, byte alpha = 255) => new(Colour(s, alpha));
    string AccentPreference => ValidColor(AppearanceStyle.S("accent"))?AppearanceStyle.S("accent"):LimeTheme.FollowPalette;
    string WorkspaceAccent => accent;
    // A luminous fill is the reference design's accent; light-theme text
    // and borders use the darker olive accent for accessible contrast.
    string WorkspacePrimaryFill => LimeTheme.FollowsPalette(PaletteId,AccentPreference)
        ? PaletteId switch { "graphite"=>"#E9FF53",LimeTheme.Palette=>LimeTheme.Accent,_=>WorkspaceAccent }
        : WorkspaceAccent;
    static string OnFill(string value)
    {
        var c = Colour(value);
        static double Linear(byte channel)
        {
            double s = channel / 255d;
            return s <= .04045 ? s / 12.92 : Math.Pow((s + .055) / 1.055, 2.4);
        }
        double luma = .2126 * Linear(c.R) + .7152 * Linear(c.G) + .0722 * Linear(c.B);
        return luma > .179 ? "#000000" : "#FFFFFF";
    }
    static StackPanel Stack(double gap = 10) => new() { Spacing = gap };
    static StackPanel Row(double gap = 8) => new() { Spacing = gap, Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
    TextBlock Txt(string s, double size = 14, bool bold = false, string? colour = null, bool wrap = false) => new()
    {
        Text = s,
        FlowDirection = Ar && s.Any(c => c >= 0x0600 && c <= 0x06FF) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
        FontSize = size * zoom * (size<22?1.22:1.12),
        LineStackingStrategy=LineStackingStrategy.BlockLineHeight,LineHeight=size * zoom * (Ar?1.52:1.42),
        Foreground = Brush(colour ?? fg),
        FontWeight = bold ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal,
        TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
        TextTrimming = wrap ? TextTrimming.None : TextTrimming.CharacterEllipsis,
        VerticalAlignment = VerticalAlignment.Center,
        FontFamily = ReadingFont(bold, size >= 22)
    };
    TextBlock Hint(string text) => Txt(text, 13, false, muted, true);
    FontIcon Glyph(string code, double size = 17) => new() { Glyph = code, FontSize = size * WorkspaceIconSize/100d, Foreground=Brush(IconInk(surface,fg)), FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets") };
    static void Tip(FrameworkElement b, string title)
    {
        ToolTipService.SetToolTip(b, title);
        AutomationProperties.SetName(b, title);
    }
    double ControlHeight=>WorkspaceDensity=="compact"?36:38;
    Button MakeButton(string title, bool primary, string? glyph)
    {
        string tone = primary ? WorkspacePrimaryFill : elevated;
        string ink = primary ? OnFill(tone) : fg;
        var b = new Button { Content = title, FontFamily=StrongFont,FontSize = 15 * zoom, MinHeight = ControlHeight, Padding = WorkspaceDensity=="compact"?new Thickness(10,4,10,4):new Thickness(13,5,13,5), CornerRadius = new CornerRadius(WorkspaceButtonRadius), Background = Brush(tone), BorderBrush = Brush(primary ? NeonEdge(tone,.42) : border), Foreground = Brush(ink) };
        if (glyph != null)
        {
            var r = Row(8);
            r.FlowDirection = Reading;
            var icon = Glyph(glyph, 15);
            icon.Foreground = Brush(primary?ink:IconInk(tone,ink));
            r.Children.Add(icon);
            r.Children.Add(Txt(title, 13, true, ink));
            b.Content = r;
        }
        AttachButtonMotion(b);
        return b;
    }
    Button Btn(string title, Func<Task> action, bool primary = false, string? glyph = null)
    {
        var b = MakeButton(title, primary, glyph);
        b.Click += (_, _) => Run(action);
        return b;
    }
    Button Act(string title, Action action, bool primary = false, string? glyph = null)
    {
        var b = MakeButton(title, primary, glyph);
        b.Click += (_, _) => { try { action(); } catch (Exception e) { Warn(e.Message); } };
        return b;
    }
    Button IconBtn(string icon, string label, Action action, bool visible = false)
    {
        var b = Act(label, action);
        b.Padding = new Thickness(10, 5, 10, 5);
        b.MinWidth=ControlHeight;
        b.Background = Brush("#000000", 0);
        b.BorderThickness = new Thickness(0);
        if (visible)
        {
            var row = Row(8);
            row.FlowDirection=Reading;
            row.Children.Add(Glyph(icon));
            row.Children.Add(Txt(label, 13));
            b.Content = row;
        }
        else
            b.Content = Glyph(icon);
        Tip(b, label);
        return b;
    }
    static Grid Pair(UIElement first, UIElement last, double gap = 10)
    {
        var g = new Grid { ColumnSpacing = gap };
        g.ColumnDefinitions.Add(new()
        {
            Width = new GridLength(1, GridUnitType.Star)
        });
        g.ColumnDefinitions.Add(new()
        {
            Width = GridLength.Auto
        });
        g.Children.Add(first);
        Grid.SetColumn((FrameworkElement)last, 1);
        g.Children.Add(last);
        return g;
    }
    static Grid Across(IEnumerable<UIElement> children, int cols, double gap = 10)
    {
        var g = new Grid { ColumnSpacing = gap, RowSpacing = gap };
        int n = 0;
        for (int i = 0; i < cols; i++)
            g.ColumnDefinitions.Add(new()
            {
                Width = new GridLength(1, GridUnitType.Star)
            });
        foreach (var child in children)
        {
            if (n % cols == 0)
                g.RowDefinitions.Add(new()
                {
                    Height = GridLength.Auto
                });
            Grid.SetColumn((FrameworkElement)child, n % cols);
            Grid.SetRow((FrameworkElement)child, n++ / cols);
            g.Children.Add(child);
        }
        return g;
    }
    ScrollViewer Strip(params UIElement[] controls)
    {
        var row=Row(WorkspaceDensity=="compact"?6:9);
        row.FlowDirection=Reading;
        foreach(var child in controls)row.Children.Add(child);
        return new ScrollViewer {HorizontalScrollMode=ScrollMode.Enabled,VerticalScrollMode=ScrollMode.Disabled,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,
            FlowDirection=Reading,HorizontalContentAlignment=HorizontalAlignment.Left,Content=row};
    }
    Border Box(UIElement content, double padding = 16) => new() { Child = content, Background = WorkspaceSurfaceBrush(), CornerRadius = new CornerRadius(WorkspaceTileRadius), BorderThickness = new Thickness(1), BorderBrush = Brush(border), Padding = new Thickness(WorkspaceCardPadding(padding)) };
    StackPanel Section(string title, string? note = null)
    {
        var p = Stack(WorkspaceSectionSpacing);
        p.Children.Add(Txt(title, 17, true, fg, true));
        if (!string.IsNullOrWhiteSpace(note))
            p.Children.Add(Hint(note));
        items.Children.Add(Box(p));
        return p;
    }
    StackPanel Inspect(string title)
    {
        inspector.Visibility = Visibility.Visible;
        details.Children.Add(Txt(title, 17, true,fg,true));
        return details;
    }
    void Line(StackPanel p) => p.Children.Add(new Border { Height = 1, Background = Brush(border), Margin = new Thickness(0, 3, 0, 3) });
    readonly Dictionary<string, BitmapImage> coverImages = new(StringComparer.OrdinalIgnoreCase);
    readonly Queue<string> coverOrder=new();
    Image Picture(string path, double h, double w = double.NaN)
    {
        var image = new Image { Height = h, Width = w, Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Stretch, FlowDirection = FlowDirection.LeftToRight };
        if (File.Exists(path))
        {
            bool stock = path.StartsWith(Path.Combine(Library.Assets, "Covers") + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
            int decode=Math.Clamp(stock?600:(int)(double.IsNaN(w)?Math.Min(1300,h*3):w*2),32,1300);
            bool cache=false;string key="";
            try{
                var info=new FileInfo(path);
                bool generated=ThumbnailCachePolicy.GeneratedName(info.Name)&&
                    string.Equals(info.DirectoryName,Library.Cache,StringComparison.OrdinalIgnoreCase)&&
                    (info.Attributes&System.IO.FileAttributes.ReparsePoint)==0&&info.Length<=ThumbnailCachePolicy.MaxItemBytes;
                cache=(stock||generated)&&decode<=600;
                if(cache)key=path+"|"+info.Length+"|"+info.LastWriteTimeUtc.Ticks+"|"+decode;
            }catch(IOException){return image;}catch(UnauthorizedAccessException){return image;}
            if (!cache||!coverImages.TryGetValue(key, out var src))
            {
                src = new BitmapImage { DecodePixelWidth=decode, AutoPlay = false };
                src.UriSource = new Uri(Path.GetFullPath(path));
                if(cache){
                    while(coverOrder.Count>=24){coverImages.Remove(coverOrder.Dequeue());}
                    coverImages[key]=src;coverOrder.Enqueue(key);
                }
            }
            image.Source = src;
        }
        return image;
    }
    static Border Round(UIElement content, double radius = 8) => new() { Child = content, CornerRadius = new CornerRadius(radius) };
    TextBox Field(StackPanel parent, string label, string text = "", bool multiline = false)
    {
        var t = new TextBox { FontFamily=InterfaceFont,FontSize=17*zoom,Header = label, Text = text, Background=Brush(elevated), Foreground=Brush(fg), BorderBrush=Brush(border), CornerRadius = new CornerRadius(13), AcceptsReturn = multiline, TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap, MinHeight = multiline ? 86 : ControlHeight, MaxLength = multiline ? 16000 : 2048 };
        parent.Children.Add(t);
        return t;
    }
    ToggleSwitch Toggle(StackPanel p, string label, bool value, Action<bool>? update = null)
    {
        var t = new ToggleSwitch { IsOn = value, OnContent = "", OffContent = "", MinWidth = 0, Width = 48, HorizontalAlignment = HorizontalAlignment.Right };
        AutomationProperties.SetName(t, label);
        t.Toggled += (_, _) => update?.Invoke(t.IsOn);
        p.Children.Add(Pair(Txt(label, 13, false, null, true), t));
        return t;
    }
    ComboBox Select(StackPanel parent, string label, IList<string> labels, int index, Action<int>? change = null)
    {
        var c = new ComboBox { FontFamily=InterfaceFont,FontSize=17*zoom,MinHeight=ControlHeight,ItemsSource = labels, SelectedIndex = labels.Count > 0 ? Math.Clamp(index, 0, labels.Count - 1) : -1, HorizontalAlignment = HorizontalAlignment.Stretch, Background=Brush(elevated), Foreground=Brush(fg), BorderBrush=Brush(border), CornerRadius = new CornerRadius(13) };
        if (label.Length != 0)
            c.Header = label;
        c.SelectionChanged += (_, _) => { if (c.SelectedIndex >= 0 && !rendering) change?.Invoke(c.SelectedIndex); };
        parent.Children.Add(c);
        return c;
    }
    ComboBox Choice(StackPanel p, string label, Obj o, string key, string[] values, string[]? labels = null, string fallback = "")
    {
        var i = Array.IndexOf(values, o.S(key, fallback));
        return Select(p, label, labels ?? values, Math.Max(i, 0), n => o[key] = values[n]);
    }
    NumberBox Num(StackPanel p, string label, Obj o, string key, int fallback, int min, int max)
    {
        var box = new NumberBox { FontFamily=InterfaceFont,FontSize=17*zoom, MinHeight=ControlHeight,Header = label, Background=Brush(elevated), Foreground=Brush(fg), BorderBrush=Brush(border), Minimum = min, Maximum = max, Value = Math.Clamp(o.I(key, fallback), min, max), SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact };
        box.ValueChanged += (_, e) => { if (!double.IsNaN(e.NewValue)) o[key] = (int)Math.Round(e.NewValue); };
        p.Children.Add(box);
        return box;
    }
    void SetText(StackPanel p, string label, Obj o, string key, string fallback = "", bool many = false)
    {
        var f = Field(p, label, o.S(key, fallback), many);
        f.TextChanged += (_, _) => o[key] = f.Text;
    }
    void Bool(StackPanel p, string label, Obj o, string key, bool fallback = false) => Toggle(p, label, o.B(key, fallback), v => o[key] = v);
    void ButtonFull(StackPanel p, string label, Func<Task> onClick, bool primary = false, string? icon = null)
    {
        var b = Btn(label, onClick, primary, icon);
        b.HorizontalAlignment = HorizontalAlignment.Stretch;
        p.Children.Add(b);
    }
    async Task<bool> Dialog(string title, UIElement content, string ok)
    {
        if (modal)
            return false;
        modal = true;
        HideOperationIndicator();
        HideOrganizerInline();
        try
        {
            var d = new ContentDialog { XamlRoot = root.XamlRoot, Title = title, Background=Brush(surface), Foreground=Brush(fg), BorderBrush=Brush(border), Content = new ScrollViewer { Content = content, MaxHeight = Math.Max(180, root.ActualHeight - 245), VerticalScrollBarVisibility = ScrollBarVisibility.Auto }, PrimaryButtonText = ok, CloseButtonText = L("Cancel", "إلغاء"), DefaultButton = ContentDialogButton.Primary, FlowDirection = Reading, RequestedTheme = root.RequestedTheme };
            d.Opened+=(_,_)=>AnimatePopup(d.Content as FrameworkElement);
            return await d.ShowAsync() == ContentDialogResult.Primary;
        }
        finally { modal = false; if(busy)ArmOperationIndicator(); }
    }
    Task<bool> Confirm(string note) => Dialog(L("Confirm", "تأكيد"), Txt(note, 14, false, null, true), L("Continue", "متابعة"));
    async Task<string?> Prompt(string label, string value = "")
    {
        var p = Stack();
        var t = Field(p, label, value);
        return await Dialog(label, p, L("Save", "حفظ")) && !string.IsNullOrWhiteSpace(t.Text) ? t.Text.Trim() : null;
    }
    async Task<IReadOnlyList<StorageFile>> Pick(bool multiple, params string[] ext)
    {
        var p = new FileOpenPicker();
        WinRT.Interop.InitializeWithWindow.Initialize(p, hwnd);
        foreach (var e in ext.Length == 0 ? new[] { "*" } : ext)
            p.FileTypeFilter.Add(e);
        if (multiple)
            return await p.PickMultipleFilesAsync();
        var file = await p.PickSingleFileAsync();
        return file == null ? Array.Empty<StorageFile>() : new[] { file };
    }
    async Task<StorageFolder?> Folder()
    {
        var p = new FolderPicker();
        WinRT.Interop.InitializeWithWindow.Initialize(p, hwnd);
        p.FileTypeFilter.Add("*");
        return await p.PickSingleFolderAsync();
    }
    async Task<StorageFile?> SaveAs(string name, string ext)
    {
        var p = new FileSavePicker { SuggestedFileName = name };
        WinRT.Interop.InitializeWithWindow.Initialize(p, hwnd);
        p.FileTypeChoices.Add("Ouzen Desktop", new[] { ext });
        return await p.PickSaveFileAsync();
    }
    void Open(string path) => Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
}
