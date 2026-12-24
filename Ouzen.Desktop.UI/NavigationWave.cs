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
            var layout=VisualDesignLogic.NeonWaveLayout(bounds.Left,bounds.Width,navigationTrack.ActualWidth,Ar);
            double tail=layout.Tail,w=layout.Width,x=layout.X;
            double y=bounds.Top-1;
            double h=Math.Max(bounds.Height+4,navigationTrack.ActualHeight-y);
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
                    move.Duration=TimeSpan.FromMilliseconds(305);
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
        // The single tail begins as a thin light line at the bottom rail,
        // widens towards the capsule, then mirrors in the physical LTR track.
        double bh=buttonHeight+2;
        double r=Math.Min(21,bh/2);
        Point P(double x,double y)=>new(rtl?x:width-x,y);
        var f=new PathFigure{StartPoint=P(0,height-1),IsClosed=true,IsFilled=true};
        void C(double x1,double y1,double x2,double y2,double x3,double y3)=>f.Segments.Add(
            new BezierSegment{Point1=P(x1,y1),Point2=P(x2,y2),Point3=P(x3,y3)});
        void L(double x,double y)=>f.Segments.Add(new LineSegment{Point=P(x,y)});
        C(tail*.28,height-1,tail*.55,height-5,tail*.74,height-5);
        C(tail*.90,height-5,tail*.98,bh*.64,tail+1,bh*.53);
        C(tail+8,4,tail+15,1,tail+r,1);
        L(width-r-1,1);
        C(width-7,1,width-1,8,width-1,bh*.48);
        C(width-1,bh-9,width-8,bh,width-r-1,bh);
        L(tail+r,bh);
        C(tail+12,bh,tail+4,bh+3,tail*.84,height-2);
        C(tail*.64,height-1,tail*.25,height-.9,0,height-1);
        var g=new PathGeometry();g.Figures.Add(f);return g;
    }
}
