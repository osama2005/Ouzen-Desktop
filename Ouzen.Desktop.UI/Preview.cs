using Windows.Media.Core;
using Windows.Media.Playback;
namespace Ouzen;

internal sealed partial class MainWindow
{
    async Task Preview(Wall w)
    {
        if (!File.Exists(w.Path))
            throw new FileNotFoundException(w.Name);
        if (w.Type == "video")
        {
            var file = await StorageFile.GetFileFromPathAsync(w.Path);
            using var player = new MediaPlayer { IsLoopingEnabled = true, IsMuted = true };
            using var src = MediaSource.CreateFromStorageFile(file);
            var element = new MediaPlayerElement { Height = 275, AreTransportControlsEnabled = true };
            var p = Stack();
            p.Children.Add(element);
            var note = Hint(w.Resolution);
            p.Children.Add(note);
            player.MediaFailed += (_, _) => DispatcherQueue.TryEnqueue(() => note.Text = L("This file or codec could not be played.", "تعذّر تشغيل الملف أو الترميز."));
            try
            {
                element.SetMediaPlayer(player);
                player.Source = src;
                player.Play();
                await Dialog(w.Name, p, L("Done", "تم"));
            }
            finally { player.Pause(); element.SetMediaPlayer(null); player.Source = null; }
        }
        else
        {
            var pic = new Image { Source = new BitmapImage(new Uri(w.Path)) { AutoPlay = true }, Height = 300, Stretch = Stretch.Uniform, FlowDirection = FlowDirection.LeftToRight };
            await Dialog(w.Name, pic, L("Done", "تم"));
            if (pic.Source is BitmapImage bitmap && bitmap.IsAnimatedBitmap)
                bitmap.Stop();
            pic.Source = null;
        }
    }
    // Windows shell pickers normally follow .lnk files. OFN_NODEREFERENCELINKS keeps the shortcut itself.
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct FileDialog
    {
        public int length; public nint owner, instance; public string filter; public nint custom; public int maxCustom, filterIndex;
        public nint file; public int maxFile; public nint titleFile; public int maxTitle; public nint initial; public string title; public uint flags;
        public ushort offset, extension; public nint ext, user, hook, template, reserved; public uint reserved2, flagsEx;
    }
    [DllImport("comdlg32.dll", CharSet = CharSet.Unicode)] static extern bool GetOpenFileNameW(ref FileDialog file);
    string? ShortcutPath()
    {
        var ptr = Marshal.AllocHGlobal(65536);
        try
        {
            Marshal.WriteInt16(ptr, 0);
            var picker = new FileDialog { length = Marshal.SizeOf<FileDialog>(), owner = hwnd, filter = "Windows shortcut (*.lnk)\0*.lnk\0\0", filterIndex = 1, file = ptr, maxFile = 32768, title = L("Select shortcut", "اختيار اختصار"), flags = 0x00100000 | 0x00080000 | 0x00001000 | 0x00000800 | 0x00000008 };
            return GetOpenFileNameW(ref picker) ? Marshal.PtrToStringUni(ptr) : null;
        }
        finally { Marshal.FreeHGlobal(ptr); }
    }
    void DesktopPanels(Grid preview, Obj? display)
    {
        if (display == null)
            return;
        var overlay = new Canvas { Height = preview.Height, HorizontalAlignment = HorizontalAlignment.Stretch, IsHitTestVisible = false, FlowDirection = FlowDirection.LeftToRight };
        preview.Children.Add(overlay);
        overlay.SizeChanged += (_, _) =>
        {
            if (overlay.ActualWidth <= 0)
                return;
            overlay.Children.Clear();
            double dx = overlay.ActualWidth / Math.Max(1, display.I("width", 1920)) * display.I("dpi", 96) / 96;
            double dy = preview.Height / Math.Max(1, display.I("height", 1080)) * display.I("dpi", 96) / 96;
            foreach (var v in (vm.Safe || vm.Active == "gaming" || S.B("pauseWidgets")) ? Enumerable.Empty<Obj>() : S.A("widgets").OfType<Obj>())
            {
                if (!v.B("enabled", true) || (v.S("screen") != "" && v.S("screen") != display.S("id")) || (v.S("profile") != "" && v.S("profile") != vm.Active))
                    continue;
                double width = Math.Min(overlay.ActualWidth, Math.Max(48, v.I("width", 260) * dx)), height = Math.Clamp(v.I("height", 120) * dy, 20, 210);
                double x = v.I("x", 25) * dx, y = v.I("y", 25) * dy;
                string label = v.S("type") == "clock" ? DateTime.Now.ToString("HH:mm") : v.S("name");
                var text = Txt(label, 11, true, v.S("fg", "#FFFFFF"));
                text.HorizontalAlignment = HorizontalAlignment.Center;
                text.TextAlignment = TextAlignment.Center;
                var b = new Border { Background = Brush(v.S("bg", "#1E2430"), 208), Width = width, Height = height, CornerRadius = new(5), Child = text };
                Canvas.SetLeft(b, Math.Clamp(x, 0, Math.Max(0, overlay.ActualWidth - width)));
                Canvas.SetTop(b, Math.Clamp(y, 0, Math.Max(0, preview.Height - height)));
                overlay.Children.Add(b);
            }
            if (!vm.Safe && vm.Active != "gaming" && S["nexus"] is Obj nx && nx.B("enabled"))
            {
                foreach (var v in nx.A("docks").OfType<Obj>())
                {
                    if (!v.B("enabled", true) || (v.S("screen") != "" && v.S("screen") != display.S("id")))
                        continue;
                    var edge = v.S("edge", "bottom");
                    bool vertical = edge is "left" or "right";
                    var count = Math.Clamp(v.A("items").Count, 1, 12);
                    double width = vertical ? 24 : count * 17 + 16;
                    double height = vertical ? count * 17 + 16 : 24;
                    double x = edge == "left" ? 8 : edge == "right" ? overlay.ActualWidth - width - 8 : (overlay.ActualWidth - width) / 2;
                    double y = edge == "top" ? 8 : edge == "bottom" ? preview.Height - height - 8 : (preview.Height - height) / 2;
                    var b = new Border
                    {
                        Background = Brush(v.S("backgroundColor", "#181C24"), 215),
                        BorderBrush = Brush(v.S("accentColor", WorkspaceAccent), 180),
                        BorderThickness = new Thickness(1),
                        Width = width,
                        Height = height,
                        CornerRadius = new CornerRadius(10),
                        Child = Txt(string.Join(vertical ? "\n" : " ", Enumerable.Repeat("▪", count)), 10, true, v.S("accentColor", "#E8FF39"))
                    };
                    ((TextBlock)b.Child).HorizontalAlignment = HorizontalAlignment.Center;
                    ((TextBlock)b.Child).VerticalAlignment = VerticalAlignment.Center;
                    Canvas.SetLeft(b, Math.Clamp(x, 0, Math.Max(0, overlay.ActualWidth - width)));
                    Canvas.SetTop(b, Math.Clamp(y, 0, Math.Max(0, preview.Height - height)));
                    overlay.Children.Add(b);
                }
            }
        };
    }
}
