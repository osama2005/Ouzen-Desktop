using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media.Animation;
namespace Ouzen;
internal sealed partial class MainWindow
{
    readonly Windows.UI.ViewManagement.UISettings motionSettings = new();
    bool runtimePressure, runtimeBatterySaver;
    bool adaptivePollBusy;
    DispatcherTimer? adaptivePoll;
    void SyncAdaptiveMotion(){
        if(!S.B("adaptiveMotion")&&!S.B("autoBatterySaver")){
            adaptivePoll?.Stop();runtimePressure=runtimeBatterySaver=false;return;
        }
        if(adaptivePoll==null){
            adaptivePoll=new DispatcherTimer{Interval=TimeSpan.FromSeconds(4)};
            adaptivePoll.Tick+=async (_,_)=>{
                if(closed||minimized||busy||modal||adaptivePollBusy)return;
                adaptivePollBusy=true;
                bool wasReduced=AdaptiveMotionReduced;
                try{
                    var result=await Pipe.Ask(new Obj{{"cmd","status"}});
                    if(closed)return;
                    runtimePressure=result.B("adaptivePressure");
                    runtimeBatterySaver=result.B("autoBatteryActive");
                }catch{runtimePressure=runtimeBatterySaver=false;}
                finally{
                    adaptivePollBusy=false;
                    if(!closed&&wasReduced!=AdaptiveMotionReduced)RefreshNeonPolicy();
                }
            };
            Closed+=(_,_)=>adaptivePoll.Stop();
        }
        if(!adaptivePoll.IsEnabled)adaptivePoll.Start();
    }
    bool AdaptiveMotionReduced=>S.B("adaptiveMotion")&&runtimePressure||S.B("autoBatterySaver")&&runtimeBatterySaver;
    bool IsMotionAllowed=>!AdaptiveMotionReduced && !AppearanceStyle.B("reduceMotion") && motionSettings.AnimationsEnabled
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
            // Render-thread transition for the compact top navigation row.
            // No timer or repeated layout invalidation.
            var compositor=frame.Compositor;
            var ease=compositor.CreateCubicBezierEasingFunction(new(.18f,.78f),new(.26f,1f));
            var enter=compositor.CreateVector3KeyFrameAnimation();
            enter.Duration=TimeSpan.FromMilliseconds(190);
            enter.InsertKeyFrame(0,new(collapsed ? .97f : .94f,1,1));
            enter.InsertKeyFrame(1,System.Numerics.Vector3.One,ease);
            frame.CenterPoint=new((float)Math.Max(0,rail.ActualWidth/2),0,0);
            frame.StartAnimation("Scale",enter);
            var fade=compositor.CreateScalarKeyFrameAnimation();
            fade.Duration=TimeSpan.FromMilliseconds(145);
            fade.InsertKeyFrame(0,.93f);
            fade.InsertKeyFrame(1,1f,ease);
            frame.StartAnimation("Opacity",fade);
        }
        catch(Exception e) { Program.Log("Top menu motion unavailable "+e.Message); }
    }
    void PlayWorkspaceSound()
    {
        if(QuickFocusQuiet||!AppearanceStyle.B("uiSounds")||vm.Active is "gaming" or "battery"||S.S("quality")=="low")return;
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
        // Only animate the new content. The top menu and all controls stay interactive.
        try
        {
            var content=Find<Grid>("ContentArea");
            var visual=ElementCompositionPreview.GetElementVisual(content);
            visual.StopAnimation("Opacity");
            visual.StopAnimation("Scale");
            // Translation is a vector on the XAML visual's property set, not
            // a direct Visual property. Enable it before resetting that vector.
            ElementCompositionPreview.SetIsTranslationEnabled(content,true);
            visual.Properties.StopAnimation("Translation");
            visual.Properties.InsertVector3("Translation",System.Numerics.Vector3.Zero);
            visual.Scale=System.Numerics.Vector3.One;
            visual.Opacity=1;
            if (!IsMotionAllowed) return;
            var fade=visual.Compositor.CreateScalarKeyFrameAnimation();
            var ease=visual.Compositor.CreateCubicBezierEasingFunction(new(.17f,.84f),new(.27f,1f));
            visual.CenterPoint=new(Ar?(float)content.ActualWidth:0,0,0);
            var timing=VisualDesignLogic.Page(Ar);
            var slide=visual.Compositor.CreateVector3KeyFrameAnimation();
            slide.InsertKeyFrame(0,new System.Numerics.Vector3(timing.X*.55f,timing.Y*.6f,0));
            slide.InsertKeyFrame(1,System.Numerics.Vector3.Zero,ease);
            slide.Duration=TimeSpan.FromMilliseconds(Math.Min(165,timing.Duration));
            visual.Properties.StartAnimation("Translation",slide);
            fade.InsertKeyFrame(0,.94f);
            fade.InsertKeyFrame(1,1f,ease);
            fade.Duration=TimeSpan.FromMilliseconds(Math.Min(155,timing.Fade));
            visual.StartAnimation("Opacity",fade);
        }
        catch (Exception e) { Program.Log("Transition unavailable " + e.Message); }
    }

    string? lastThemeMotion,lastRailColor;
    bool? lastRailLight;
    bool lastRailGradient;
    Storyboard? railColorMotion;
    void UpdateThemeMotion()
    {
        string railColor=RailBase;
        var key=$"{light}|{PaletteId}|{accent}|{railColor}|{Palette.Background}|{WorkspaceDensity}|{WorkspaceGlass}|{WorkspaceGradients}";
        bool changed=lastThemeMotion!=null&&lastThemeMotion!=key;
        string? previousRail=lastRailColor;
        bool sameMode=lastRailLight==light;
        bool previousGradient=lastRailGradient;
        lastThemeMotion=key;lastRailColor=railColor;lastRailLight=light;lastRailGradient=WorkspaceGradients;
        var panel=Find<Grid>("WorkspacePanel");
        try
        {
            // Any redraw replaces its paint brushes. Stop the former one-shot
            // clock before targeting the current brush; no repeated timer.
            railColorMotion?.Stop();railColorMotion=null;
            var v=ElementCompositionPreview.GetElementVisual(panel);
            if(!IsMotionAllowed){v.StopAnimation("Opacity");v.Opacity=1;return;}
            if(!changed)return;
            v.StopAnimation("Opacity");v.Opacity=1;
            // A very small actual color interpolation on the decorative
            // chassis only. Text, selected pill, buttons, title caption and
            // other UI states update immediately; cross-mode or unsafe
            // contrast uses only the existing bounded opacity animation.
            if(sameMode&&previousRail!=null&&previousRail!=railColor)
                AnimateRailColors(previousRail,railColor,previousGradient);
            var fade=v.Compositor.CreateScalarKeyFrameAnimation();
            fade.Duration=TimeSpan.FromMilliseconds(sameMode?175:210);
            // For light/dark the real accessible text/controls turn over
            // immediately; the chassis gently enters without ghosted text.
            fade.InsertKeyFrame(0,sameMode?.94f:.86f);
            fade.InsertKeyFrame(1,1f,v.Compositor.CreateCubicBezierEasingFunction(new(.18f,.78f),new(.24f,1f)));
            v.StartAnimation("Opacity",fade);
        }catch(Exception e){Program.Log("Theme motion unavailable "+e.Message);}
    }
    void AnimateRailColors(string previous,string current,bool previousGradient)
    {
        try
        {
            string oldEnd=previousGradient?Tint(previous,"#000000",.22):previous;
            string newEnd=WorkspaceGradients?Tint(current,"#000000",.22):current;
            // Check interpolation including both spatial gradient endpoints.
            // Require a margin above AA for current white labels and any
            // opt-in accent icons, otherwise don't interpolate.
            for(int i=0;i<=16;i++)
            {
                var a=Tint(previous,current,i/16d);
                var b=Tint(oldEnd,newEnd,i/16d);
                foreach(var shade in new[]{a,b})
                    if(Contrast(shade,"#F5F6F1")<5||Contrast(shade,RailIconInk)<5)return;
            }
            var storyboard=new Storyboard();
            void Add(DependencyObject target,string from,string to)
            {
                // Base paint is already final. FillBehavior.Stop leaves it
                // at the final value after the animation ends or is cancelled.
                var animation=new ColorAnimation {From=Colour(from),To=Colour(to),Duration=new Duration(TimeSpan.FromMilliseconds(175)),
                    FillBehavior=FillBehavior.Stop,EnableDependentAnimation=true};
                Storyboard.SetTarget(animation,target);
                Storyboard.SetTargetProperty(animation,"Color");
                storyboard.Children.Add(animation);
            }
            if(root.Background is LinearGradientBrush g&&g.GradientStops.Count==2)
            {Add(g.GradientStops[0],previous,current);Add(g.GradientStops[1],oldEnd,newEnd);}
            else if(root.Background is SolidColorBrush solid)Add(solid,previous,current);
            else return;
            railColorMotion=storyboard;
            storyboard.Completed+=(_,_)=>{if(ReferenceEquals(railColorMotion,storyboard))railColorMotion=null;};
            storyboard.Begin();
        }catch(Exception e){Program.Log("Decorative color animation unavailable "+e.Message);}
    }
    void AttachButtonMotion(Button b)
    {
        // Pointer-only feedback does not interfere with keyboard focus,
        // native touch/pointer routing or the underlying actual Click.
        void Scale(float value)
        {
            try
            {
                var v=ElementCompositionPreview.GetElementVisual(b);
                v.StopAnimation("Scale");
                v.CenterPoint=new((float)b.ActualWidth/2,(float)b.ActualHeight/2,0);
                if(!IsMotionAllowed){v.Scale=System.Numerics.Vector3.One;return;}
                var a=v.Compositor.CreateVector3KeyFrameAnimation();
                a.Duration=TimeSpan.FromMilliseconds(value<1?95:145);
                a.InsertKeyFrame(1,new System.Numerics.Vector3(value,value,1),
                    v.Compositor.CreateCubicBezierEasingFunction(new(.2f,.7f),new(.24f,1)));
                v.StartAnimation("Scale",a);
            }catch(Exception e){Program.Log("Button motion unavailable "+e.Message);}
        }
        bool pressed=false;
        void Reset(){if(!pressed)return;pressed=false;Scale(1);}
        b.AddHandler(UIElement.PointerPressedEvent,new Microsoft.UI.Xaml.Input.PointerEventHandler((_,_)=>{pressed=true;Scale(.98f);}),true);
        b.AddHandler(UIElement.PointerReleasedEvent,new Microsoft.UI.Xaml.Input.PointerEventHandler((_,_)=>Reset()),true);
        b.PointerCaptureLost+=(_,_)=>Reset();
        b.PointerCanceled+=(_,_)=>Reset();
        b.PointerExited+=(_,_)=>Reset();
    }
    void AttachCardHover(FrameworkElement card)
    {
        // Mouse-only micro-lift, not a new hit target or layout change.
        // Native button scaling continues to own press/capture feedback.
        void Move(float y)
        {
            try
            {
                ElementCompositionPreview.SetIsTranslationEnabled(card,true);
                var visual=ElementCompositionPreview.GetElementVisual(card);
                if(!IsMotionAllowed){visual.Properties.StopAnimation("Translation");visual.Properties.InsertVector3("Translation",System.Numerics.Vector3.Zero);return;}
                var a=visual.Compositor.CreateVector3KeyFrameAnimation();
                a.InsertExpressionKeyFrame(0,"this.StartingValue");
                a.InsertKeyFrame(1,new(0,y,0),visual.Compositor.CreateCubicBezierEasingFunction(new(.18f,.78f),new(.25f,1f)));
                a.Duration=TimeSpan.FromMilliseconds(y<0?130:165);
                visual.Properties.StartAnimation("Translation",a);
            }catch(Exception error){Program.Log("Card hover unavailable "+error.GetType().Name);}
        }
        card.PointerEntered+=(_,e)=>{if(e.Pointer.PointerDeviceType==Microsoft.UI.Input.PointerDeviceType.Mouse)Move(-2.5f);};
        card.PointerExited+=(_,e)=>{if(e.Pointer.PointerDeviceType==Microsoft.UI.Input.PointerDeviceType.Mouse)Move(0);};
        card.PointerCanceled+=(_,_)=>Move(0);
    }
    void AnimatePopup(FrameworkElement? content)
    {
        if(content==null||!IsMotionAllowed)return;
        try
        {
            ElementCompositionPreview.SetIsTranslationEnabled(content,true);
            var v=ElementCompositionPreview.GetElementVisual(content);
            v.Properties.StopAnimation("Translation");
            v.Properties.InsertVector3("Translation",System.Numerics.Vector3.Zero);
            var slide=v.Compositor.CreateVector3KeyFrameAnimation();
            slide.Duration=TimeSpan.FromMilliseconds(170);
            slide.InsertKeyFrame(0,new System.Numerics.Vector3(0,6,0));
            slide.InsertKeyFrame(1,System.Numerics.Vector3.Zero,v.Compositor.CreateCubicBezierEasingFunction(new(.18f,.78f),new(.24f,1f)));
            v.Properties.StartAnimation("Translation",slide);
        }catch(Exception e){Program.Log("Dialog motion unavailable "+e.Message);}
    }
}
