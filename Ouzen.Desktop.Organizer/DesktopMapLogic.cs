using System.Text.Json.Nodes;

namespace Ouzen;

internal static class DesktopMapLogic
{
    internal readonly record struct Box(int X,int Y,int W,int H)
    {
        internal int Right=>X+W;
        internal int Bottom=>Y+H;
        internal bool Valid=>W>0&&H>0;
        internal bool Contains(double x,double y)=>x>=X&&x<Right&&y>=Y&&y<Bottom;
        internal bool Contains(Box p)=>Valid&&p.Valid&&p.X>=X&&p.Y>=Y&&p.Right<=Right&&p.Bottom<=Bottom;
        internal bool Overlaps(Box p,int gap=0)=>Valid&&p.Valid&&X<p.Right+gap&&Right+gap>p.X&&Y<p.Bottom+gap&&Bottom+gap>p.Y;
        internal static Box? Read(JsonNode? n)
        {
            if(n is not JsonObject o)return null;
            var x=o.I("x",int.MinValue);var y=o.I("y",int.MinValue);
            var w=o.I("w");var h=o.I("h");
            return x>=-100000&&x<=100000&&y>=-100000&&y<=100000&&w>0&&w<=100000&&h>0&&h<=100000?new(x,y,w,h):null;
        }
    }
    internal sealed record Display(string Id,bool Primary,int Dpi,Box Bounds,Box Work)
    {
        internal int Px(int n)=>Round(n*Dpi/96d);
        internal int Dip(double n)=>Round(n*96d/Dpi);
    }
    internal sealed class Card
    {
        internal string Id="",Kind="",Type="",Name="",Monitor="",OriginalMonitor="";
        internal bool Editable,Folded,Labels,IsPeco;
        internal int WidthDip,HeightDip,IconDip,SpacingDip,LinkCount;
        internal Box Original,Current;
        internal Obj Before=new(),After=new();
        internal string Key=>Kind+":"+Id;
        internal bool Changed=>IsPeco?Current!=Original:!JsonNode.DeepEquals(Before,After);
    }
    internal sealed class Session
    {
        internal int Revision;
        internal Arr Topology=new();
        internal Display[] Displays=[];
        internal List<Card> Cards=[];
        internal bool Ready,OrganizerReady;
        internal Box Bounds=>new(Displays.Min(x=>x.Bounds.X),Displays.Min(x=>x.Bounds.Y),
            Displays.Max(x=>x.Bounds.Right)-Displays.Min(x=>x.Bounds.X),
            Displays.Max(x=>x.Bounds.Bottom)-Displays.Min(x=>x.Bounds.Y));
        internal Display? Screen(double x,double y)=>Displays.FirstOrDefault(m=>m.Bounds.Contains(x,y));
        internal Display? On(Card c)=>Displays.FirstOrDefault(m=>m.Id==c.Monitor);
        internal void Reset()
        {
            foreach(var c in Cards){
                c.Current=c.Original;
                c.Monitor=c.OriginalMonitor;
                c.After=c.Before.Copy();
            }
        }
        internal Arr Changes()=>new(Cards.Where(c=>!c.IsPeco&&c.Changed).Select(c=>(Node)new Obj{
            {"kind",c.Kind},{"id",c.Id},{"before",c.Before.Copy()},{"after",c.After.Copy()}}).ToArray());
    }
    static int Round(double n)=>(int)Math.Round(n,MidpointRounding.AwayFromZero);
    internal static Session Parse(Obj snapshot)
    {
        var s=new Session{Revision=snapshot.I("revision",-1),Topology=(Arr)snapshot.A("topology").DeepClone(),
            Ready=snapshot.B("current")&&!snapshot.B("safe"),OrganizerReady=snapshot.B("organizerReady")};
        var displays=new List<Display>();
        foreach(var o in s.Topology.OfType<Obj>())
        {
            var id=o.S("id");var dpi=o.I("dpi");var bounds=Box.Read(o["bounds"]);var work=Box.Read(o["work"]);
            if(string.IsNullOrEmpty(id)||id.Length>1024||dpi<48||dpi>768||bounds==null||work==null||
                !bounds.Value.Contains(work.Value)||displays.Any(d=>d.Id==id))continue;
            displays.Add(new(id,o.B("primary"),dpi,bounds.Value,work.Value));
        }
        s.Displays=displays.ToArray();
        if(displays.Count==0||displays.Count!=s.Topology.Count||s.Revision<0||displays.Count>32)s.Ready=false;
        foreach(var o in snapshot.A("items").OfType<Obj>())
        {
            var r=Box.Read(o["rect"]);
            if(r is not {} rect)continue;
            var kind=o.S("kind");var id=o.S("id");var monitor=o.S("screen");
            if(kind is not ("widgets" or "docks" or "groups")||id.Length>1024)continue;
            var card=new Card{Kind=kind,Id=id,Type=o.S("type"),Name=o.S("name",o.S("type")),Monitor=monitor,OriginalMonitor=monitor,
                Editable=s.Ready&&o.B("editable")&&id.Length>0&&displays.Any(d=>d.Id==monitor),
                Original=rect,Current=rect,Before=o.O("placement").Copy(),WidthDip=o.I("widthDip",260),
                HeightDip=o.I("heightDip",120),Folded=o.B("folded"),IconDip=o.I("iconDip",38),
                SpacingDip=o.I("spacingDip",14),LinkCount=o.I("linkCount",1),Labels=o.B("labels")};
            card.After=card.Before.Copy();s.Cards.Add(card);
        }
        foreach(var c in s.Cards.Where(c=>s.Cards.Count(x=>x.Key==c.Key)!=1))c.Editable=false;
        return s;
    }
    // The embedded fence engine exposes physical virtual-desktop coordinates.
    // Only movable standalone expanded fences with an exact matching live geometry
    // are eligible for a separate single-fence transaction. Inbox, tabs, auto-height,
    // bottom-anchored and merely configured (not live) fences remain obstacles.
    internal static void IncludeFences(Session s,Arr fences)
    {
        foreach(var f in fences.OfType<Obj>())
        {
            if(f["tabHost"]!=null||Box.Read(f["windowRect"]) is not {} live)continue;
            var id=f.S("id");var monitor=s.Displays.FirstOrDefault(x=>x.Bounds.Contains(live.X+live.W/2d,live.Y+live.H/2d));
            if(monitor==null||!Guid.TryParse(id,out _))continue;
            var expanded=Box.Read(f["rect"]);
            bool editable=s.Ready&&s.OrganizerReady&&expanded==live&&monitor.Work.Contains(live)&&
                f.B("monitorConnected")&&f.B("onCurrentDesktop",true)&&!f.B("locked")&&!f.B("rolledUp")&&
                !f.B("autoHeight")&&!f.B("desktopLayout")&&!f.B("bottomAnchored")&&!f.B("expandUpward")&&
                f.S("kind")!="inbox"&&(f["tabs"] as Arr)?.Count==0;
            s.Cards.Add(new Card{IsPeco=true,Kind="fence",Type=f.S("kind"),Id=id,Name=f.S("title"),
                Monitor=monitor.Id,OriginalMonitor=monitor.Id,Editable=editable,Original=live,Current=live});
        }
    }
    static Box Clamp(Display screen,int x,int y,int w,int h){
        w=Math.Clamp(w,1,screen.Work.W);h=Math.Clamp(h,1,screen.Work.H);
        return new(Math.Clamp(x,screen.Work.X,screen.Work.Right-w),Math.Clamp(y,screen.Work.Y,screen.Work.Bottom-h),w,h);
    }
    internal static string NearestSide(Display d,double x,double y)
    {
        var w=d.Work;
        return new[]{("top",Math.Abs(y-w.Y)),("bottom",Math.Abs(w.Bottom-y)),
            ("left",Math.Abs(x-w.X)),("right",Math.Abs(w.Right-x))}.MinBy(v=>v.Item2).Item1;
    }
    static (Box Rect,Obj Placement) Dock(Card c,Display d,string side,int edge)
    {
        edge=Math.Clamp(edge,0,300);
        bool vertical=side is "left" or "right";
        int icon=d.Px(Math.Clamp(c.IconDip,16,128));int unit=Math.Max(1,icon+d.Px(Math.Clamp(c.SpacingDip,4,48)));
        int maxLength=Math.Max(1,((vertical?d.Work.H:d.Work.W)-d.Px(24))/unit);
        int length=Math.Max(1,Math.Min(maxLength,Math.Clamp(c.LinkCount,0,4096)))*unit+d.Px(16);
        int breadth=icon+d.Px(c.Labels?42:22);
        int w=Math.Min(4096,vertical?breadth:length);int h=Math.Min(4096,vertical?length:breadth);
        int gap=d.Px(edge);
        int x=side=="left"?d.Work.X+gap:side=="right"?d.Work.Right-w-gap:d.Work.X+(d.Work.W-w)/2;
        int y=side=="top"?d.Work.Y+gap:side=="bottom"?d.Work.Bottom-h-gap:d.Work.Y+(d.Work.H-h)/2;
        return (Clamp(d,x,y,w,h),new Obj{{"screen",d.Id},{"side",side},{"edge",edge}});
    }
    internal static Box Shape(Card c,Display d)
    {
        if(c.IsPeco)return new(0,0,c.Original.W,c.Original.H);
        if(c.Kind=="docks"){var r=Dock(c,d,c.After.S("side",c.Before.S("side","bottom")),c.After.I("edge",10)).Rect;return new(0,0,r.W,r.H);}
        return new(0,0,Math.Min(4096,d.Px(Math.Clamp(c.WidthDip,96,1600))),Math.Min(4096,d.Px(c.Folded?36:Math.Clamp(c.HeightDip,52,1600))));
    }
    internal static bool TryMove(Session s,Card c,Display d,double x,double y,string? side=null,bool protect=true)
    {
        if(!s.Ready||!c.Editable||!double.IsFinite(x)||!double.IsFinite(y)||d.Work.W<=0||d.Work.H<=0)return false;
        // Do not mix independent state engines within a single Apply.
        if(s.Cards.Any(other=>other!=c&&other.Changed&&(c.IsPeco||other.IsPeco)))return false;
        var shape=Shape(c,d);Box target;
        var placement=c.After.Copy();
        if(c.Kind=="docks")
        {
            string edgeSide=side??NearestSide(d,x+shape.W/2d,y+shape.H/2d);
            (target,placement)=Dock(c,d,edgeSide,c.Before.I("edge",10));
        }
        else
        {
            if(shape.W>d.Work.W||shape.H>d.Work.H)return false;
            if(c.IsPeco)target=Clamp(d,Round(x),Round(y),shape.W,shape.H);
            else
            {
                int dipX=Math.Clamp(d.Dip(x-d.Work.X),0,Math.Max(0,(int)Math.Floor((d.Work.W-shape.W)*96d/d.Dpi)));
                int dipY=Math.Clamp(d.Dip(y-d.Work.Y),0,Math.Max(0,(int)Math.Floor((d.Work.H-shape.H)*96d/d.Dpi)));
                target=Clamp(d,d.Work.X+d.Px(dipX),d.Work.Y+d.Px(dipY),shape.W,shape.H);
                placement["screen"]=d.Id;placement["x"]=dipX;placement["y"]=dipY;
                if(c.Kind=="widgets")placement["autoGrid"]=false;
            }
        }
        if(protect&&s.Cards.Any(other=>other!=c&&target.Overlaps(other.Current)))return false;
        if(target==c.Original&&d.Id==c.OriginalMonitor){c.After=c.Before.Copy();c.Current=c.Original;c.Monitor=c.OriginalMonitor;return true;}
        c.Current=target;c.After=placement;c.Monitor=d.Id;
        return true;
    }
    // Four templates rearrange existing, eligible Ouzen panels only. No creation,
    // content deletion, profile switching, hidden items or Windows icons.
    // All candidates preserve physical monitor and are tested against the proposed
    // map, including locked/fence/dock obstacles; crowded panels stay at their origin.
    internal static int Template(Session s,string name,bool rtl)
    {
        if(name is not ("study" or "work" or "gaming" or "minimal"))return 0;
        s.Reset();
        var eligible=s.Cards.Where(c=>c.Editable&&!c.IsPeco).ToArray();
        foreach(var d in s.Displays)
        {
            var order=eligible.Where(c=>c.Monitor==d.Id)
                .OrderBy(c=>c.Kind=="docks"?0:c.Kind=="groups"?2:1)
                .ThenBy(c=>name=="study"&&c.Type is "notes" or "todo" or "pomodoro" or "calendar"?0:
                    name=="gaming"&&c.Type is "cpu" or "gpu" or "ram" or "fps" or "network"?0:
                    name=="work"&&c.Type is "clock" or "calendar" or "agenda"?0:1)
                .ThenBy(c=>c.Id,StringComparer.Ordinal);
            foreach(var card in order)
            {
                var a=d.Work;int gap=d.Px(name=="minimal"?24:12);
                bool right=name=="gaming"||name=="work"&&!rtl||name=="study"&&rtl;
                bool bottom=name=="gaming"||name=="minimal";
                if(card.Kind=="docks")
                {
                    string side=name switch{"study"=>rtl?"right":"left","work"=>rtl?"left":"right","gaming"=>"top",_=>"bottom"};
                    TryMove(s,card,d,a.X+a.W/2d,a.Y+a.H/2d,side);
                    continue;
                }
                var shape=Shape(card,d);
                if(shape.W+2*gap>a.W||shape.H+2*gap>a.H)continue;
                var xs=new HashSet<int>{a.X+gap,a.Right-gap-shape.W};
                var ys=new HashSet<int>{a.Y+gap,a.Bottom-gap-shape.H};
                foreach(var other in s.Cards.Where(x=>x!=card&&x.Current.Overlaps(a)))
                {
                    xs.Add(other.Current.Right+gap);xs.Add(other.Current.X-shape.W-gap);
                    ys.Add(other.Current.Bottom+gap);ys.Add(other.Current.Y-shape.H-gap);
                }
                // Visit bounded, sorted axes directly; don't allocate and sort
                // the Cartesian product of all obstacle edges on the UI thread.
                // More than 384 attempts per card means the crowded card stays.
                var orderedX=xs.Where(x=>x>=a.X+gap&&x+shape.W<=a.Right-gap)
                    .OrderBy(x=>right?-x:x).Take(32).ToArray();
                var orderedY=ys.Where(y=>y>=a.Y+gap&&y+shape.H<=a.Bottom-gap)
                    .OrderBy(y=>bottom?-y:y).Take(32).ToArray();
                var points=name=="work"
                    ?orderedY.SelectMany(y=>orderedX.Select(x=>new Box(x,y,shape.W,shape.H)))
                    :orderedX.SelectMany(x=>orderedY.Select(y=>new Box(x,y,shape.W,shape.H)));
                foreach(var b in points.Take(384))
                    if(!s.Cards.Any(other=>other!=card&&b.Overlaps(other.Current,gap))&&TryMove(s,card,d,b.X,b.Y))break;
            }
        }
        return s.Cards.Count(c=>c.Changed);
    }
}
