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
        if (name is "Themes")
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
        if(Environment.GetEnvironmentVariable("OUZEN_CHECK_FILES")=="1"){
            await CheckFileManagerAsync();
            return;
        }
        if(Environment.GetEnvironmentVariable("OUZEN_CHECK_ORGANIZER") is "bootstrap" or "startup"){
            await CheckOrganizerAsync(Environment.GetEnvironmentVariable("OUZEN_CHECK_ORGANIZER")!);
            return;
        }
        await Task.Delay(480);
        if (closed) return;
        var current = AppWindow.Size;
        AppWindow.Resize(new Windows.Graphics.SizeInt32(current.Width+1536-(int)root.ActualWidth,
                                                        current.Height+864-(int)root.ActualHeight));
        await Task.Delay(1400);
        if (closed) return;
        if(Environment.GetEnvironmentVariable("OUZEN_CHECK_NOTICE")=="1")
        {
            var expected=Environment.GetEnvironmentVariable("OUZEN_CHECK_EXPECTED_VERSION")??"1.10.0";
            if(!Notice.IsOpen || Notice.ActionButton==null || !Notice.Message.Contains(expected))
                throw new InvalidOperationException("Missing release notice");
            Program.Log("Release notification passed "+(Ar?"AR":"EN"));
            Notice.IsOpen=false;
        }
        await Capture("Home");
        await Press(L("Wallpapers","الخلفيات"));
        await Task.Delay(800);
        if(vm.Walls.Count!=0 || inspector.Visibility==Visibility.Visible) throw new InvalidOperationException("Expected an empty collection");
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
            var b=FindButton(root,name);
            for(int attempt=0;b==null && attempt<15;attempt++){await Task.Delay(120);b=FindButton(root,name);}
            if(b==null)throw new InvalidOperationException("Missing button " + name);
            var provider = (IInvokeProvider)new ButtonAutomationPeer(b).GetPattern(PatternInterface.Invoke);
            provider.Invoke();
            await Task.Delay(360);
        }
        var fixture=Path.Combine(Library.Assets,"Ouzen.png");
        await AddFiles([fixture]);
        if(vm.Walls.Count!=1 || vm.Selected?.Name!="Ouzen")throw new InvalidOperationException("Local import");
        await Press(L("Video","فيديو"));
        if(vm.Filter!="video"||vm.Filtered().Any())throw new InvalidOperationException("Video filter");
        await Press(L("Starred","المفضّلة"));
        if(!gallery || GalleryItems().Any())throw new InvalidOperationException("Favorites");
        await Press(L("Library","المكتبة"));
        search.Text="ouze";await Task.Delay(650);
        if(vm.Filtered().Count()!=1)throw new InvalidOperationException("Search");
        search.Text="";await Task.Delay(650);
        await Press("Ouzen");
        if(!wallDetail)throw new InvalidOperationException("No wallpaper details");
        await Capture("Details");
        await Press(L("Back to library","العودة إلى المكتبة"));
        db.Exec("DELETE FROM media WHERE path=$p0",fixture);vm.Selected=null;
        await Press(L("Widgets","الويدجت"));
        await Capture("Widgets");
        cardDark=true;dotFace=true;Draw();
        await Task.Delay(550);await Capture("Widgets-Dark");
        int widgets=S.A("widgets").Count;
        var previous=S.A("widgets").ToJsonString();
        // Let charts accumulate real readings on the test machine.
        for(int n=0;n<8;n++){
            await Pipe.Ask(new Obj{{"cmd","metrics"}});
            await Task.Delay(550);
        }
        await Press(L("Live","حيّة"));
        foreach(bool night in new[]{true,false}){
            if(!night)await Press(L("White","فاتح"));
            int left=300;
            while(LiveDesigns.Any(face=>!ArabicDesign(face.id)&&!CollectionWidgetDesigns.Is(face.id)&&!thumbs.ContainsKey((face.id,night,Ar)))&&--left>0)await Task.Delay(100);
            if(!liveMode||left==0)throw new InvalidOperationException("Live previews "+thumbs.Count);
            await Capture(night?"Live-Dark":"Live");
            if(Environment.GetEnvironmentVariable("OUZEN_CHECK_REFERENCES")=="1")
            {
                string theme=night?"Dark":"Light", lang=Ar?"AR":"EN";
                foreach(var id in new[]{"instrument","metro","bento","prism","glassfocus","matrixclock","zenplayer","terminaltrace"})
                {
                    var frame=thumbs[(id,night,Ar)].image;
                    if(frame.PixelWidth<1||frame.PixelHeight<1)throw new InvalidOperationException("Invalid reference preview "+id);
                    var file=Path.Combine(Library.Root,$"Reference-{id}-{theme}-{lang}.png");
                    using var output=File.Create(file).AsRandomAccessStream();
                    var writer=await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId,output);
                    writer.SetPixelData(BitmapPixelFormat.Bgra8,BitmapAlphaMode.Premultiplied,
                        (uint)frame.PixelWidth,(uint)frame.PixelHeight,96,96,frame.PixelBuffer.ToArray());
                    await writer.FlushAsync();
                }
                scroll.ChangeView(null,scroll.ScrollableHeight,null,true);
                await Capture("Live-References-"+theme);
                scroll.ChangeView(null,0,null,true);
                await Task.Delay(300);
            }
        }
        await Press(L("Arabic","عربية"));
        foreach(bool night in new[]{true,false}){
            await Press(night?L("Dark","داكن"):L("White","فاتح"));
            int left=300;
            while(LiveDesigns.Any(face=>ArabicDesign(face.id)&&!thumbs.ContainsKey((face.id,night,Ar)))&&--left>0)await Task.Delay(100);
            if(left==0||!arabicMode)throw new InvalidOperationException("Arabic live previews");
        }
        await Press(L("Collections","المجموعات"));
        foreach(bool night in new[]{true,false}){
            await Press(night?L("Dark","داكن"):L("White","فاتح"));
            int left=400;
            while(CollectionWidgetDesigns.Definitions.Any(face=>!thumbs.ContainsKey((face.id,night,Ar)))&&--left>0)await Task.Delay(100);
            if(left==0||!collectionMode)throw new InvalidOperationException("Collection live previews");
        }
        if(S.A("widgets").ToJsonString()!=previous)throw new InvalidOperationException("Collection previews changed saved widgets");
        await Press(L("Live","حيّة"));
        await Press(L("Activity rings","حلقات الأداء"));await Task.Delay(540);
        if(!widgetEditor||S.A("widgets").Count!=widgets+1||CurrentPanel()?.S("type")!="rings")
            throw new InvalidOperationException("Add activity rings");
        await Press(L("Undo","تراجع"));await Task.Delay(500);
        if(S.A("widgets").ToJsonString()!=previous)throw new InvalidOperationException("Previous widgets changed");
        widgetEditor=false;Draw();await Task.Delay(340);
        await Press(L("Studio","ناعم"));
        Program.Log($"Live collection passed. All {LiveDesigns.Length*2} previews loaded and previous widgets preserved.");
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
