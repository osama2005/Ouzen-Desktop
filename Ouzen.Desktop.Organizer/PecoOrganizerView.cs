using System.Diagnostics;
using System.Text;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml.Automation;

namespace Ouzen;

internal sealed partial class MainWindow
{
    Arr organizerFences = new();
    // All requests go to the bundled CLI's Ouzen-only named pipe. No shell parsing
    // or public network lookup is involved; the core confirms an owned, ready engine.
    async Task<Node?> OrganizerCli(params string[] args)
    {
        await vm.Read();
        if(args.Length==2&&args[0]=="settings"&&args[1]=="open-ui"&&!InlineHostVisible())
            throw new InvalidOperationException(L("Return to Desktop Organization to load the integrated settings.","ارجع إلى تنظيم سطح المكتب لتحميل الإعدادات المدمجة."));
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
            "Enable desktop organization? Existing Ouzen groups stay saved but are temporarily hidden. Windows icons are managed by the organizer until it stops. Automatic grouping does not move files.",
            "تفعيل تنظيم سطح المكتب؟ تبقى مجموعات أوزن الحالية محفوظة وتختفي مؤقتًا. يتولى المنظّم إدارة أيقونات سطح المكتب حتى إيقافه. التصنيف التلقائي لا ينقل الملفات.")))return;
        if(!start) HideOrganizerInline();
        await vm.Change(start?"organizerStart":"organizerStop");
        Draw();
        for(int i=0;i<40;i++){
            await Task.Delay(300);
            await vm.Read();
            if(start&&vm.Organizer.B("ready")){Draw();return;}
            if(!start&&!vm.Organizer.B("active")){
                organizerFences=new Arr();Draw();return;
            }
            if(start&&!vm.Organizer.B("active"))
                throw new IOException(L("Desktop organizer closed before it became ready. Close any other standalone organizer and try again.",
                    "أُغلق محرك تنظيم سطح المكتب قبل أن يجهز. أغلق أي منظّم مستقل آخر وحاول ثانية."));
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
        var card=Section(L("Desktop Organization","تنظيم سطح المكتب"),
            L("Manage the original organization options here, inside Ouzen. The native desktop engine applies changes directly.",
              "أدر إعدادات التنظيم الكاملة هنا داخل أوزن. يطبّق المحرّك الأصلي تغييراتك مباشرة على سطح المكتب."));
        string stateLabel=!engine.B("available")?L("Engine unavailable","ملفات المحرك غير متوفرة"):
            engine.B("stopping")?L("Restoring desktop…","جارٍ استعادة سطح المكتب…"):
            ready?L("Organizer active","المنظّم يعمل"):
            active?L("Organizer starting…","جارٍ تشغيل المنظّم…"):
            engine.B("conflict")?L("Another standalone organizer is open. Exit it first.","منظّم مستقل آخر مفتوح. أغلقه أولًا."):
            L("Organizer off","المنظّم متوقف");
        card.Children.Add(Txt(stateLabel,16,true));
        var toggleLabel=active?L("Stop organizer","إيقاف المنظّم"):L("Enable organizer","تفعيل المنظّم");
        var toggle=Btn(toggleLabel,()=>OrganizerLifecycle(!active),!active,active?"\uE711":"\uE768");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(toggle,"Ouzen.Organizer.Toggle");
        Tip(toggle,toggleLabel);
        toggle.IsEnabled=active||engine.B("available")&&!engine.B("conflict")&&!vm.Safe;
        card.Children.Add(Strip(toggle,Btn(L("Refresh status","تحديث الحالة"),async()=>{
            await vm.Read();
            ResetOrganizerInlineRetry();
            Draw();
        })));
        Toggle(card,L("Start organizer when Ouzen starts","تشغيل المنظّم عند بدء أوزن"),S.B("organizerStartup"),v=>Run(async()=>{
            var draft=S.Copy();draft["organizerStartup"]=v;await Save(draft);
        }));
        if(!active){
            card.Children.Add(Hint(L("Enable the organizer to edit all its settings here. Saved Ouzen groups remain available below while it is off.",
                "فعّل المنظّم لتحرير إعداداته هنا. تبقى مجموعات أوزن المحفوظة متاحة أدناه أثناء إيقافه.")));
            return;
        }
        if(!ready)return;
        card.Children.Add(Hint(L("Manual file operations in a desktop fence affect actual files, just as in Explorer.",
            "إجراءات الملفات اليدوية داخل اللوحات تؤثر في الملفات الفعلية مثل مستكشف ويندوز.")));
        AddOrganizerInline();
    }
}
