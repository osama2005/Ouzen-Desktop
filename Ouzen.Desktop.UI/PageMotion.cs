using Microsoft.UI.Xaml.Hosting;
namespace Ouzen;
internal sealed partial class MainWindow
{
    readonly Windows.UI.ViewManagement.UISettings motionSettings = new();
    bool IsMotionAllowed=>!AppearanceStyle.B("reduceMotion") && motionSettings.AnimationsEnabled
        && vm.Active is not ("gaming" or "battery") && S.S("quality")!="low";
    bool? lastRailCollapsed;
    bool? lastRailRtl;
    void UpdateRailMotion()
    {
        var changed=lastRailCollapsed.HasValue &&
            (lastRailCollapsed.Value!=collapsed || lastRailRtl!=Ar);
        lastRailCollapsed=collapsed;
        lastRailRtl=Ar;
        try
        {
            if(!changed && IsMotionAllowed)return;
            var frame=ElementCompositionPreview.GetElementVisual(rail);
            frame.StopAnimation("Opacity");
            frame.StopAnimation("Scale");
            frame.Opacity=1;frame.Scale=System.Numerics.Vector3.One;
            if(!IsMotionAllowed)return;
            // Render-thread only, with the outer rail edge as anchor (right in
            // Arabic). No timer or repeated layout invalidation.
            var compositor=frame.Compositor;
            var ease=compositor.CreateCubicBezierEasingFunction(new(.18f,.78f),new(.26f,1f));
            var enter=compositor.CreateVector3KeyFrameAnimation();
            enter.Duration=TimeSpan.FromMilliseconds(235);
            enter.InsertKeyFrame(0,new(collapsed ? .88f : .74f,1,1));
            enter.InsertKeyFrame(1,System.Numerics.Vector3.One,ease);
            frame.CenterPoint=new(Ar ? (float)Math.Max(0,RailWidth-rail.Margin.Left-rail.Margin.Right) : 0,0,0);
            frame.StartAnimation("Scale",enter);
            var fade=compositor.CreateScalarKeyFrameAnimation();
            fade.Duration=TimeSpan.FromMilliseconds(175);
            fade.InsertKeyFrame(0,.82f);
            fade.InsertKeyFrame(1,1f,ease);
            frame.StartAnimation("Opacity",fade);
        }
        catch(Exception e) { Program.Log("Sidebar motion unavailable "+e.Message); }
    }
    void PlayWorkspaceSound()
    {
        if(!AppearanceStyle.B("uiSounds")||vm.Active is "gaming" or "battery"||S.S("quality")=="low")return;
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
            visual.CenterPoint=new(Ar?(float)content.ActualWidth:0,0,0);
            var slide=visual.Compositor.CreateVector3KeyFrameAnimation();
            slide.InsertKeyFrame(0,new System.Numerics.Vector3(.985f,.985f,1));
            slide.InsertKeyFrame(1,System.Numerics.Vector3.One,ease);
            slide.Duration=TimeSpan.FromMilliseconds(235);
            visual.StartAnimation("Scale",slide);
            fade.InsertKeyFrame(0,.87f);
            fade.InsertKeyFrame(1,1f,ease);
            fade.Duration=TimeSpan.FromMilliseconds(165);
            visual.StartAnimation("Opacity",fade);
        }
        catch (Exception e) { Program.Log("Transition unavailable " + e.Message); }
    }
}
