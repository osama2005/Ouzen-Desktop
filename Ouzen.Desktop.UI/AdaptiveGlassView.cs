using Microsoft.UI.Xaml.Automation;
using Windows.Graphics.Imaging;

namespace Ouzen;

internal sealed partial class MainWindow
{
    const string AdaptiveGlassKey="workspaceAdaptiveGlass";
    string adaptivePath="";
    string? adaptiveSample;
    bool adaptiveLoading,adaptiveAttempted,adaptiveWorkerRunning;
    int adaptiveGeneration;
    VisualDesignLogic.Glass? adaptivePaint;
    bool AdaptiveGlassEnabled=>AppearanceStyle.B(AdaptiveGlassKey);
    bool AdaptiveGlassEligible=>AdaptiveGlassEnabled&&WorkspaceGlass<100&&!S.B("accessContrast")&&!vm.Safe&&
        vm.Active is not ("gaming" or "battery")&&S.S("quality")!="low"&&ReadCaptionHighContrast()==false;
    string AdaptiveWallpaperPath()=>vm.Displays.OfType<Obj>().FirstOrDefault(d=>d.B("primary"))?.S("current")??"";
    void ResetAdaptiveGlassCache()
    {
        adaptiveGeneration++;
        adaptivePath="";adaptiveSample=null;adaptiveAttempted=adaptiveLoading=false;adaptivePaint=null;
    }
    void UpdateAdaptiveGlass()
    {
        adaptivePaint=null;
        if(!AdaptiveGlassEligible)
        {
            if(adaptiveLoading||(!AdaptiveGlassEnabled&&adaptiveAttempted))ResetAdaptiveGlassCache();
            return;
        }
        var path=AdaptiveWallpaperPath();
        if(!string.Equals(path,adaptivePath,StringComparison.OrdinalIgnoreCase))
        {
            ResetAdaptiveGlassCache();adaptivePath=path;
        }
        if(path.Length==0)return;
        if(adaptiveSample!=null)
        {
            var colors=Palette;
            adaptivePaint=VisualDesignLogic.TintGlass(surface,elevated,adaptiveSample,colors.Background,
                WorkspaceGradients?Tint(colors.Background,colors.Surface,.32):colors.Background,fg,muted,WorkspaceGlass,WorkspaceGradients);
            return;
        }
        if(adaptiveAttempted||adaptiveLoading||adaptiveWorkerRunning)return;
        adaptiveAttempted=adaptiveLoading=adaptiveWorkerRunning=true;
        int generation=adaptiveGeneration;
        _=SampleAdaptiveGlassAsync(path,generation);
    }
    async Task SampleAdaptiveGlassAsync(string path,int generation)
    {
        string? sample=null;
        try
        {
            // Local fixed drive only, no network/reparse/offline files.
            // Decode to at most 48x48 once for this actual wallpaper path.
            sample=await Task.Run(async()=>{
                if(!TimeAppearanceLogic.LocalStill(path)||new FileInfo(path).Length>64L*1024*1024)return null;
                using var input=await (await StorageFile.GetFileFromPathAsync(path)).OpenReadAsync();
                var decoder=await BitmapDecoder.CreateAsync(input);
                if(decoder.PixelWidth==0||decoder.PixelHeight==0||(long)decoder.PixelWidth*decoder.PixelHeight>70_000_000)return null;
                double ratio=Math.Min(1,48d/Math.Max(decoder.PixelWidth,decoder.PixelHeight));
                var transform=new BitmapTransform{ScaledWidth=Math.Max(1u,(uint)(decoder.PixelWidth*ratio)),ScaledHeight=Math.Max(1u,(uint)(decoder.PixelHeight*ratio))};
                var pixels=await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8,BitmapAlphaMode.Straight,transform,
                    ExifOrientationMode.IgnoreExifOrientation,ColorManagementMode.ColorManageToSRgb);
                return VisualDesignLogic.DominantBgra(pixels.DetachPixelData());
            });
        }
        catch(Exception error){Program.Log("Adaptive glass sample unavailable "+error.GetType().Name);}
        DispatcherQueue.TryEnqueue(()=>{
            adaptiveWorkerRunning=false;
            if(closed)return;
            if(generation!=adaptiveGeneration)
            {
                if(AdaptiveGlassEligible)Draw(); // new path gets its own bounded sample
                return;
            }
            adaptiveLoading=false;adaptiveSample=sample;
            if(AdaptiveGlassEligible&&string.Equals(path,AdaptiveWallpaperPath(),StringComparison.OrdinalIgnoreCase))
            {
                double offset=scroll.VerticalOffset;
                Draw();
                if(OnAppearancePage)DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low,
                    ()=>{if(!closed&&OnAppearancePage)scroll.ChangeView(null,Math.Min(offset,scroll.ScrollableHeight),null,true);});
            }
        });
    }
    void AdaptiveGlassOption(StackPanel panel,Obj draft)
    {
        var toggle=Toggle(panel,L("Adaptive glass from desktop wallpaper","زجاجية متكيّفة مع خلفية سطح المكتب"),draft.B(AdaptiveGlassKey),value=>{
            if(rendering)return;
            draft[AdaptiveGlassKey]=value;QueueAppearancePreview();
        });
        AutomationProperties.SetAutomationId(toggle,"Ouzen.Appearance.AdaptiveGlass");
        string state=!AdaptiveGlassEnabled?L("Off · palette only","متوقفة · ألوان الثيم فقط"):
            !AdaptiveGlassEligible?L("Paused in solid, safe, high-contrast or low-power mode","متوقفة مع النمط الصلب أو الآمن أو التباين العالي أو توفير الطاقة"):
            (adaptiveLoading||adaptiveWorkerRunning)?L("Sampling the local wallpaper…","جارٍ أخذ عينة من الخلفية المحلية…"):
            adaptivePaint is {Tinted:true}?L("Active · contrast checked","نشطة · تم فحص التباين"):
            adaptiveSample!=null?L("Palette retained for readability","حُفظت ألوان الثيم لضمان القراءة"):
            L("No available local still wallpaper · palette retained","لا توجد خلفية ثابتة محلية متاحة · حُفظت ألوان الثيم");
        var status=Hint(state);
        AutomationProperties.SetAutomationId(status,"Ouzen.Appearance.AdaptiveGlass.State");
        AutomationProperties.SetName(status,state);
        panel.Children.Add(status);
        if(adaptivePaint is {Tinted:true} paint)
        {
            var sample=Txt(paint.Start+" · "+paint.End,13,true,fg);
            sample.FlowDirection=FlowDirection.LeftToRight;
            AutomationProperties.SetAutomationId(sample,"Ouzen.Appearance.AdaptiveGlass.Tint");
            AutomationProperties.SetName(sample,sample.Text);
            panel.Children.Add(Pair(new Border{Background=Brush(paint.Start),Width=26,Height=22,CornerRadius=new(6)},sample));
        }
        var refresh=Act(L("Re-sample wallpaper","إعادة أخذ عينة من الخلفية"),()=>{ResetAdaptiveGlassCache();Draw();});
        refresh.IsEnabled=AdaptiveGlassEligible&&!adaptiveLoading&&!adaptiveWorkerRunning;
        AutomationProperties.SetAutomationId(refresh,"Ouzen.Appearance.AdaptiveGlass.Refresh");
        panel.Children.Add(refresh);
        panel.Children.Add(Hint(L("The current primary display image is sampled locally once; only decorative card glass changes. No wallpaper, accent or Windows setting is changed.",
            "تؤخذ عينة محلية من خلفية الشاشة الأساسية مرة واحدة؛ يتغير زجاج البطاقات الزخرفي فقط. لا تُغيّر الخلفية أو لون التمييز أو إعدادات ويندوز.")));
    }
}
