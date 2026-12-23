using System.Runtime.InteropServices;
using System.Text;
namespace Ouzen;

internal sealed partial class MainWindow
{
    delegate bool WorkspaceEnumCallback(nint h,nint param);
    [DllImport("user32.dll", EntryPoint="EnumWindows")] static extern bool WorkspaceEnumWindows(WorkspaceEnumCallback callback,nint param);
    [DllImport("user32.dll", EntryPoint="GetClassNameW",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int WorkspaceClass(nint h,StringBuilder b,int max);
    [DllImport("user32.dll", EntryPoint="GetWindowThreadProcessId")] static extern uint WorkspacePid(nint h,out int pid);
    [DllImport("user32.dll", EntryPoint="IsWindowVisible")] static extern bool WorkspaceVisible(nint h);
    [DllImport("user32.dll", EntryPoint="PostMessageW",ExactSpelling=true)] static extern bool WorkspacePost(nint h,uint msg,nint wp,nint lp);
    [DllImport("user32.dll", EntryPoint="RegisterHotKey")] static extern bool WorkspaceReserve(nint h,int id,uint mods,uint key);
    [DllImport("user32.dll", EntryPoint="UnregisterHotKey")] static extern bool WorkspaceRelease(nint h,int id);
    async Task CheckWorkspaceAsync()
    {
        if(!CheckLibrary||Environment.GetEnvironmentVariable("OUZEN_CHECK_WORKSPACE")!="1")return;
        if(vm.Safe||S.A("widgets").Count!=0||S.A("docks").Count!=0||S.A("groups").Count!=0||
            S.B("organizerStartup")||S.B("startup")||S.S("workspaceHotkeys","off")!="off")
            throw new InvalidOperationException("Expected unused disposable workspace profile");
        var original=S.Copy();
        string fixture="Hosted workspace fixture "+Access.Id()[..8];
        int corePid=System.Diagnostics.Process.GetProcessesByName("Ouzen.Desktop.Core").Where(p=>{
            try {return string.Equals(p.MainModule?.FileName,Pipe.Core,StringComparison.OrdinalIgnoreCase);}
            catch{return false;}
        }).Single().Id;
        int Panels(out nint engine){
            int count=0;nint owner=0;
            WorkspaceEnumWindows((h,_)=>{
                WorkspacePid(h,out int pid);if(pid!=corePid)return true;
                var name=new StringBuilder(80);WorkspaceClass(h,name,name.Capacity);
                if(name.ToString()=="Ouzen.Desktop.Engine")owner=h;
                if(name.ToString()=="OuzenPanel"&&WorkspaceVisible(h))count++;
                return true;
            },0);
            engine=owner;return count;
        }
        async Task AssertPanels(int expected){
            for(int i=0;i<30;i++){if(Panels(out _)==expected)return;await Task.Delay(150);}
            throw new InvalidOperationException("Native panel visibility expected "+expected);
        }
        async Task<Obj> Status()=>await Pipe.Ask(new Obj{{"cmd","workspaceStatus"}});
        try{
            var test=S.Copy();test["profile"]="desktop";test["automatic"]=false;
            test["widgets"]=new Arr(new Obj{{"id","workspace-fixture"},{"name","Fixture clock"},{"type","clock"},{"enabled",true},{"width",180},{"height",100}});
            await Save(test);
            await AssertPanels(1);
            var file=Path.Combine(Library.Root,"settings.json");
            var bytes=await File.ReadAllBytesAsync(file);
            await Pipe.Ask(new Obj{{"cmd","workspaceClean"},{"value",true}});
            await AssertPanels(0);
            var cleanStatus=await Status();
            var cleanBytes=await File.ReadAllBytesAsync(file);
            if(!cleanStatus.B("clean")||!System.Linq.Enumerable.SequenceEqual(bytes,cleanBytes))
                throw new InvalidOperationException("Clean mode persisted or missing");
            await Pipe.Ask(new Obj{{"cmd","workspaceClean"},{"value",false}});
            await AssertPanels(1);
            var restoredStatus=await Status();
            var restoredBytes=await File.ReadAllBytesAsync(file);
            if(restoredStatus.B("clean")||!System.Linq.Enumerable.SequenceEqual(bytes,restoredBytes))
                throw new InvalidOperationException("Cleanup restoration changed settings");
            await vm.Read();
            WorkspaceSnapshots.SaveNew(db,fixture,S);
            var oldProfile=S.S("profile");
            var changed=S.Copy();changed["profile"]="work";
            await Save(changed);
            var snapshot=db.Load(WorkspaceSnapshots.Kind)[fixture]["settings"]!.AsObject();
            await Save(WorkspaceSnapshots.Merge(S,snapshot));
            if(S.S("profile")!=oldProfile||S.A("widgets").Count!=1)
                throw new InvalidOperationException("Snapshot restoration");
            await AssertPanels(1);
            // Occupy one exact profile combination in this same disposable UI thread:
            // the engine must report conflict rather than using the half-registered set.
            const uint mods=0x0001|0x0002|0x0004|0x4000;
            if(!WorkspaceReserve(0,0x1234,mods,0x78))throw new InvalidOperationException("Cannot reserve fixture key (runner already occupied)");
            try{
                var hot=S.Copy();hot["workspaceHotkeys"]="function";
                await Save(hot);
                if((await Status()).B("registered"))throw new InvalidOperationException("Conflict reported active");
            }finally{WorkspaceRelease(0,0x1234);}
            var keys=await Pipe.Ask(new Obj{{"cmd","workspaceRetryKeys"}});
            if(!keys.B("registered"))throw new InvalidOperationException("Retry did not register both keys");
            Panels(out nint engine);
            if(engine==0||!WorkspacePost(engine,0x0312,0x4f22,0))throw new InvalidOperationException("No native engine to dispatch synthetic registered hotkey");
            for(int i=0;i<20;i++){await Task.Delay(125);if((await Status()).S("profile")=="gaming")break;}
            await vm.Read();
            if(S.S("profile")!="gaming"||S.B("automatic"))
                throw new InvalidOperationException("Registered hotkey dispatch did not select next manual profile");
        }finally{
            await Pipe.Ask(new Obj{{"cmd","workspaceClean"},{"value",false}});
            await vm.Read();await Save(original);
            db.Exec("DELETE FROM saved WHERE kind=$p0 AND name=$p1",WorkspaceSnapshots.Kind,fixture);
        }
        Program.Log("PASS workspace real native hide/restore, no disk mutation, snapshot persistence/restore, OS hotkey conflict/retry and synthetic native dispatch");
    }
}
