using Microsoft.UI.Xaml.Hosting;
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
            layer.Children.Add(navigationWave);
            navigationTrack.LayoutUpdated+=WaveLayoutUpdated;
            Closed+=(_,_)=>{if(navigationTrack!=null)navigationTrack.LayoutUpdated-=WaveLayoutUpdated;};
            waveLayoutHook=true;
        }
        // The arrangement has usually finished on normal navigation; the
        // layout callback handles resize, language and compact-mode changes.
        PositionNavigationWave();
    }
    void WaveLayoutUpdated(object? sender,object args)=>PositionNavigationWave();
    void PositionNavigationWave()
    {
        if(closed||waveFailed||navigationSelected==null||navigationTrack==null||navigationWave==null)return;
        var selected=navigationSelected;
        if(selected.ActualWidth<=1||selected.ActualHeight<=1||navigationTrack.ActualHeight<=1)return;
        try
        {
            // Bounds are in the physically LTR track so RTL ordering and
            // nested horizontal scroll offsets need no guessed conversions.
            var bounds=selected.TransformToVisual(navigationTrack).TransformBounds(
                new Rect(0,0,selected.ActualWidth,selected.ActualHeight));
            if(bounds.Width<=1||bounds.Height<=1)return;
            const double tail=34;
            double w=bounds.Width+tail+4;
            double x=Ar?bounds.Left-tail:bounds.Left-2;
            double y=bounds.Top-1;
            double h=Math.Max(bounds.Height+4,navigationTrack.ActualHeight-y);
            bool sameShape=Math.Abs(w-previousWaveWidth)<.15&&Math.Abs(h-previousWaveHeight)<.15&&previousWaveRtl==Ar;
            bool sameX=Math.Abs(x-previousWaveX)<.15;
            string color=RailHighlight;
            string brushKey=$"{color}|{Palette.Background}|{Ar}";
            bool motion=IsMotionAllowed;
            if(sameShape&&sameX&&Math.Abs(y-previousWaveY)<.15&&previousWaveRoute==vm.Page&&
                previousWaveBrush==brushKey&&previousWaveMotion==motion)return;
            var visual=ElementCompositionPreview.GetElementVisual(navigationWave);
            ElementCompositionPreview.SetIsTranslationEnabled(navigationWave,true);
            // An actual navigation change keeps its moving render target
            // through any unrelated metric redraw in the middle of the glide.
            if(!sameShape)
            {
                navigationWave.Width=w;navigationWave.Height=h;
                navigationWave.Data=WaveGeometry(w,h,bounds.Height,Ar);
                previousWaveWidth=w;previousWaveHeight=h;previousWaveRtl=Ar;
            }
            if(previousWaveBrush!=brushKey)
            {
                var gradient=new LinearGradientBrush{StartPoint=new(Ar?1:0,0),EndPoint=new(Ar?0:1,1)};
                gradient.GradientStops.Add(new(){Offset=0,Color=Colour(color)});
                gradient.GradientStops.Add(new(){Offset=.7,Color=Colour(color)});
                gradient.GradientStops.Add(new(){Offset=1,Color=Colour(Tint(color,Palette.Background,.34))});
                navigationWave.Fill=gradient;previousWaveBrush=brushKey;
            }
            Canvas.SetTop(navigationWave,y);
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
        }
        catch(Exception e)
        {
            // A static highlight remains on every selected native button even
            // if a particular graphics driver rejects the optional motion.
            Program.Log("Navigation wave unavailable "+e.Message);
            waveFailed=true;navigationWave.Visibility=Visibility.Collapsed;
        }
    }
    static PathGeometry WaveGeometry(double width,double height,double buttonHeight,bool rtl)
    {
        // An approved tail-shaped curve rises out of the lower content edge
        // and curls around the active capsule. Mirror physically for LTR.
        const double tail=34;
        double bh=buttonHeight+2;
        double r=Math.Min(21,bh/2);
        Point P(double x,double y)=>new(rtl?x:width-x,y);
        var f=new PathFigure{StartPoint=P(0,height-1),IsClosed=true,IsFilled=true};
        void C(double x1,double y1,double x2,double y2,double x3,double y3)=>f.Segments.Add(
            new BezierSegment{Point1=P(x1,y1),Point2=P(x2,y2),Point3=P(x3,y3)});
        void L(double x,double y)=>f.Segments.Add(new LineSegment{Point=P(x,y)});
        C(18,height-1,23,height-3,tail+1,bh*.53);
        C(tail+12,4,tail+18,1,tail+r,1);
        L(width-r-1,1);
        C(width-7,1,width-1,8,width-1,bh*.48);
        C(width-1,bh-9,width-8,bh,width-r-1,bh);
        L(tail+r,bh);
        C(tail+12,bh,tail+4,bh+3,tail-5,height-1);
        L(0,height-1);
        var g=new PathGeometry();g.Figures.Add(f);return g;
    }
}
