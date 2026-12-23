using Microsoft.UI.Xaml.Shapes;
namespace Ouzen;

internal sealed partial class MainWindow
{
    int WidgetCategory(string type) => type switch
    {
        "clock" or "analog" or "date" or "world" or "calendar" => 1,
        "cpu" or "gpu" or "ram" or "storage" or "network" or "battery" or "temperature" or "fps" or "disk" or "uptime" => 2,
        "media" or "volume" or "music" => 3,
        "notes" or "todo" or "pomodoro" or "stopwatch" or "countdown" => 4,
        "text" or "photo" => 6,
        _ => 5
    };
    FrameworkElement ClockFace()
    {
        var clock=new Canvas { Width=100,Height=100,FlowDirection=FlowDirection.LeftToRight };
        clock.Children.Add(new Ellipse {Width=100,Height=100,Stroke=Brush(muted),StrokeThickness=1});
        void Stroke(double angle,double start,double end,string color,double thickness)
        {
            var x=Math.Sin(angle*Math.PI*2);
            var y=-Math.Cos(angle*Math.PI*2);
            clock.Children.Add(new Line {X1=50+x*start,Y1=50+y*start,X2=50+x*end,Y2=50+y*end,Stroke=Brush(color),StrokeThickness=thickness});
        }
        for(int k=0;k<12;k++) Stroke(k/12d,41,45,fg,1.4);
        var now=DateTime.Now;
        Stroke((now.Hour+now.Minute/60d)/12,-4,25,fg,3);
        Stroke(now.Minute/60d,-5,36,fg,2);
        Stroke(now.Second/60d,-8,40,accent,1.5);
        return new Viewbox{Child=clock,Height=86};
    }
    FrameworkElement WidgetArt(string type,string icon, Obj? value=null)
    {
        var textColor=value?.S("fg","#FFFFFF")??fg;
        if(type=="analog") return ClockFace();
        var stack=Stack(6);
        stack.VerticalAlignment=VerticalAlignment.Center;
        if(type is "clock" or "world" or "date")
        {
            var now=type=="world"?DateTime.UtcNow.AddMinutes(value.I("offset",0)):DateTime.Now;
            if(type!="date") stack.Children.Add(CenterLabel(now.ToString(value.B("seconds")?"HH:mm:ss":"HH:mm"),33,false,textColor));
            stack.Children.Add(CenterLabel(now.ToString(Ar?"dddd، d MMMM":"ddd, MMM d",new CultureInfo(Ar?"ar-EG":"en-US")),13,false,value!=null?textColor:muted));
        }
        else if(type=="calendar")
        {
            DateTime today=DateTime.Today;
            var days=new List<UIElement>();
            for(int i=0;i<(int)new DateTime(today.Year,today.Month,1).DayOfWeek;i++)days.Add(new Border());
            for(int i=1;i<=DateTime.DaysInMonth(today.Year,today.Month);i++)
                days.Add(CenterLabel(i.ToString(),10,i==today.Day,i==today.Day?accent:textColor));
            stack.Children.Add(CenterLabel(today.ToString("MMMM yyyy",new CultureInfo(Ar?"ar-EG":"en-US")),13,true,textColor));
            stack.Children.Add(Across(days,7,0));
            stack.Width=151;
            return new Viewbox{Child=stack,Height=97};
        }
        else if(type=="music"||type=="media")
        {
            stack.Children.Add(Symbol("\uE8D6",31,"#D77DDC"));
            var symbols=Row(20);
            symbols.HorizontalAlignment=HorizontalAlignment.Center;
            foreach(string key in new[]{"\uE892","\uE768","\uE893"})symbols.Children.Add(Symbol(key,16,textColor));
            stack.Children.Add(symbols);
        }
        else if(type is "notes" or "todo" or "text" && !string.IsNullOrEmpty(value.S("text")))
            stack.Children.Add(CenterLabel(value.S("text").Split('\n')[0],16,true,textColor));
        else
        {
            string ink=type switch{"weather"=>"#F4B742","battery" or "network"=>"#46CCAD","volume" or "notes"=>"#AE95FF",_=>textColor};
            stack.Children.Add(Symbol(icon,37,ink));
            if(type is "cpu" or "gpu" or "ram")stack.Children.Add(CenterLabel(type.ToUpperInvariant(),13,true,textColor));
            if(type=="weather" && value!=null)stack.Children.Add(CenterLabel(value.S("text").Split('·')[0],14,true,textColor));
        }
        return stack;
    }
    void WidgetLibrary()
    {
        var widgets=S.A("widgets").OfType<Obj>().ToList();
        var categories=Ar?new[]{"الكل","الوقت والتاريخ","النظام","الوسائط","الإنتاجية","الأدوات","التخصيص"}:
            new[]{"All","Time","System","Media","Productivity","Tools","Personal"};
        int.TryParse(tab,out int which);
        var filters=FilterBar(categories,which,i=>{tab=i.ToString();Draw();});
        var actions=Row(4);
        if(undo.Count>0)actions.Children.Add(IconBtn("\uE7A7",L("Undo","تراجع"),()=>Run(()=>Step(undo,redo))));
        if(redo.Count>0)actions.Children.Add(IconBtn("\uE7A6",L("Redo","إعادة"),()=>Run(()=>Step(redo,undo))));
        if(widgets.Count>0)
            actions.Children.Add(Act(L("Edit widgets","تعديل الويدجت"),()=>{widgetEditor=true;JumpTop();},true,"\uE70F"));
        if(actions.Children.Count>0)heading.Children.Add(Pair(filters,actions));
        else heading.Children.Add(filters);
        int cols=WidthAvailable>=770?4:WidthAvailable>=525?3:2;
        var tiles=new List<UIElement>();
        string[] order=["clock","analog","calendar","weather","cpu","gpu","ram","battery","notes","todo","music","network"];
        foreach(var (id,en,ar,icon) in Widgets.OrderBy(x=>Array.IndexOf(order,x.id) is int i && i>=0 ? i : order.Length))
        {
            if(which!=0 && WidgetCategory(id)!=which || !(en+" "+ar+" "+id).Contains(vm.Query,StringComparison.CurrentCultureIgnoreCase))continue;
            string name=L(en,ar);
            var col=Stack(7);
            var art=new Grid { Height=Math.Clamp((root.ActualHeight-472)/3,98,136) };
            art.Children.Add(WidgetArt(id,icon));
            col.Children.Add(art);
            Line(col);
            var plus=new Border { Width=24, Height=24, CornerRadius=new(7),Background=Brush(accent),
                Child=Symbol("\uE710",13,"#FFFFFF") };
            col.Children.Add(Pair(Txt(name,14,true),plus));
            var tile=Tile(name,col,()=>Run(()=>CreatePanel(id,name)),false,14);
            if(id is "temperature" or "fps")
            {
                tile.IsEnabled=false;
                plus.Background=Brush(border);
                plus.Child=Symbol("\uE946",14,muted);
                Tip(tile,L("No supported sensor","لا يوجد مستشعر مدعوم"));
            }
            tiles.Add(tile);
        }
        if(tiles.Count==0)items.Children.Add(Hint(L("No widgets match the current filter.","لا يوجد ويدجت يطابق البحث.")));
        items.Children.Add(Across(tiles,cols,14));
        if(which is 0 or 2)items.Children.Add(Hint(L("Temperature and game FPS need a supported data source.","تحتاج الحرارة وإطارات الألعاب إلى مصدر بيانات مدعوم.")));
    }
    FrameworkElement WidgetStage(Obj selected)
    {
        var screen=vm.Displays.OfType<Obj>().FirstOrDefault(x=>x.S("id")==selected.S("screen"))
            ??vm.Displays.OfType<Obj>().FirstOrDefault(d=>d.B("primary"));
        double dpi=Math.Max(48,screen.I("dpi",96));
        double sw=Math.Max(250,screen.I("width",1920)*96d/dpi), sh=Math.Max(180,screen.I("height",1080)*96d/dpi);
        var height=Math.Clamp(WidthAvailable*sh/sw,268,Math.Max(315,root.ActualHeight-248));
        var pane=new Grid{Height=height,CornerRadius=new(12),Background=Brush(surface),FlowDirection=FlowDirection.LeftToRight};
        pane.Children.Add(Picture(DesktopImage(screen),height));
        pane.Children.Add(new Border {Background=Brush("#0B1936",40)});
        var layer=new Canvas { Height=height };
        pane.Children.Add(layer);
        layer.SizeChanged+=(_,_)=>{
            if(layer.ActualWidth<30)return;
            layer.Children.Clear();
            double sx=layer.ActualWidth/sw,sy=height/sh;
            foreach(var v in S.A("widgets").OfType<Obj>().OrderBy(x=>x.S("id")==selectedId?1:0))
            {
                bool current=v.S("id")==selectedId;
                if(!current && (!v.B("enabled",true) || (v.S("screen")!=""?v.S("screen")!=screen.S("id"):!screen.B("primary",true))))continue;
                string type=v.S("type");
                var icon=Widgets.FirstOrDefault(x=>x.id==type).glyph??"\uECA5";
                var block=new Grid { Width=Math.Min(layer.ActualWidth,Math.Max(62,v.I("width",260)*sx)), Height=Math.Min(height,Math.Max(36,v.I("height",120)*sy)),
                    CornerRadius=new(Math.Clamp(v.I("radius",14)*sx,0,40)),BorderBrush=Brush(current?accent:"#8198BC"),
                    BorderThickness=new(current?2.5:1),Background=Brush(v.S("bg","#152540"),(byte)Math.Clamp(v.I("opacity",96)*2.25,20,255)),
                    Opacity=v.B("enabled",true)?1:.58 };
                var drawing=WidgetArt(type,icon,v);
                drawing.MaxWidth=280;
                block.Children.Add(new Viewbox{Child=drawing,Margin=new Thickness(8),IsHitTestVisible=false});
                if(current && !v.B("locked"))
                    foreach(bool end in new[]{false,true})foreach(bool bottom in new[]{false,true})
                        block.Children.Add(new Border { Width=8,Height=8,CornerRadius=new(3),Background=Brush("#FFFFFF"),
                            HorizontalAlignment=end?HorizontalAlignment.Right:HorizontalAlignment.Left,VerticalAlignment=bottom?VerticalAlignment.Bottom:VerticalAlignment.Top,IsHitTestVisible=false });
                Canvas.SetLeft(block,Math.Clamp(v.I("x",32)*sx,0,Math.Max(0,layer.ActualWidth-block.Width)));
                Canvas.SetTop(block,Math.Clamp(v.I("y",40)*sy,0,Math.Max(0,height-block.Height)));
                layer.Children.Add(block);
                bool drag=false,resize=false;
                double ox=0,oy=0,bx=0,by=0,bw=0,bh=0;
                block.PointerPressed+=(_,e)=>{
                    if(busy||closed||!e.GetCurrentPoint(block).Properties.IsLeftButtonPressed)return;
                    if(!current){selectedId=v.S("id");Draw();e.Handled=true;return;}
                    if(v.B("locked"))return;
                    var pos=e.GetCurrentPoint(layer).Position;
                    ox=pos.X;oy=pos.Y;bx=Canvas.GetLeft(block);by=Canvas.GetTop(block);bw=block.Width;bh=block.Height;
                    resize=pos.X>bx+bw-17 && pos.Y>by+bh-17;
                    drag=block.CapturePointer(e.Pointer);
                    e.Handled=true;
                };
                block.PointerMoved+=(_,e)=>{
                    if(!drag)return;
                    var pos=e.GetCurrentPoint(layer).Position;
                    double dx=pos.X-ox,dy=pos.Y-oy;
                    if(resize)
                    {
                        block.Width=Math.Min(layer.ActualWidth-bx,Math.Clamp(bw+dx,96*sx,1600*sx));
                        block.Height=Math.Min(height-by,Math.Clamp(bh+dy,52*sy,1600*sy));
                    }
                    else
                    {
                        Canvas.SetLeft(block,Math.Clamp(bx+dx,0,Math.Max(0,layer.ActualWidth-block.Width)));
                        Canvas.SetTop(block,Math.Clamp(by+dy,0,Math.Max(0,height-block.Height)));
                    }
                    e.Handled=true;
                };
                block.PointerReleased+=(_,e)=>{
                    if(!drag)return;
                    drag=false;block.ReleasePointerCapture(e.Pointer);e.Handled=true;
                    int Snap(double n)=>v.B("snap",true)?(int)Math.Round(n/8)*8:(int)Math.Round(n);
                    int x=Snap(Canvas.GetLeft(block)/sx),y=Snap(Canvas.GetTop(block)/sy);
                    int w=(int)Math.Round(block.Width/sx),h=(int)Math.Round(block.Height/sy);
                    if(Math.Abs(Canvas.GetLeft(block)-bx)+Math.Abs(Canvas.GetTop(block)-by)+Math.Abs(block.Width-bw)+Math.Abs(block.Height-bh)<1)return;
                    Run(()=>Mutate(arr=>{
                        var obj=arr.OfType<Obj>().First(a=>a.S("id")==v.S("id"));
                        if(resize){obj["width"]=Math.Clamp(w,96,1600);obj["height"]=Math.Clamp(h,52,1600);}
                        else{obj["x"]=x;obj["y"]=y;}
                    }));
                };
                block.PointerCaptureLost+=(_,_)=>drag=false;
            }
        };
        return pane;
    }
}
