global using Obj=System.Text.Json.Nodes.JsonObject;
global using Arr=System.Text.Json.Nodes.JsonArray;
global using Node=System.Text.Json.Nodes.JsonNode;
using Ouzen;
namespace Ouzen {
internal static class Access {
 public static string S(this Obj? o,string k,string d="")=>o?[k]?.ToString()??d;
 public static int I(this Obj? o,string k,int d=0)=>int.TryParse(o.S(k),out var n)?n:d;
 public static bool B(this Obj? o,string k,bool d=false)=>bool.TryParse(o.S(k),out var n)?n:d;
 public static Arr A(this Obj o,string k)=>o[k] as Arr??new();
 public static Obj O(this Obj o,string k)=>o[k] as Obj??new();
 public static Obj Copy(this Obj o)=>o.DeepClone().AsObject();
}
}
internal static class Program {
 static int checks;
 static void Check(bool b,string name){if(!b)throw new Exception("FAIL: "+name);checks++;Console.WriteLine("PASS "+name);}
 static Obj R(int x,int y,int w,int h)=>new(){{"x",x},{"y",y},{"w",w},{"h",h}};
 static Obj D(string id,int x,int y,int w,int h,int dpi,bool p)=>new(){{"id",id},{"bounds",R(x,y,w,h)},{"work",R(x,y,w,h-40)},{"dpi",dpi},{"primary",p}};
 static Obj P(string kind,string id,int x,int y,int w,int h,int wd,int hd,bool move=true)
 =>new(){{"kind",kind},{"id",id},{"name",id},{"type",id},{"editable",move},{"rect",R(x,y,w,h)},
        {"screen","A"},{"dpi",96},{"widthDip",wd},{"heightDip",hd},{"iconDip",38},{"spacingDip",14},{"linkCount",3},
        {"placement",kind=="docks"?new Obj{{"side","bottom"},{"edge",10}}:new Obj{{"x",x},{"y",y},{"autoGrid",true}}}};
 static DesktopMapLogic.Session Session()=>DesktopMapLogic.Parse(new Obj{{"current",true},{"revision",5},{"organizerReady",true},
    {"topology",new Arr(D("A",0,0,1920,1080,96,true),D("B",-1440,-300,1440,1000,144,false))},
    {"items",new Arr(P("widgets","clock",800,400,260,120,260,120),P("widgets","calendar",1100,400,260,120,260,120),
         P("docks","dock",874,970,172,60,260,120),P("groups","fixed",40,40,295,232,295,232,false))}});
 static void Main(){
    var s=Session();var a=s.Displays[0];var b=s.Displays[1];var c=s.Cards[0];var dock=s.Cards[2];var fixedPanel=s.Cards[3];
    Check(s.Ready&&s.Bounds.X==-1440&&s.Bounds.Y==-300,"physical topology with negative coordinates");
    Check(!DesktopMapLogic.TryMove(s,c,a,45,50),"collision rejected");
    Check(!DesktopMapLogic.TryMove(s,fixedPanel,a,900,50),"locked panel rejected");
    Check(DesktopMapLogic.TryMove(s,c,b,-1200,-250),"cross-monitor move");
    Check(c.Current.W==390&&c.Current.H==180&&b.Work.Contains(c.Current)&&c.After.S("screen")=="B"&&!c.After.B("autoGrid",true),"DPI and logical coordinate conversion");
    Check(s.Changes().Count==1&&c.Before.B("autoGrid"),"manual draft only changes scoped fields");
    s.Reset();Check(!c.Changed&&c.Current==c.Original&&s.Changes().Count==0,"cancel/reset is lossless");
    Check(DesktopMapLogic.TryMove(s,dock,b,-1200,200,"left")&&dock.After.S("side")=="left"&&b.Work.Contains(dock.Current),"floating dock snaps and reorients");
    s.Reset();
    var fenceId=Guid.NewGuid().ToString();
    DesktopMapLogic.IncludeFences(s,new Arr(new Obj{{"id",fenceId},{"title","Fence"},{"kind","virtual"},
        {"rect",R(400,40,220,200)},{"windowRect",R(400,40,220,200)},{"monitorConnected",true},{"tabs",new Arr()}}));
    var fence=s.Cards.Single(x=>x.IsPeco);
    Check(fence.Editable&&DesktopMapLogic.TryMove(s,fence,a,500,700),"actual standalone fence is eligible");
    Check(!DesktopMapLogic.TryMove(s,c,a,700,100),"no mixed-engine apply");
    s.Reset();
    var originals=s.Cards.ToDictionary(x=>x.Key,x=>x.Original);
    foreach(var mode in new[]{"study","work","gaming","minimal"}){
        var n=DesktopMapLogic.Template(s,mode,false);
        Check(n>0,"template "+mode+" actual reposition");
        Check(fixedPanel.Current==fixedPanel.Original&&fence.Current==fence.Original,"template excludes fixed/Peco "+mode);
        Check(s.Cards.Where(x=>x.Changed).All(x=>s.On(x)!.Work.Contains(x.Current)&&s.Cards.All(y=>x==y||!x.Current.Overlaps(y.Current))),"template collision/work area "+mode);
        s.Reset();
    }
    Check(DesktopMapLogic.Template(s,"unknown",false)==0,"unknown template rejected");
    Check(s.Cards.All(x=>x.Current==originals[x.Key]),"all four previews reversible");
    var bad=DesktopMapLogic.Parse(new Obj{{"current",true},{"revision",2},{"topology",new Arr(D("A",0,0,1920,1080,0,true))}});
    Check(!bad.Ready,"invalid DPI fails closed");
    Console.WriteLine($"{checks} checks passed.");
 }
}
