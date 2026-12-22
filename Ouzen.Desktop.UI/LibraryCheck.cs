using Windows.Graphics.Imaging;
using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;

namespace Ouzen;

internal sealed partial class MainWindow
{
    // Only the integration script on a clean, hosted VM sets these flags.
    static bool CheckLibrary => Environment.GetEnvironmentVariable("OUZEN_CHECK_UI") == "1"
        && Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT") == "github-hosted"
        && Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true";

    async Task CheckLibraryAsync()
    {
        if (!CheckLibrary || vm.Page != "walls") return;
        await Task.Delay(480);
        if (closed) return;
        var current = AppWindow.Size;
        AppWindow.Resize(new Windows.Graphics.SizeInt32(current.Width+1536-(int)root.ActualWidth,
                                                        current.Height+864-(int)root.ActualHeight));
        await Task.Delay(1400);
        if (closed) return;
        if (vm.Walls.Count != 9 || vm.Selected?.Name != "Mountain Lake" ||
            items.Children.FirstOrDefault() is not Grid grid || grid.Children.Count != 9 ||
            inspector.Visibility != Visibility.Visible || coverImages.Values.Count(b=>b.PixelWidth>0)<9)
            throw new InvalidOperationException($"Library not rendered. {vm.Walls.Count} records, {coverImages.Values.Count(b=>b.PixelWidth>0)} images");
        var file = Path.Combine(Library.Root, Ar ? "Library-AR.png" : "Library-EN.png");
        var bitmap = new RenderTargetBitmap();
        await bitmap.RenderAsync(root);
        var buffer = await bitmap.GetPixelsAsync();
        using (var output = File.Create(file).AsRandomAccessStream())
        {
            var writer = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, output);
            writer.SetPixelData(BitmapPixelFormat.Bgra8,BitmapAlphaMode.Premultiplied,
                (uint)bitmap.PixelWidth,(uint)bitmap.PixelHeight,96,96,buffer.ToArray());
            await writer.FlushAsync();
        }
        Program.Log($"Library capture {bitmap.PixelWidth}x{bitmap.PixelHeight} · columns {grid.ColumnDefinitions.Count}");
        static Button? FindButton(DependencyObject node, string name)
        {
            if (node is Button b && AutomationProperties.GetName(b) == name) return b;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
                if (FindButton(VisualTreeHelper.GetChild(node,i), name) is Button result) return result;
            return null;
        }
        async Task Press(string name)
        {
            var b = FindButton(root,name) ?? throw new InvalidOperationException("Missing button " + name);
            var provider = (IInvokeProvider)new ButtonAutomationPeer(b).GetPattern(PatternInterface.Invoke);
            provider.Invoke();
            await Task.Delay(360);
        }
        await Press("Forest River");
        if (vm.Selected?.Name != "Forest River" || !optionsId.StartsWith(vm.Selected.Path))
            throw new InvalidOperationException("Selection did not update the inspector");
        await Press(L("Video","فيديو"));
        if (vm.Filter != "video" || vm.Selected?.Name != "Night City" || vm.Filtered().Count() != 4)
            throw new InvalidOperationException("Video filter");
        search.Text = "rainy";
        await Task.Delay(670);
        if (vm.Selected?.Name != "Rainy Window" || vm.Filtered().Count() != 1)
            throw new InvalidOperationException("Search and filter");
        await Press(L("Gallery","المعرض"));
        if (!gallery || vm.Filter != "all" || vm.Query.Length != 0 || GalleryItems().Count() != 10)
            throw new InvalidOperationException("Gallery");
        await Press(L("Library","المكتبة"));
        if (gallery || vm.Selected?.Name!="Mountain Lake")
            throw new InvalidOperationException("Library tab");
        Program.Log("Interaction checks passed " + (Ar ? "ar" : "en"));
    }
}
