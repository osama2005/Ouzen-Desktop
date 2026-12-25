using Microsoft.UI.Xaml.Shapes;
namespace Ouzen;

internal sealed partial class MainWindow
{
    int WidgetCategory(string type) => CollectionWidgetDesigns.Is(type)?CollectionWidgetDesigns.Category(type):type switch
    {
        "worldcities" or "appointments" or "arabic_weekday" or "arabic_clock" or "arabic_date" or "arabic_dualdate" or "arabic_month" or "arabic_prayer" or "metro" or "matrixclock" or "flip" or "solar" or "orbit" or "clock" or "analog" or "date" or "world" or "calendar" or "week" or "planner" or "vertical" or "dayprogress" or "yearprogress" => 1,
        "powerdetail" or "instrument" or "bento" or "prism" or "terminaltrace" or "dial" or "trace" or "rings" or "stream" or "cells" or "cpu" or "gpu" or "ram" or "storage" or "network" or "battery" or "temperature" or "fps" or "disk" or "uptime" => 2,
        "zenplayer" or "waves" or "player" or "media" or "volume" or "music" => 3,
        "glassfocus" or "focus" or "agenda" or "meeting" or "notes" or "todo" or "pomodoro" or "stopwatch" or "countdown" => 4,
        "text" or "photo" => 6,
        _ => 5
    };
    FrameworkElement ClockFace(string ink,bool dots=false)
    {
        var clock=new Canvas { Width=100,Height=100,FlowDirection=FlowDirection.LeftToRight };
        clock.Children.Add(new Ellipse {Width=100,Height=100,Stroke=Brush(muted),StrokeThickness=1});
        void Stroke(double angle,double start,double end,string color,double thickness)
        {
            var x=Math.Sin(angle*Math.PI*2);
            var y=-Math.Cos(angle*Math.PI*2);
            clock.Children.Add(new Line {X1=50+x*start,Y1=50+y*start,X2=50+x*end,Y2=50+y*end,Stroke=Brush(color),StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeThickness=thickness});
        }
        for(int k=0;k<12;k++) Stroke(k/12d,41,45,ink,1.4);
        var now=DateTime.Now;
        if(dots){
            void Hand(double value,int n){
                for(int k=0;k<=n;k++)Stroke(value,4*k,4*k+.01,ink,3.2);
            }
            Hand((now.Hour+now.Minute/60d)/12,6);
            Hand(now.Minute/60d,9);
        }else{
            Stroke((now.Hour+now.Minute/60d)/12,-4,25,ink,3);
            Stroke(now.Minute/60d,-5,36,ink,2);
        }
        Stroke(now.Second/60d,-8,40,accent,1.5);
        return new Viewbox{Child=clock,Height=86};
    }
    bool? cardDark;
    bool dotFace;
    int galleryGeneration;
    static string CardBackground(Obj o) => o.S("bg",o.B("night",true)?"#0B0B0D":"#FFFFFF");
    FrameworkElement WidgetArt(string type,string icon,Obj? value=null)
    {
        bool dark=value?.B("night",true)??cardDark??!light;
        if(type=="composition"&&value!=null)return StudioArt(value);
        if(LiveDesign(type))return LiveArt(type,dark,value);
        bool dots=value==null?dotFace:value.S("face")=="dots";
        string ink=value.S("fg",dark?"#FFFFFF":"#131623"), subdued=dark?"#A7ABB6":"#616677";
        string mark=value.S("accent",dots?ink:dark?"#92B5FF":"#184FE5");
        var now=DateTime.Now;var culture=new CultureInfo(Ar?"ar-EG":"en-US");
        if(type=="analog")return ClockFace(ink,dots);
        var p=Stack(2);p.VerticalAlignment=VerticalAlignment.Center;
        void Label(string t,int size,bool strong=false,string? tone=null)=>p.Children.Add(CenterLabel(t,size,strong,tone??ink));
        // One path per number keeps the visual tree small.
        void Dial(string digits,int font,double height){
            if(!dots){Label(digits,font);return;}
            ReadOnlySpan<byte> rows=[14,17,17,17,17,17,14,4,12,4,4,4,4,14,14,17,1,2,4,8,31,30,1,1,14,1,1,30,2,6,10,18,31,2,2,31,16,16,30,1,1,30,14,16,16,30,17,17,14,31,1,2,4,8,8,8,14,17,17,14,17,17,14,14,17,17,15,1,1,14,0,0,4,0,4,0,0];
            var shape=new GeometryGroup();
            int offset=0;
            foreach(char ch in digits){
                int d=ch>='0'&&ch<='9'?ch-'0':10;
                for(int j=0;j<7;j++)for(int i=0;i<5;i++){
                    if((rows[d*7+j]&(16>>i))==0)continue;
                    shape.Children.Add(new EllipseGeometry{Center=new Windows.Foundation.Point(offset+i-(d==10?1:0)+.5,j+.5),RadiusX=.36,RadiusY=.36});
                }
                offset+=d==10?3:6;
            }
            var canvas=new Canvas{Width=offset-1,Height=7,FlowDirection=FlowDirection.LeftToRight};
            canvas.Children.Add(new Microsoft.UI.Xaml.Shapes.Path{Data=shape,Fill=Brush(ink)});
            p.Children.Add(new Viewbox{Child=canvas,Margin=new Thickness(0,5,0,5),Height=height,MaxWidth=194,HorizontalAlignment=HorizontalAlignment.Center});
        }
        void Meter(double part,int cols,int rows,double step){
            var canvas=new Canvas{Width=step*cols,Height=step*rows,HorizontalAlignment=HorizontalAlignment.Center,FlowDirection=FlowDirection.LeftToRight};
            var bright=Brush(mark);var faint=Brush(ink,38);
            for(int i=0;i<cols*rows;i++){
                var point=new Ellipse{Width=step*.61,Height=step*.61,Fill=i<cols*rows*part?bright:faint};
                Canvas.SetLeft(point,(i%cols+.18)*step);Canvas.SetTop(point,(i/cols+.18)*step);canvas.Children.Add(point);
            }
            p.Children.Add(canvas);
        }
        if(type is "vertical" or "world" or "clock"){
            if(type=="world")now=DateTime.UtcNow.AddMinutes(value.I("offset",0));
            if(type=="vertical"){Dial(now.ToString("HH"),26,27);Meter(1,3,1,6);Dial(now.ToString("mm"),26,27);}
            else{
                Dial(now.ToString(value.B("seconds")?"HH:mm:ss":"HH:mm"),36,39);
                Label(now.ToString("dddd d MMM",culture),14,false,subdued);
                Meter(now.Minute/60d,24,1,6);
            }
        }else if(type is "dayprogress" or "yearprogress"){
            bool day=type=="dayprogress";
            double part=day?now.TimeOfDay.TotalDays:(now.DayOfYear-1+now.TimeOfDay.TotalDays)/(DateTime.IsLeapYear(now.Year)?366:365);
            Label((day?L("Day","اليوم"):L("Year","السنة"))+"    "+(int)(part*100)+"%",15,true);
            Meter(part,day?6:10,day?4:10,day?16:7.6);
        }else if(type=="date"){
            Label(now.ToString("ddd MMM",culture),16,false,subdued);Dial(now.ToString("dd"),42,49);
        }else if(type is "calendar" or "week" or "planner"){
            var today=now.Date;bool week=type=="week";
            var d=week?today.AddDays(-(int)today.DayOfWeek):new DateTime(today.Year,today.Month,1);
            Label(today.ToString("MMMM yyyy",culture),15,true);
            var grid=new List<UIElement>();
            for(int i=0;i<(int)d.DayOfWeek;i++)grid.Add(new Border());
            for(int i=0;i<(week?7:DateTime.DaysInMonth(d.Year,d.Month));i++){
                var date=d.AddDays(i);
                grid.Add(new Border{Width=23,Height=23,CornerRadius=new(12),Background=Brush(date==today?mark:ink,date==today?(byte)255:(byte)0),
                    Child=CenterLabel(date.Day.ToString(),14,date==today,date==today?(dots&&dark?"#111217":"#FFFFFF"):ink)});
            }
            p.Children.Add(Across(grid,7,1));p.Width=171;
            if(type=="planner")return SplitViewColumns(CenterLabel(today.ToString("dd"),28,true,ink),new Viewbox{Child=p,Height=86},.32,5);
            return new Viewbox{Child=p,Height=week?62:102,MaxWidth=185};
        }else if(type is "media" or "music" or "actions"){
            var buttons=Row(14);buttons.HorizontalAlignment=HorizontalAlignment.Center;
            if(type=="music")p.Children.Add(Symbol("\uE8D6",25,mark));
            int i=0;
            foreach(var glyph in type=="actions"?new[]{"\uE72E","\uE713","\uE8B7"}:new[]{"\uE892","\uE768","\uE893"}){
                bool middle=i++==1;
                buttons.Children.Add(new Border{CornerRadius=new(20),Width=35,Height=35,Background=Brush(middle?mark:ink,middle?(byte)255:(byte)25),Child=Symbol(glyph,15,middle?(dots&&dark?"#111217":"#FFFFFF"):ink)});
            }
            p.Children.Add(buttons);
        }else if(type is "agenda" or "todo"){
            var tasks=value.S("text");
            if(tasks=="")tasks=L("Today\nAdd an item","اليوم\nإضافة بند");
            foreach(string line in tasks.Split('\n').Take(3))p.Children.Add(Pair(Txt(line,14,true,ink),Symbol(line.StartsWith("[x]")?"\uE73E":"\uEA3A",15,mark)));
        }else if(type is "stopwatch" or "pomodoro"){
            Label(type=="stopwatch"?"00:00:00":value.I("minutes",25)+":00",26);p.Children.Add(Symbol("\uE768",18,mark));
        }else if(type is "notes" or "text" && value!=null)Label(value.S("text").Split('\n')[0],16);
        else{
            p.Children.Add(Symbol(icon,type=="compass"?48:30,mark));
            if(type is "cpu" or "ram" or "gpu" or "battery"){
                var level=recent.LastOrDefault().I(type,-1);
                Label(level<0?"—":level+"%",18,true);Meter(level/100d,18,2,7);
            }
            if(type=="steps")Label("−   "+value.I("count",0)+"   +",21,true);
            if(type is "weather" or "forecast")Label(value.S("text",L("Choose location","اختيار الموقع")).Split('·')[0],15);
            if(type=="meeting")Label(value.S("text",L("Set a time","تحديد الموعد")),15);
            if(type=="weeklyweather")Label(value.S("weeklyFetched",L("No saved forecast","لا توجد توقعات محفوظة")),12,true);
            if(type=="appointments")Label(L("Local appointments","مواعيد محلية")+" · "+AdvancedWidgetLogic.Lines(value.S("appointments"),12).Length,13,true);
            if(type=="worldcities")Label(L("Time zones","مناطق زمنية")+" · "+AdvancedWidgetLogic.Lines(value.S("cityZones"),6).Length,13,true);
            if(type=="powerdetail"){var battery=StudioBattery();Label(battery<0?"—":battery+"%",19,true);}
            if(type=="launchergroup")Label(L("Shortcuts","اختصارات")+" · "+( (value?["items"] as Arr)?.Count ?? 0),13,true);
        }
        return p;
    }
    void WidgetLibrary()
    {
        var widgets=S.A("widgets").OfType<Obj>().ToList();
        WidgetSections(false,widgets.Count);
        var categories=Ar?new[]{"الكل","الوقت والتاريخ","النظام","الوسائط","الإنتاجية","الأدوات","التخصيص"}:
            new[]{"All","Time","System","Media","Productivity","Tools","Personal"};
        int.TryParse(tab,out int which);
        var filters=FilterBar(categories,which,i=>{tab=i.ToString();Draw();},revealSelection:true);
        var actions=Row(4);
        var studio=Btn(L("Widget Studio","استوديو الويدجت"),()=>OpenWidgetStudio(),true,"\uE70F");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(studio,"Ouzen.Widgets.Studio");
        actions.Children.Add(studio);
        if(undo.Count>0)actions.Children.Add(IconBtn("\uE7A7",L("Undo","تراجع"),()=>Run(()=>Step(undo,redo))));
        if(redo.Count>0)actions.Children.Add(IconBtn("\uE7A6",L("Redo","إعادة"),()=>Run(()=>Step(redo,undo))));
        if(actions.Children.Count>0)heading.Children.Add(Pair(filters,actions,8));
        else heading.Children.Add(filters);
        bool dark=cardDark??!light;
        var modes=FilterBar(Ar?["فاتح","داكن"]:["White","Dark"],dark?1:0,i=>{cardDark=i==1;JumpTop();});
        var faces=FilterBar(Ar?["ناعم","منقّط","حيّة","عربية","المجموعات"]:["Studio","Dots","Live","Arabic","Collections"],collectionMode?4:arabicMode?3:liveMode?2:dotFace?1:0,i=>{arabicMode=i==3;collectionMode=i==4;liveMode=i>=2;dotFace=i==1;collectionGroup=0;tab="";JumpTop();},prominent:true,revealSelection:true);
        heading.Children.Add(Pair(modes,faces,8));
        if(collectionMode){
            heading.Children.Add(FilterBar(Ar?CollectionWidgetDesigns.Arabic:CollectionWidgetDesigns.English,collectionGroup,i=>{collectionGroup=i;JumpTop();},revealSelection:true));
            heading.Children.Add(Hint(L("33 original interactive designs in ten visual collections. Live figures are actual local readings; no demo health/social/financial data.","٣٣ تصميمًا تفاعليًا أصليًا ضمن عشر مجموعات بصرية. القراءات محلية وحقيقية؛ لا بيانات صحية أو اجتماعية أو مالية وهمية.")));
        }
        if(widgets.Count>0)heading.Children.Add(Hint(L("Tip: right-click any interactive desktop widget to customize just that widget.", "تلميح: اضغط بالزر الأيمن على أي ويدجت تفاعلي على سطح المكتب لتخصيصه وحده.")));
        int cols=WidgetLayoutLogic.Columns(WidthAvailable);
        var tiles=new List<UIElement>();
        string[] order=["clock","calendar","dayprogress","yearprogress","agenda","week","date","steps","analog","vertical","media","battery","planner","forecast","weather","meeting","compass","volume","cpu","ram","gpu","pomodoro"];
        var generation=++galleryGeneration;
        if(liveMode)order=Array.Empty<string>();
        var matches=(liveMode?LiveDesigns:Widgets).Where(x=>!liveMode||(collectionMode?CollectionWidgetDesigns.Is(x.id)&&(collectionGroup==0||CollectionWidgetDesigns.Group(x.id)==collectionGroup):!CollectionWidgetDesigns.Is(x.id)&&ArabicDesign(x.id)==arabicMode)).OrderBy(x=>Array.IndexOf(order,x.id) is int i && i>=0 ? i : order.Length)
            .Where(x=>(which==0||WidgetCategory(x.id)==which)&&(x.en+" "+x.ar+" "+x.id).Contains(vm.Query,StringComparison.CurrentCultureIgnoreCase)).ToArray();
        // Type grouping is stable within the chosen design family. Collection
        // galleries retain their original eight collection groups, not duplicates.
        if(!collectionMode&&which==0)matches=matches.OrderBy(x=>WidgetCategory(x.id)).ToArray();
        if(matches.Length==0){items.Children.Add(Hint(L("No widgets match the current filter.","لا يوجد ويدجت يطابق البحث.")));return;}
        int next=0;
        void AddRow(){
            if(generation!=galleryGeneration||closed||vm.Page!="widgets"||widgetEditor||next>=matches.Length)return;
            tiles.Clear();
            int take=cols;
            if(collectionMode||which==0){
                int Group(string id)=>collectionMode?CollectionWidgetDesigns.Group(id):WidgetCategory(id);
                int group=Group(matches[next].id);
                if(next==0||Group(matches[next-1].id)!=group){
                    var title=Txt(collectionMode?(Ar?CollectionWidgetDesigns.Arabic:CollectionWidgetDesigns.English)[group]:categories[group],17,true);
                    Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(title,(collectionMode?"Ouzen.Widgets.Collection.":"Ouzen.Widgets.TypeGroup.")+group);
                    items.Children.Add(title);
                }
                take=Math.Min(cols,matches.Skip(next).TakeWhile(x=>Group(x.id)==group).Count());
            }
            foreach(var (id,en,ar,icon) in matches.Skip(next).Take(take)){
            string name=L(en,ar);
            var col=Stack(4);
            var art=new Grid { Height=WidgetLayoutLogic.PreviewHeight(WidthAvailable,cols) };
            Button? liveTile=null;bool nativeReady=false;
            void PreviewReady(){
                nativeReady=true;
                if(liveTile!=null)Microsoft.UI.Xaml.Automation.AutomationProperties.SetItemStatus(liveTile,L("Native preview ready","المعاينة الأصلية جاهزة"));
            }
            var preview=collectionMode||id=="arabic_prayer"?LiveArt(id,dark,null,PreviewReady):WidgetArt(id,icon);
            art.Children.Add(new Viewbox{Child=preview,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false});
            col.Children.Add(art);

            var plus=new Border { Width=26, Height=26, CornerRadius=new(14),Background=Brush(dotFace?(dark?"#35363A":"#1B1C21"):accent),
                Child=Symbol("\uE710",13,dotFace?"#FFFFFF":OnFill(accent)) };
            col.Children.Add(Pair(Txt(name,15,true,dark?"#FFFFFF":"#111217"),plus));
            var tile=Tile(name,col,()=>Run(()=>CreatePanel(id,name)),false,10);
            if(AdvancedWidgetLogic.Types.Contains(id))Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(tile,"Ouzen.Widget.Advanced."+id);
            if(collectionMode||id=="arabic_prayer"){
                liveTile=tile;
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(tile,id=="arabic_prayer"?"Ouzen.Widgets.ArabicPrayer":"Ouzen.Widgets.CollectionFace."+id);
                if(nativeReady)PreviewReady();
            }
            tile.Background=dark?Brush("#131B2A",(byte)(PaletteId=="glass"?228:246)):Brush("#FFFFFF",(byte)(PaletteId=="glass"?238:255));
            tile.BorderBrush=Brush(dark?"#29374E":"#DCE4F0");
            tile.CornerRadius=new CornerRadius(Math.Max(18,WorkspaceTileRadius));
            if(liveMode)ToolTipService.SetToolTip(tile,Gesture(id));
            if(id is "temperature" or "fps")
            {
                tile.IsEnabled=false;
                plus.Background=Brush(border);
                plus.Child=Symbol("\uE946",14,muted);
                Tip(tile,L("No supported sensor","لا يوجد مستشعر مدعوم"));
            }
            tiles.Add(tile);
        }
            next+=take;
            items.Children.Add(Across(tiles,cols,10));
            if(next<matches.Length)DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low,AddRow);
        }
        AddRow();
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
        var guides=new Canvas{IsHitTestVisible=false};
        pane.Children.Add(guides);
        var status=Txt("",12,true,muted);
        var statusPlate=new Border{Background=Brush(surface),CornerRadius=new(7),Padding=new(8,3,8,3),Child=status,
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,Margin=new(10),IsHitTestVisible=false,Visibility=Visibility.Collapsed};
        pane.Children.Add(statusPlate);
        void ClearGuides(){guides.Children.Clear();statusPlate.Visibility=Visibility.Collapsed;}
        void ShowGuides(WidgetLayoutLogic.Placement result,double sx,double sy){
            ClearGuides();
            if(result.GuideX is double gx)guides.Children.Add(new Line{X1=gx*sx,Y1=0,X2=gx*sx,Y2=height,Stroke=Brush(accent),StrokeThickness=1.5});
            if(result.GuideY is double gy)guides.Children.Add(new Line{X1=0,Y1=gy*sy,X2=layer.ActualWidth,Y2=gy*sy,Stroke=Brush(accent),StrokeThickness=1.5});
            if(result.Overlap>.01){status.Text=L("Overlaps another widget","يتداخل مع ويدجت آخر");status.Foreground=Brush("#FFA35D");statusPlate.Visibility=Visibility.Visible;}
            else if(result.GuideX.HasValue||result.GuideY.HasValue){status.Text=L("Aligned","تمت المحاذاة");status.Foreground=Brush(accent);statusPlate.Visibility=Visibility.Visible;}
        }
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
                    BorderThickness=new(current?2.5:1),Background=Brush(CardBackground(v),(byte)Math.Clamp(v.I("opacity",96)*2.25,20,255)),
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
                    if(drag)ClearGuides();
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
                        var others=layer.Children.OfType<Grid>().Where(x=>x!=block).Select(x=>new WidgetLayoutLogic.Box(Canvas.GetLeft(x)/sx,Canvas.GetTop(x)/sy,x.Width/sx,x.Height/sy)).ToArray();
                        var target=new WidgetLayoutLogic.Box((bx+dx)/sx,(by+dy)/sy,block.Width/sx,block.Height/sy);
                        bool alt=(Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(Windows.System.VirtualKey.Menu)&Windows.UI.Core.CoreVirtualKeyStates.Down)!=0;
                        var placed=WidgetLayoutLogic.Align(target,sw,sh,others,!alt&&v.B("snap",true),!alt&&v.B("smartSnap",true),v.I("gridGap",12));
                        Canvas.SetLeft(block,placed.X*sx);Canvas.SetTop(block,placed.Y*sy);
                        ShowGuides(placed,sx,sy);
                    }
                    e.Handled=true;
                };
                block.PointerReleased+=(_,e)=>{
                    if(!drag)return;
                    drag=false;block.ReleasePointerCapture(e.Pointer);e.Handled=true;ClearGuides();
                    // The preview already used the same snap/grid/overlap decision.
                    // Avoid a second grid snap that would undo neighbor alignment.
                    int x=(int)Math.Round(Canvas.GetLeft(block)/sx),y=(int)Math.Round(Canvas.GetTop(block)/sy);
                    int w=(int)Math.Round(block.Width/sx),h=(int)Math.Round(block.Height/sy);
                    if(Math.Abs(Canvas.GetLeft(block)-bx)+Math.Abs(Canvas.GetTop(block)-by)+Math.Abs(block.Width-bw)+Math.Abs(block.Height-bh)<1)return;
                    Run(()=>Mutate(arr=>{
                        var obj=arr.OfType<Obj>().First(a=>a.S("id")==v.S("id"));
                        if(resize){obj["width"]=Math.Clamp(w,96,1600);obj["height"]=Math.Clamp(h,52,1600);}
                        else{obj["x"]=x;obj["y"]=y;obj["autoGrid"]=false;}
                    }));
                };
                block.PointerCaptureLost+=(_,_)=>{if(!drag)return;drag=false;ClearGuides();Canvas.SetLeft(block,bx);Canvas.SetTop(block,by);block.Width=bw;block.Height=bh;};
                block.PointerCanceled+=(_,_)=>{if(!drag)return;drag=false;ClearGuides();Canvas.SetLeft(block,bx);Canvas.SetTop(block,by);block.Width=bw;block.Height=bh;};
            }
        };
        return pane;
    }
}
