using Ouzen.WindowLayouts;
using W=Ouzen.WindowLayouts.WindowLayoutService;

int passed=0;
void Check(bool condition,string message){if(!condition)throw new InvalidOperationException(message);Console.WriteLine("PASS "+message);passed++;}
void Refuse(Action action,string message){try{action();}catch(ArgumentException){Check(true,message);return;}throw new InvalidOperationException("Expected refusal: "+message);}
var work=new W.Rect(-1920,0,0,1040);
var actual=new W.Rect(-1800,50,-1100,650);
var normalized=W.Normalize(actual,work)!;
Check(normalized!=null&&W.Denormalize(normalized,work)==actual,"negative-origin monitor roundtrip");
Check(W.Normalize(new W.Rect(-2000,0,-1700,300),work)==null,"off-monitor capture rejected");
var scaled=W.Denormalize(normalized,new W.Rect(10,50,1290,770))!.Value;
Check(scaled.Left>=10&&scaled.Right<=1290&&scaled.Top>=50&&scaled.Bottom<=770,"resolved monitor placement bounded");
Check(W.Denormalize(new(double.NaN,0,.5,.5),work)==null,"nonfinite normalized geometry refused");
Check(W.Denormalize(new(0,.9,.5,.2),work)==null,"offscreen normalized geometry refused");
var exe=Path.Combine(Path.GetTempPath(),"Ouzen-Layout-Synthetic","a.exe");
var a=new W.Window(100,100,1,exe,"Fixture A","TEST",actual,work);
var b=a with{Handle=101,Pid=101,Title="Fixture B"};
var layout=W.Create("Study","study",[a,b]);
Check(layout.Windows.Length==2&&layout.Mode=="study","explicit saved window selection");
Refuse(()=>W.Create("bad","unknown",[a]),"invalid mode refused");
Refuse(()=>W.Create("ambiguous","work",[a,a with{Handle=200}]),"duplicate title/executable capture refused");
var map=new Dictionary<string,W.Rect>(StringComparer.OrdinalIgnoreCase){{"TEST",work}};
Check(W.MatchExisting(layout,[a,b],map).Length==2,"unique already-running windows map");
Check(W.MatchExisting(layout,[a,b,a with{Handle=200}],map).Length==1,"ambiguous live match skipped");
Check(W.MatchExisting(layout,[a,b],new Dictionary<string,W.Rect>()).Length==0,"missing monitor skipped");
Check(W.MatchExisting(layout,[a with{Title="Changed"},b],map).Length==1,"changed window title skipped");
string tmp=Directory.CreateTempSubdirectory("Ouzen-Layout-Fixture-").FullName;
try{
 string path=Path.Combine(tmp,"layouts.json");
 W.Save(path,[layout]);
 var saved=W.Load(path);
 Check(saved.Length==1&&saved[0].Name=="Study"&&saved[0].Windows.SequenceEqual(layout.Windows),"local layout persistence");
 W.Save(path,[]);
 Check(W.Load(path).Length==0,"intentional removal persisted");
 File.WriteAllText(path,"not json");Check(W.Load(path).Length==0,"corrupt store fails closed");
}finally{Directory.Delete(tmp,true);}
if(args.Length==4&&args[0]=="--native"){
 if(!OperatingSystem.IsWindows()||Environment.GetEnvironmentVariable("GITHUB_ACTIONS")!="true"||Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT")!="github-hosted")
  throw new InvalidOperationException("Native fixture is limited to a disposable hosted Windows runner.");
 string exePath=Path.GetFullPath(args[1]),oneTitle=args[2],otherTitle=args[3];
 W.Window Find(string title)=>W.Discover().Single(w=>string.Equals(w.Executable,exePath,StringComparison.OrdinalIgnoreCase)&&w.Title==title);
 W.Window fixture=Find(oneTitle),untouched=Find(otherTitle);
 var fixtureLayout=W.Create("Only one disposable fixture","work",[fixture]);
 // Offset chosen relative to the actual work area; never target another process or window.
 var original=fixtureLayout.Windows[0].Bounds;
 double newX=original.X<.2?.4:.05;
 if(newX+original.Width>1)newX=0;
 var changed=fixtureLayout with{Windows=[fixtureLayout.Windows[0] with{Bounds=original with{X=newX}}]};
 var preview=W.Preview(changed);
 Check(preview.Length==1&&preview[0].Live.Handle==fixture.Handle&&preview[0].Target.Left!=fixture.Bounds.Left,"native exact fixture preview changed position");
 var restored=W.Restore(changed,preview);
 Check(restored.Moved==1&&restored.Skipped==0,"native move exact selected fixture");
 System.Threading.Thread.Sleep(300);
 var moved=Find(oneTitle);
 Check(moved.Bounds==restored.UndoEntries[0].Placed&&moved.Bounds!=fixture.Bounds,"actual native HWND geometry changed");
 Check(Find(otherTitle).Bounds==untouched.Bounds,"unselected native fixture unchanged");
 var undo=W.UndoLast(restored.UndoEntries);
 System.Threading.Thread.Sleep(300);
 Check(undo.Moved==1&&Find(oneTitle).Bounds==fixture.Bounds,"actual same-window geometry undo restored");
 Check(Find(otherTitle).Bounds==untouched.Bounds,"unselected fixture still unchanged");
 var movedAgain=W.Restore(changed,W.Preview(changed));
 Check(movedAgain.Moved==1,"second native placement");
 // Return to original location through confirmed layout, then try old undo; stale geometry must skip.
 Check(W.Restore(fixtureLayout,W.Preview(fixtureLayout)).Moved==1,"native fixture independently repositioned");
 Check(W.UndoLast(movedAgain.UndoEntries).Skipped==1,"stale native undo refused");
 Check(Find(otherTitle).Bounds==untouched.Bounds,"unselected native fixture remained untouched");
}
Console.WriteLine($"All {passed} window layout fixture checks passed.");
