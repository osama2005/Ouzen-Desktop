using System.Diagnostics;
using System.Text;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml.Automation;

namespace Ouzen;

internal sealed partial class MainWindow
{
    // This is the original PecoFence window class, not a recreated Ouzen settings panel.
    [DllImport("user32.dll", EntryPoint="FindWindowW", CharSet=CharSet.Unicode, ExactSpelling=true)]
    static extern nint OrganizerFindNativeWindow(string className, string? title);
    [DllImport("user32.dll", EntryPoint="GetWindowThreadProcessId")]
    static extern uint OrganizerNativeWindowPid(nint window, out uint pid);
    [DllImport("user32.dll", EntryPoint="IsWindowVisible")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool OrganizerNativeWindowVisible(nint window);
    [DllImport("user32.dll", EntryPoint="AllowSetForegroundWindow")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool OrganizerAllowForeground(uint pid);
    static nint OrganizerNativeSettingsWindow(uint pid,bool visibleOnly=true)
    {
        if(pid==0)return 0;
        nint window=OrganizerFindNativeWindow("PecoFence.Settings",null);
        return window!=0&&OrganizerNativeWindowPid(window,out uint actual)!=0&&actual==pid&&(!visibleOnly||OrganizerNativeWindowVisible(window))
            ?window:0;
    }
    async Task<uint> OrganizerProcessId()
    {
        var status=(await OrganizerCli("status")) as Obj;
        nint control=OrganizerFindNativeWindow("OuzenDesktop.OrganizerEngine.Control",null);
        if(status==null||!uint.TryParse(status.S("pid"),out uint pid)||pid==0||
            !uint.TryParse(vm.Organizer.S("pid"),out uint owned)||pid!=owned||
            control==0||OrganizerNativeWindowPid(control,out uint actual)==0||actual!=pid)
            throw new IOException(L("Could not verify the running PecoFence engine.","تعذر التحقق من محرك PecoFence العامل."));
        return pid;
    }
    async Task OpenOriginalOrganizerSettings()
    {
        uint pid=await OrganizerProcessId();
        // The user opened these settings from Ouzen; allow the exact running PecoFence
        // process to receive foreground focus. Windows may decline, in which case PecoFence
        // uses its own normal window-activation path. Never force focus onto another process.
        OrganizerAllowForeground(pid);
        await OrganizerCli("settings","open-ui");
        for(int i=0;i<48;i++){
            if(OrganizerNativeSettingsWindow(pid)!=0)return;
            await Task.Delay(250);
        }
        Warn(L("PecoFence is active but its original settings window did not appear. Try opening it again; check the WebView2 Runtime if it still fails.",
            "محرك PecoFence يعمل، لكن نافذة إعداداته الأصلية لم تظهر. أعد فتحها، وتحقق من WebView2 Runtime إذا استمرّ العطل."));
    }
    Arr organizerFences = new();
    // All requests go to the bundled CLI's Ouzen-only named pipe. No shell parsing
    // or public network lookup is involved; the core confirms an owned, ready engine.
    async Task<Node?> OrganizerCli(params string[] args)
    {
        await vm.Read();
        if(!vm.Organizer.B("ready"))
            throw new InvalidOperationException(L("Enable Desktop Organization first.","فعّل تنظيم سطح المكتب أولًا."));
        var exe=Path.Combine(AppContext.BaseDirectory,"OrganizerEngine","pecofence-cli.exe");
        var info=new ProcessStartInfo(exe){
            UseShellExecute=false, CreateNoWindow=true,
            RedirectStandardOutput=true, RedirectStandardError=true,
            StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8,
            WorkingDirectory=Path.GetDirectoryName(exe)!
        };
        info.Environment.Remove("PECOFENCE_INSTANCE");
        info.Environment.Remove("OPENFENCE_INSTANCE");
        foreach(string a in new[]{"--compact","--timeout","12000"}.Concat(args))info.ArgumentList.Add(a);
        using var p=Process.Start(info)??throw new IOException(L("Organizer command failed to start.","تعذر تشغيل أمر التنظيم."));
        var stdout=p.StandardOutput.ReadToEndAsync();
        var stderr=p.StandardError.ReadToEndAsync();
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(16));
        try{await p.WaitForExitAsync(timeout.Token);}
        catch(OperationCanceledException){
            throw new IOException(L("Organizer did not reply. Refresh before repeating the action.","لم يرد محرك التنظيم. حدّث الحالة قبل تكرار الإجراء."));
        }
        var result=await stdout;
        var error=await stderr;
        if(p.ExitCode!=0)
            throw new IOException(L("Organizer command failed: ","تعذر تنفيذ أمر التنظيم: ")+error.Trim());
        return string.IsNullOrWhiteSpace(result)?null:Node.Parse(result);
    }
    static Arr OrganizerArray(Node? result)
        =>result as Arr??result?["result"] as Arr??new Arr();
    async Task LoadOrganizerPanels(bool draw=true)
    {
        organizerFences=OrganizerArray(await OrganizerCli("fence","list"));
        if(draw) Draw();
    }
    async Task OrganizerLifecycle(bool start)
    {
        if(start&&!await Confirm(L(
            "Enable PecoFence organization? The existing Ouzen groups remain saved but are temporarily hidden. Windows icons are managed by the organizer until it stops. Automatic grouping does not move files.",
            "تفعيل تنظيم PecoFence؟ تبقى مجموعات أوزن الحالية محفوظة لكنها تختفي مؤقتًا. يتولى المنظّم إدارة أيقونات سطح المكتب حتى إيقافه. التصنيف التلقائي لا ينقل الملفات.")))return;
        await vm.Change(start?"organizerStart":"organizerStop");
        // Forward user-initiated focus permission as soon as the core has started
        // its exact child process. The native --open-settings startup flag still
        // opens PecoFence if its initialization takes longer than the UI wait.
        if(start&&uint.TryParse(vm.Organizer.S("pid"),out uint pid)&&pid!=0)
            OrganizerAllowForeground(pid);
        Draw();
        for(int i=0;i<40;i++){
            await Task.Delay(300);
            await vm.Read();
            if(start&&vm.Organizer.B("ready")){
                Draw();
                // The bundled CLI invokes the same native settings command as the
                // PecoFence tray menu. Reopen after readiness to bring the actual window
                // forward even when it opened behind Ouzen during native startup.
                await OpenOriginalOrganizerSettings();
                return;
            }
            if(!start&&!vm.Organizer.B("active")){
                organizerFences=new Arr();Draw();return;
            }
            if(start&&!vm.Organizer.B("active"))
                throw new IOException(L("Organizer closed before it became ready. Check WebView2 and close other PecoFence copies.","أُغلق محرك التنظيم قبل أن يجهز. تحقق من WebView2 وأغلق نسخ PecoFence الأخرى."));
        }
        Draw();
        Warn(L("Organizer transition is still pending. Refresh status in a moment.","تغيير حالة المنظّم لم يكتمل بعد. حدّث الحالة بعد قليل."));
    }
    async Task OrganizerAction(params string[] args)
    {
        await OrganizerCli(args);
        await LoadOrganizerPanels();
    }
    void OrganizerControls()
    {
        var engine=vm.Organizer;
        var active=engine.B("active");
        var ready=engine.B("ready");
        var card=Section(L("Desktop Organization · PecoFence","تنظيم سطح المكتب · محرك PecoFence"),
            L("Use the original PecoFence application and its own desktop fences, menus, appearance and complete organization settings. Ouzen only controls activation and startup.",
            "استخدم برنامج PecoFence الأصلي بلوحاته وقوائمه ومظهره وإعدادات تنظيمه الكاملة على سطح المكتب. يتحكم أوزن فقط في التفعيل وبدء التشغيل."));
        string stateLabel=!engine.B("available")?L("Engine unavailable","ملفات المحرك غير متوفرة"):
            engine.B("stopping")?L("Restoring desktop…","جارٍ استعادة سطح المكتب…"):
            ready?L("Organizer active","المنظّم يعمل"):
            active?L("Organizer starting…","جارٍ تشغيل المنظّم…"):
            engine.B("conflict")?L("Standalone PecoFence is open. Exit it first.","نسخة PecoFence المستقلة مفتوحة. أغلقها أولًا."):
            L("Organizer off","المنظّم متوقف");
        card.Children.Add(Txt(stateLabel,16,true));
        var originalLabel=L("Open original PecoFence settings","فتح إعدادات PecoFence الأصلية");
        var original=Btn(originalLabel, OpenOriginalOrganizerSettings,true,"\uE713");
        Tip(original,originalLabel);
        AutomationProperties.SetAutomationId(original,"Ouzen.Organizer.OriginalSettings");
        original.IsEnabled=ready;
        var toggleLabel=active?L("Stop organizer","إيقاف المنظّم"):L("Enable organizer","تفعيل المنظّم");
        var toggle=Btn(toggleLabel,()=>OrganizerLifecycle(!active),!active,active?"\uE711":"\uE768");
        Tip(toggle,toggleLabel);
        toggle.IsEnabled=active||engine.B("available")&&!engine.B("conflict")&&!vm.Safe;
        card.Children.Add(Strip(active?original:toggle,active?toggle:original,Btn(L("Refresh status","تحديث الحالة"),async()=>{
            await vm.Read();
            Draw();
        })));
        Toggle(card,L("Start organizer when Ouzen starts","تشغيل المنظّم عند بدء أوزن"),S.B("organizerStartup"),v=>Run(async()=>{
            var draft=S.Copy();draft["organizerStartup"]=v;await Save(draft);
        }));
        if(!active){
            card.Children.Add(Hint(L("Enable to open the original settings on your desktop. Saved Ouzen groups are available below while the organizer is off.",
                "فعّل المنظّم لفتح إعداداته الأصلية على سطح المكتب. تبقى مجموعات أوزن المحفوظة متاحة أدناه أثناء إيقافه.")));
            return;
        }
        if(!ready)return;
        card.Children.Add(Hint(L("Create fences, change their appearance, sort items, manage layouts or show the Windows desktop from PecoFence's own settings, tray icon or a fence's right-click menu.",
            "أنشئ اللوحات وغيّر مظهرها ورتّب العناصر وأدر التخطيطات أو أظهر سطح مكتب ويندوز من إعدادات PecoFence الأصلية أو أيقونته بجوار الساعة أو قائمة النقر بالزر الأيمن على اللوحة.")));
        card.Children.Add(Hint(L("The embedded copy has its own saved configuration. Independent startup, updater, usage reports and leaving Windows icons hidden after exit are disabled; Ouzen handles startup, updates and desktop restoration.",
            "تحتفظ النسخة المدمجة بإعداداتها الخاصة. يُعطّل التشغيل المستقل والتحديث وتقارير الاستخدام وإبقاء أيقونات ويندوز مخفية عند الخروج؛ يتولى أوزن بدء التشغيل والتحديث واستعادة سطح المكتب.")));
        card.Children.Add(Hint(L("Manual file actions in a native fence (move, rename, delete) affect actual files, just as in Explorer.",
            "إجراءات الملفات اليدوية في اللوحة الأصلية (النقل وإعادة التسمية والحذف) تؤثر في الملفات الفعلية مثل مستكشف ويندوز.")));
    }
}
