using Microsoft.UI.Xaml.Hosting;
namespace Ouzen;
internal sealed partial class MainWindow
{
    readonly Windows.UI.ViewManagement.UISettings motionSettings = new();
    void Transition(long started)
    {
        if(CheckLibrary)
        {
            var name=vm.Page;
            void Frame(object? sender,object args)
            {
                CompositionTarget.Rendering-=Frame;
                Program.Log($"Frame {name} {Stopwatch.GetElapsedTime(started).TotalMilliseconds:F1} ms");
            }
            CompositionTarget.Rendering+=Frame;
        }
        // Only animate the new content. The sidebar and all controls stay interactive.
        try
        {
            var content=Find<Grid>("ContentArea");
            var visual=ElementCompositionPreview.GetElementVisual(content);
            visual.StopAnimation("Opacity");
            visual.Opacity=1;
            if (S.B("reduceMotion") || !motionSettings.AnimationsEnabled || vm.Active is "gaming" or "battery" || S.S("quality")=="low") return;
            var fade=visual.Compositor.CreateScalarKeyFrameAnimation();
            fade.InsertKeyFrame(0,.74f);
            fade.InsertKeyFrame(1,1f);
            fade.Duration=TimeSpan.FromMilliseconds(115);
            visual.StartAnimation("Opacity",fade);
        }
        catch (Exception e) { Program.Log("Transition unavailable " + e.Message); }
    }
}
