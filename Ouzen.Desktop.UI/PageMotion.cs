using Microsoft.UI.Xaml.Hosting;
namespace Ouzen;
internal sealed partial class MainWindow
{
    readonly Windows.UI.ViewManagement.UISettings motionSettings = new();
    bool IsMotionAllowed=>!S.B("reduceMotion") && motionSettings.AnimationsEnabled
        && vm.Active is not ("gaming" or "battery") && S.S("quality")!="low";
    bool? lastRailCollapsed;
    void UpdateRailMotion()
    {
        var changed=lastRailCollapsed.HasValue&&lastRailCollapsed.Value!=collapsed;
        lastRailCollapsed=collapsed;
        if(!changed)return;
        try
        {
            var frame=ElementCompositionPreview.GetElementVisual(rail);
            frame.StopAnimation("Opacity");
            frame.StopAnimation("Scale");
            frame.Opacity=1;frame.Scale=System.Numerics.Vector3.One;
            if(!IsMotionAllowed)return;
            var enter=frame.Compositor.CreateVector3KeyFrameAnimation();
            enter.Duration=TimeSpan.FromMilliseconds(200);
            enter.InsertKeyFrame(0,new(collapsed ? .91f : .86f,1,1));
            enter.InsertKeyFrame(1,System.Numerics.Vector3.One,
                frame.Compositor.CreateCubicBezierEasingFunction(new(.20f,.78f),new(.28f,1f)));
            frame.CenterPoint=System.Numerics.Vector3.Zero;
            frame.StartAnimation("Scale",enter);
        }
        catch(Exception e) { Program.Log("Sidebar motion unavailable "+e.Message); }
    }
    void PlayWorkspaceSound()
    {
        if(!S.B("uiSounds")||vm.Active is "gaming" or "battery"||S.S("quality")=="low")return;
        try
        {
            // Only this navigation event enables the stock sound; no loop or asset.
            var prior=ElementSoundPlayer.State;
            try
            {
                ElementSoundPlayer.State=ElementSoundPlayerState.On;
                ElementSoundPlayer.Play(ElementSoundKind.MoveNext);
            }
            finally { ElementSoundPlayer.State=prior; }
        }
        catch(Exception e) { Program.Log("Navigation sound unavailable "+e.Message); }
    }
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
            visual.StopAnimation("Scale");
            visual.Scale=System.Numerics.Vector3.One;
            visual.Opacity=1;
            if (!IsMotionAllowed) return;
            var fade=visual.Compositor.CreateScalarKeyFrameAnimation();
            var ease=visual.Compositor.CreateCubicBezierEasingFunction(new(.17f,.84f),new(.27f,1f));
            visual.CenterPoint=new((float)content.ActualWidth*.5f,(float)content.ActualHeight*.5f,0);
            var slide=visual.Compositor.CreateVector3KeyFrameAnimation();
            slide.InsertKeyFrame(0,new System.Numerics.Vector3(.985f,.985f,1));
            slide.InsertKeyFrame(1,System.Numerics.Vector3.One,ease);
            slide.Duration=TimeSpan.FromMilliseconds(205);
            visual.StartAnimation("Scale",slide);
            fade.InsertKeyFrame(0,.80f);
            fade.InsertKeyFrame(1,1f,ease);
            fade.Duration=TimeSpan.FromMilliseconds(165);
            visual.StartAnimation("Opacity",fade);
        }
        catch (Exception e) { Program.Log("Transition unavailable " + e.Message); }
    }
}
