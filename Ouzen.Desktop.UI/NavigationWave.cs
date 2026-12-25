using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Composition;
using ShapePath=Microsoft.UI.Xaml.Shapes.Path;
using Windows.Foundation;
using System.Numerics;

namespace Ouzen;

internal sealed partial class MainWindow
{
    // A real vector shape behind the route capsules. Its render-thread
    // translation travels to the clicked capsule (or active More route);
    // no per-frame XAML layout or DispatcherTimer is involved.
    ShapePath? navigationWave;
    Grid? waveComposite,neonShadowHost;
    SpriteVisual? neonSprite;
    DropShadow? neonShadow;
    bool neonHaloAttached,neonHaloUnavailable;
    TextBlock? neonStatus;
    Border? neonHomeFrame;
    string previousNeonKey="";
    double previousWaveTail;
    Grid? navigationTrack;
    Button? navigationSelected;
    string previousWaveRoute="";
    string? previousWaveBrush;
    double previousWaveX=double.NaN, previousWaveWidth;
    double previousWaveHeight,previousWaveY=double.NaN;
    bool previousWaveRtl,previousWaveMotion;
    bool waveLayoutHook,waveFailed;
    void UpdateNavigationWave(Button? selected)
    {
        navigationSelected=selected;
        if(!waveLayoutHook)
        {
            navigationTrack=Find<Grid>("NavigationTrack");
            var layer=Find<Canvas>("NavigationWave");
            navigationWave=new ShapePath{IsHitTestVisible=false,Stretch=Stretch.None};
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(navigationWave,"Ouzen.Nav.Wave");
            // A single group moves both the actual vector and its native
            // colored Gaussian shadow. There are never multiple moving ghosts.
            waveComposite=new Grid{IsHitTestVisible=false,FlowDirection=FlowDirection.LeftToRight};
            neonShadowHost=new Grid{IsHitTestVisible=false};
            waveComposite.Children.Add(neonShadowHost);
            waveComposite.Children.Add(navigationWave);
            layer.Children.Add(waveComposite);
            navigationTrack.LayoutUpdated+=WaveLayoutUpdated;
            Closed+=(_,_)=>{
                if(navigationTrack!=null)navigationTrack.LayoutUpdated-=WaveLayoutUpdated;
                DisableNavigationHalo();
            };
            waveLayoutHook=true;
        }
        // The arrangement has usually finished on normal navigation; the
        // layout callback handles resize, language and compact-mode changes.
        PositionNavigationWave();
    }
    void WaveLayoutUpdated(object? sender,object args)=>PositionNavigationWave();
    void PositionNavigationWave()
    {
        if(closed||waveFailed||navigationSelected==null||navigationTrack==null||navigationWave==null||waveComposite==null)return;
        var selected=navigationSelected;
        if(selected.ActualWidth<=1||selected.ActualHeight<=1||navigationTrack.ActualHeight<=1)return;
        try
        {
            // Bounds are in the physically LTR track so RTL ordering and
            // nested horizontal scroll offsets need no guessed conversions.
            var bounds=selected.TransformToVisual(navigationTrack).TransformBounds(
                new Rect(0,0,selected.ActualWidth,selected.ActualHeight));
            if(bounds.Width<=1||bounds.Height<=1)return;
            // Reference underline occupies the selected tab only. Preserve
            // actual route geometry, physical RTL mapping and render-thread glide.
            double w=Math.Max(8,Math.Min(bounds.Width-10,navigationTrack.ActualWidth));
            double x=Math.Clamp(bounds.Left+(bounds.Width-w)/2,0,Math.Max(0,navigationTrack.ActualWidth-w));
            double tail=0;
            double y=bounds.Bottom+1;
            double h=Math.Max(5,Math.Min(9,navigationTrack.ActualHeight-y));
            bool sameShape=Math.Abs(w-previousWaveWidth)<.15&&Math.Abs(h-previousWaveHeight)<.15&&
                Math.Abs(tail-previousWaveTail)<.15&&previousWaveRtl==Ar;
            bool sameX=Math.Abs(x-previousWaveX)<.15;
            string color=RailHighlight;
            string brushKey=$"{color}|{Palette.Background}|{Ar}|{WorkspaceGradients}";
            string neonKey=$"{neonPolicyColor}|{neonPolicyStrength:F3}";
            bool motion=IsMotionAllowed;
            bool pendingHalo=neonPolicyStrength>0&&!neonHaloAttached&&!neonHaloUnavailable&&navigationWave.ActualWidth>1;
            if(sameShape&&sameX&&Math.Abs(y-previousWaveY)<.15&&previousWaveRoute==vm.Page&&
                previousWaveBrush==brushKey&&previousWaveMotion==motion&&previousNeonKey==neonKey&&!pendingHalo)return;
            var visual=ElementCompositionPreview.GetElementVisual(waveComposite);
            ElementCompositionPreview.SetIsTranslationEnabled(waveComposite,true);
            // An actual navigation change keeps its moving render target
            // through any unrelated metric redraw in the middle of the glide.
            if(!sameShape)
            {
                waveComposite.Width=w;waveComposite.Height=h;
                navigationWave.Width=w;navigationWave.Height=h;
                navigationWave.Data=WaveGeometry(w,h,bounds.Height,tail,Ar);
                previousWaveWidth=w;previousWaveHeight=h;previousWaveTail=tail;previousWaveRtl=Ar;
            }
            if(previousWaveBrush!=brushKey)
            {
                if(WorkspaceGradients)
                {
                    var gradient=new LinearGradientBrush{StartPoint=new(Ar?1:0,0),EndPoint=new(Ar?0:1,1)};
                    gradient.GradientStops.Add(new(){Offset=0,Color=Colour(color)});
                    gradient.GradientStops.Add(new(){Offset=.63,Color=Colour(color)});
                    // Fade the outermost tapered trail into its surroundings,
                    // leaving the actual selected capsule and readable ink intact.
                    gradient.GradientStops.Add(new(){Offset=1,Color=Colour(Tint(color,Palette.Background,.48),96)});
                    navigationWave.Fill=gradient;
                }
                else navigationWave.Fill=Brush(color);
                previousWaveBrush=brushKey;
            }
            Canvas.SetTop(waveComposite,y);
            UpdateNavigationHalo(w,h,!sameShape);
            previousNeonKey=neonKey;
            bool changedRoute=previousWaveRoute.Length>0&&previousWaveRoute!=vm.Page;
            if(!motion||double.IsNaN(previousWaveX))
            {
                visual.Properties.StopAnimation("Translation");
                visual.Properties.InsertVector3("Translation",new((float)x,0,0));
            }
            else if(!sameX)
            {
                if(changedRoute)
                {
                    var move=visual.Compositor.CreateVector3KeyFrameAnimation();
                    // StartingValue keeps the curve continuous even if the
                    // user selects another tab during its previous glide.
                    move.InsertExpressionKeyFrame(0,"this.StartingValue");
                    float overshoot=VisualDesignLogic.WaveOvershoot(previousWaveX,x,w,navigationTrack.ActualWidth);
                    move.InsertKeyFrame(.76f,new(overshoot,0,0),
                        visual.Compositor.CreateCubicBezierEasingFunction(new(.16f,.76f),new(.24f,1f)));
                    move.InsertKeyFrame(1,new((float)x,0,0),
                        visual.Compositor.CreateCubicBezierEasingFunction(new(.20f,.75f),new(.26f,1f)));
                    move.Duration=TimeSpan.FromMilliseconds(260);
                    visual.Properties.StartAnimation("Translation",move);
                }
                else
                {
                    visual.Properties.StopAnimation("Translation");
                    visual.Properties.InsertVector3("Translation",new((float)x,0,0));
                }
            }
            previousWaveX=x;previousWaveY=y;previousWaveRoute=vm.Page;previousWaveMotion=motion;
            SyncNeonStatus();
        }
        catch(Exception e)
        {
            // A static highlight remains on every selected native button even
            // if a particular graphics driver rejects the optional motion.
            Program.Log("Navigation wave unavailable "+e.Message);
            waveFailed=true;navigationWave.Visibility=Visibility.Collapsed;
            DisableNavigationHalo();SyncNeonStatus();
        }
    }
    void DisableNavigationHalo()
    {
        // A failing optional driver must never break route selection or shutdown.
        try
        {
            if(neonHaloAttached&&neonShadowHost!=null)
                ElementCompositionPreview.SetElementChildVisual(neonShadowHost,null);
            if(neonSprite!=null)neonSprite.Shadow=null;
            if(neonShadow!=null)neonShadow.Mask=null;
        }
        catch(Exception e){Program.Log("Navigation neon detach unavailable "+e.GetType().Name);}
        finally{neonHaloAttached=false;}
    }
    void UpdateNavigationHalo(double width,double height,bool geometryChanged)
    {
        if(neonPolicyStrength<=0||neonHaloUnavailable||neonShadowHost==null||navigationWave==null)
        {
            DisableNavigationHalo();return;
        }
        // The alpha mask is only valid after the actual shape was arranged.
        // LayoutUpdated will retry this one pending initialization, never a timer.
        if(navigationWave.ActualWidth<=1||navigationWave.ActualHeight<=1)return;
        try
        {
            if(neonSprite==null||neonShadow==null)
            {
                var compositor=ElementCompositionPreview.GetElementVisual(neonShadowHost).Compositor;
                neonSprite=compositor.CreateSpriteVisual();
                neonShadow=compositor.CreateDropShadow();
            }
            neonSprite.Size=new Vector2((float)width,(float)height);
            if(geometryChanged||!neonHaloAttached)
                neonShadow.Mask=navigationWave.GetAlphaMask()??throw new InvalidOperationException("Navigation mask unavailable");
            neonShadow.Color=Colour(neonPolicyColor);
            neonShadow.Offset=Vector3.Zero;
            neonShadow.BlurRadius=(float)(6+10*neonPolicyStrength);
            neonShadow.Opacity=(float)(.18+.6*neonPolicyStrength);
            neonSprite.Shadow=neonShadow;
            if(!neonHaloAttached)
            {
                ElementCompositionPreview.SetElementChildVisual(neonShadowHost,neonSprite);
                neonHaloAttached=true;
            }
        }
        catch(Exception error)
        {
            // The accessible static selected capsule and tapered vector
            // remain even on a driver without the optional shadow/mask.
            neonHaloUnavailable=true;DisableNavigationHalo();
            Program.Log("Navigation neon unavailable "+error.GetType().Name);
        }
    }
    void SyncNeonStatus()
    {
        if(neonStatus==null)return;
        string state=neonPolicyStrength<=0?L("Glow off","التوهج متوقف"):
            waveFailed||neonHaloUnavailable?L("Glow unavailable · selection remains visible","التوهج غير متاح · يبقى التحديد ظاهرًا"):
            !neonHaloAttached?L("Preparing glow","جارٍ تجهيز التوهج"):
            L("Glow active","التوهج نشط")+$" · {neonPolicyColor} · {(int)Math.Round(neonPolicyStrength*100)}%";
        neonStatus.Text=state;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(neonStatus,state);
    }
    static PathGeometry WaveGeometry(double width,double height,double buttonHeight,double tail,bool rtl)
    {
        // Thin, tapered sine ribbon from the approved Minimal reference.
        // Mirrors with reading direction, without extending into another tab.
        double cy=Math.Clamp(height*.52,2,height-2);
        double edge=Math.Clamp(height*.19,1,1.7);
        double a=Math.Max(1.3,height*.33);
        Point P(double x,double y)=>new(rtl?width-x:x,y);
        var f=new PathFigure{StartPoint=P(0,cy),IsClosed=true,IsFilled=true};
        void C(double x1,double y1,double x2,double y2,double x3,double y3)=>f.Segments.Add(
            new BezierSegment{Point1=P(x1,y1),Point2=P(x2,y2),Point3=P(x3,y3)});
        C(width*.25,cy-a,width*.37,cy-a,width*.50,cy);
        C(width*.67,cy+a,width*.80,cy+a,width,cy);
        C(width*.77,cy+a+edge,width*.64,cy+a+edge,width*.50,cy+edge);
        C(width*.35,cy-a+edge,width*.20,cy-a+edge,0,cy);
        var g=new PathGeometry();g.Figures.Add(f);return g;
    }
}
