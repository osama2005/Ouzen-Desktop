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

    async Task Capture(string name)
    {
        await Task.Delay(460);
        if(closed)return;
        if (name is "Library" or "Themes")
        {
            var grid = items.Children.OfType<Grid>().First();
            foreach (var card in grid.Children.OfType<FrameworkElement>())
            {
                var area = card.TransformToVisual(scroll).TransformBounds(new Windows.Foundation.Rect(0, 0, card.ActualWidth, card.ActualHeight));
                if (area.Left < -1 || area.Right > scroll.ActualWidth+1 || area.Width < 100)
                    throw new InvalidOperationException($"{name} card outside viewport {area} / {scroll.ActualWidth}");
            }
        }
        var file = Path.Combine(Library.Root, name+(Ar?"-AR.png":"-EN.png"));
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
        Program.Log($"Screen {name} {bitmap.PixelWidth}x{bitmap.PixelHeight}");
    }
    async Task CheckLibraryAsync()
    {
        if(!CheckLibrary)return;
        if(vm.Page!="home")throw new InvalidOperationException("Expected dashboard startup, got "+vm.Page);
        await Task.Delay(480);
        if (closed) return;
        var current = AppWindow.Size;
        AppWindow.Resize(new Windows.Graphics.SizeInt32(current.Width+1536-(int)root.ActualWidth,
                                                        current.Height+864-(int)root.ActualHeight));
        await Task.Delay(1400);
        if (closed) return;
        if(Environment.GetEnvironmentVariable("OUZEN_CHECK_NOTICE")=="1")
        {
            if(!Notice.IsOpen || Notice.ActionButton==null || !Notice.Message.Contains("1.2.0"))
                throw new InvalidOperationException("Missing release notice");
            Program.Log("Release notification passed "+(Ar?"AR":"EN"));
            Notice.IsOpen=false;
        }
        await Capture("Home");
        await Press(L("Wallpapers","الخلفيات"));
        await Task.Delay(800);
        if (vm.Walls.Count != 9 || vm.Selected?.Name != "Mountain Lake" ||
            items.Children.FirstOrDefault() is not Grid grid || grid.Children.Count != 9 ||
            inspector.Visibility != Visibility.Visible || coverImages.Values.Count(b=>b.PixelWidth>0)<9)
            throw new InvalidOperationException($"Library not rendered. {vm.Walls.Count} records, {coverImages.Values.Count(b=>b.PixelWidth>0)} images");
        await Capture("Library");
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
        await Press("Mountain Lake");
        if(!wallDetail)throw new InvalidOperationException("No wallpaper details");
        await Capture("Details");
        await Press(L("Back to library","العودة إلى المكتبة"));
        await Press(L("Widgets","الويدجت"));
        await Capture("Widgets");
        int widgets=S.A("widgets").Count;
        await Press(L("Digital clock","ساعة رقمية"));
        await Task.Delay(530);
        if(!widgetEditor || S.A("widgets").Count!=widgets+1)throw new InvalidOperationException("Create clock");
        await Capture("Editor");
        await Press(L("Duplicate","تكرار"));
        await Task.Delay(400);
        if(S.A("widgets").Count!=widgets+2)throw new InvalidOperationException("Duplicate widget");
        await Press(L("Undo","تراجع"));
        await Task.Delay(400);
        if(S.A("widgets").Count!=widgets+1)throw new InvalidOperationException("Undo duplicate");
        await Press(L("Undo","تراجع"));
        await Task.Delay(400);
        if(S.A("widgets").Count!=widgets)throw new InvalidOperationException("Undo creation");
        await Press(L("Redo","إعادة"));
        await Task.Delay(350);
        if(S.A("widgets").Count!=widgets+1)throw new InvalidOperationException("Redo after empty library");
        await Press(L("Undo","تراجع"));
        await Task.Delay(350);
        if(S.A("widgets").Count!=widgets)throw new InvalidOperationException("Widget cleanup");
        await Press(L("Dock","شريط التطبيقات"));
        await Capture("Dock");
        await Press(L("Desktop Organization","تنظيم سطح المكتب"));
        await Capture("Groups");
        await Press(L("Games","الألعاب"));
        await Task.Delay(440);
        if(S.A("groups").Count!=1)throw new InvalidOperationException("Cannot create a group");
        await Press(L("Undo","تراجع"));
        await Task.Delay(460);
        if(S.A("groups").Count!=0)throw new InvalidOperationException("Group undo failed");
        foreach(var (index,name) in new[]{(5,"Themes"),(6,"Personalization"),(7,"Profiles"),(8,"Monitor"),(9,"Settings"),(10,"About")})
        {
            Go(Program.Pages[index]);
            if(index==8)await Task.Delay(2150);
            await Capture(name);
            if(vm.Page!=Program.Pages[index])throw new InvalidOperationException("Navigation: "+name);
        }
        Go("settings");
        tab="appearance"; Draw();
        await Capture("Appearance");
        tab="updates"; Draw();
        await Capture("Updates");
        Go("walls");
        await Task.Delay(350);
        Program.Log("Interaction checks passed " + (Ar ? "ar" : "en"));
    }
}
