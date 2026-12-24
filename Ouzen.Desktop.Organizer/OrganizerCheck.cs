using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;

namespace Ouzen;

internal sealed partial class MainWindow
{
    [DllImport("user32.dll", EntryPoint="PostMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool OrganizerPostNativeMessage(nint h,uint msg,nuint w,nint l);
    // A real original-settings page reports its WebView2 drawn signal to PecoFence
    // logging; a visible empty frame alone does not establish that the page loaded.
    static int OrganizerNativeDrawnCount()
    {
        string log=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "OuzenOrganizer","pecofence.log");
        try{
            using var fs=new FileStream(log,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
            using var reader=new StreamReader(fs);
            return reader.ReadToEnd().Split("settings: page drawn",StringSplitOptions.None).Length-1;
        }catch(IOException){return 0;}
    }
    async Task OrganizerLeaveInlineSettings(uint pid)
    {
        Go("home");
        await OrganizerWait(()=>Task.FromResult(OrganizerNativeSettingsWindow(pid)==0),
            "Inline organizer settings remained visible outside its page",15);
    }
    async Task OrganizerEnterInlineSettings(uint pid)
    {
        Go("groups");
        await OrganizerWait(()=>Task.FromResult(OrganizerNativeSettingsWindow(pid)!=0&&OrganizerNativeDrawnCount()>0),
            "Inline organizer WebView did not appear inside the Organizer page",45);
    }
    [DllImport("shell32.dll")]
    static extern void SHGetSetSettings(IntPtr state,uint mask,bool set);
    static bool OrganizerWindowsIconsHidden(){
        var ptr=Marshal.AllocHGlobal(128);
        try{
            for(int i=0;i<128;i++)Marshal.WriteByte(ptr,i,0);
            SHGetSetSettings(ptr,0x4000,false); // SSF_HIDEICONS
            return (Marshal.ReadInt32(ptr)&(1<<12))!=0;
        }finally{Marshal.FreeHGlobal(ptr);}
    }
    async Task OrganizerWait(Func<Task<bool>> check,string message,int seconds=45)
    {
        var end=DateTime.UtcNow.AddSeconds(seconds);
        while(DateTime.UtcNow<end){
            if(await check())return;
            await Task.Delay(250);
        }
        throw new InvalidOperationException(message);
    }
    static Button? OrganizerFindButton(DependencyObject node,string name)
    {
        if(node is Button b&&(AutomationProperties.GetName(b)==name||b.Content?.ToString()==name))return b;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)
            if(OrganizerFindButton(VisualTreeHelper.GetChild(node,i),name) is Button found)return found;
        return null;
    }
    async Task OrganizerPress(string name,bool popup=false)
    {
        Button? b=null;
        await OrganizerWait(()=>{
            b=popup?VisualTreeHelper.GetOpenPopupsForXamlRoot(root.XamlRoot)
                .Select(p=>p.Child is {} ch?OrganizerFindButton(ch,name):null).FirstOrDefault(x=>x!=null)
                :OrganizerFindButton(root,name);
            return Task.FromResult(b!=null&&b.IsEnabled);
        },"Missing organizer control "+name,10);
        ((IInvokeProvider)new ButtonAutomationPeer(b!).GetPattern(PatternInterface.Invoke)).Invoke();
        await Task.Delay(250);
    }
    async Task CheckOrganizerAsync(string phase)
    {
        if(!CheckLibrary||Environment.GetEnvironmentVariable("OUZEN_CHECK_ORGANIZER")!=phase)
            throw new InvalidOperationException("Organizer QA is restricted to hosted fixtures.");
        Go("groups");
        await Task.Delay(850);
        var profile=Path.Combine(Library.Root,"OrganizerEngine");
        string oldProfile=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"PecoFenceArabic","config.json");
        string? oldHash=File.Exists(oldProfile)?Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(oldProfile))):null;
        bool StandaloneUntouched()=>oldHash==null?!File.Exists(oldProfile):File.Exists(oldProfile)&&
            oldHash==Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(oldProfile)));
        async Task<bool> Ready(){await vm.Read();return vm.Organizer.B("ready");}
        async Task<bool> FenceExists(){
            try{return OrganizerArray(await OrganizerCli("fence","list")).OfType<Obj>().Any(f=>f.S("title")=="Ouzen QA fence");}
            catch{return false;}
        }
        if(phase=="startup"){
            await OrganizerWait(Ready,"Opt-in organizer startup did not become ready",60);
            await OrganizerWait(FenceExists,"Persisted fence not restored",60);
            await OrganizerWait(()=>Task.FromResult(OrganizerWindowsIconsHidden()),"Organizer startup did not manage actual shell icons",45);
            var draft=S.Copy();draft["organizerStartup"]=false;await Save(draft);
            if(!StandaloneUntouched())throw new InvalidOperationException("Standalone profile changed");
            await LoadOrganizerPanels();
            Program.Log("Organizer QA passed startup");
            return; // external disposable runner checks parent process failure and recovery
        }
        if(phase!="bootstrap"||Directory.Exists(profile)||vm.Organizer.B("active")||OrganizerWindowsIconsHidden())
            throw new InvalidOperationException("Expected clean organizer and visible shell icons");
        // Keep the exact, existing legacy group payload byte-for-byte while switching modes.
        var seed=S.Copy();
        seed.A("groups").Add(new Obj{{"id","organizer-ci-legacy"},{"name","Existing Ouzen group"},
            {"type","group"},{"enabled",false},{"items",new Arr()}});
        await Save(seed);
        string previousGroups=S.A("groups").ToJsonString();
        string fixture=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            "Ouzen-Organizer-QA-"+Guid.NewGuid().ToString("N")+".txt");
        File.WriteAllText(fixture,"disposable organizer fixture");
        byte[] original=File.ReadAllBytes(fixture);
        try{
            // The actual native standalone mutex is used for this conflict test.
            using(var external=new Mutex(true,@"Local\PecoFence.SingleInstance",out bool created)){
                if(!created)throw new InvalidOperationException("Existing standalone organizer mutex");
                try{
                    await vm.Read();
                    if(!vm.Organizer.B("conflict"))throw new InvalidOperationException("Standalone conflict not detected");
                    bool refused=false;try{await vm.Change("organizerStart");}catch(IOException){refused=true;}
                    if(!refused)throw new InvalidOperationException("Conflicting organizer started");
                }finally{external.ReleaseMutex();}
            }
            await vm.Read();Draw();
            await OrganizerPress(L("Enable organizer","تفعيل المنظّم"));
            await OrganizerPress(L("Continue","متابعة"),true);
            await OrganizerWait(async()=>!busy&&await Ready(),"Organizer activation did not finish",65);
            uint nativePid=await OrganizerProcessId();
            await OrganizerWait(()=>Task.FromResult(OrganizerNativeSettingsWindow(nativePid)!=0&&OrganizerNativeDrawnCount()>0),
                "Native PecoFence settings and WebView2 content did not open on activation",45);
            var inlineHandle=OrganizerNativeSettingsWindow(nativePid);
            await OrganizerLeaveInlineSettings(nativePid);
            if(!(await Ready())||(await OrganizerProcessId())!=nativePid)
                throw new InvalidOperationException("Closing native settings stopped/restarted PecoFence");
            await OrganizerEnterInlineSettings(nativePid);
            if(OrganizerNativeSettingsWindow(nativePid)!=inlineHandle)
                throw new InvalidOperationException("Navigating pages unexpectedly created a second settings host");
            if(OrganizerFindButton(root,L("Open original PecoFence settings","فتح إعدادات PecoFence الأصلية"))!=null)
                throw new InvalidOperationException("External settings launch button remains");
            if(OrganizerFindButton(root,L("New fence","لوحة جديدة"))!=null||
                OrganizerFindButton(root,L("Live folder","مجلد حي"))!=null||
                OrganizerFindButton(root,L("Smart fence","لوحة ذكية"))!=null)
                throw new InvalidOperationException("Duplicate Ouzen fence-creation controls remain");
            // Real native per-fence options stay inside the retained child.
            await OrganizerEnterInlineSettings(nativePid);
            var status=(await OrganizerCli("status"))!.AsObject();
            if(status.S("appVersion")!="0.5.7"||!Path.GetFullPath(status.S("configPath")).StartsWith(profile+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Pinned engine identity/profile mismatch");
            foreach(string setting in new[]{"autostart","autoCheckUpdates","usageStats","keepIconsHidden","showTrayIcon"}){
                var value=await OrganizerCli("settings","get",setting);
                if(value?.ToString()!="false")throw new InvalidOperationException("Forbidden embedded setting "+setting);
            }
            await OrganizerAction("fence","create","--title","Ouzen QA fence");
            if(!await FenceExists())throw new InvalidOperationException("Real fence not created");
            // This is the original fence-specific options command also used by the
            // native desktop fence's context menu, not a Ouzen substitute dialog.
            var fence=OrganizerArray(await OrganizerCli("fence","list")).OfType<Obj>().Single(f=>f.S("title")=="Ouzen QA fence");
            await OrganizerCli("fence","open-options",fence.S("id"));
            await OrganizerWait(()=>Task.FromResult(OrganizerNativeSettingsWindow(nativePid)!=0),
                "Native per-fence options did not remain inline",45);
            if(OrganizerNativeSettingsWindow(nativePid)!=inlineHandle)
                throw new InvalidOperationException("Fence options created another window");
            await OrganizerEnterInlineSettings(nativePid);
            await OrganizerAction("snapshot","save","Ouzen QA snapshot");
            if(!File.ReadAllBytes(fixture).SequenceEqual(original)||S.A("groups").ToJsonString()!=previousGroups)
                throw new InvalidOperationException("Original file or legacy groups changed");
            await OrganizerWait(()=>Task.FromResult(OrganizerWindowsIconsHidden()),"Real desktop icon hiding not observed");
            await OrganizerCli("windows-desktop","start");
            await OrganizerWait(()=>Task.FromResult(!OrganizerWindowsIconsHidden()),"Show Windows desktop did not restore icons");
            await OrganizerCli("windows-desktop","end");
            await OrganizerWait(()=>Task.FromResult(OrganizerWindowsIconsHidden()),"Return to fences did not hide real icons");
            await Capture("Organizer-active");
            await OrganizerPress(L("Stop organizer","إيقاف المنظّم"));
            await OrganizerWait(async()=>{await vm.Read();return !busy&&!vm.Organizer.B("active");},"Organizer did not stop",50);
            await OrganizerWait(()=>Task.FromResult(!OrganizerWindowsIconsHidden()),"Stop did not restore desktop icons");
            if(!File.Exists(Path.Combine(profile,"config.json"))||!StandaloneUntouched()||S.A("groups").ToJsonString()!=previousGroups)
                throw new InvalidOperationException("Organizer persistence or standalone isolation failed");
            var draft=S.Copy();draft["organizerStartup"]=true;await Save(draft);
            Program.Log("Organizer QA passed bootstrap");
            await ExitAll();
        }finally{if(File.Exists(fixture))File.Delete(fixture);}
    }
}
