using System.Diagnostics;
using System.Text;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml.Automation;

namespace Ouzen;

internal sealed partial class MainWindow
{
    Arr organizerFences = new();
    string organizerActivationSnapshot="", organizerActivationMessage="";
    bool organizerActivationSuccess;
    async Task ArrangeOnExplicitActivation()
    {
        organizerActivationSnapshot="";
        organizerActivationSuccess=false;
        try{
            var result=await OrganizerCli("rule","activate") as Obj;
            if(result==null)throw new IOException("Invalid organizer activation reply");
            int moved=result.I("moved",-1);
            string snapshot=result.S("snapshotId");
            if(moved<0)throw new IOException("Invalid organizer activation count");
            if(moved>0&&Guid.TryParse(snapshot,out _))organizerActivationSnapshot=snapshot;
            if(result.S("warning").Length>0 || (moved>0&&organizerActivationSnapshot.Length==0)){
                organizerActivationMessage=L("Organization may have changed but its save could not be confirmed. Check Layout and backup; do not repeat automatically.",
                    "قد يكون ترتيب الأيقونات تغيّر، لكن تعذّر تأكيد الحفظ. راجع التخطيط والنسخ الاحتياطية؛ لن نعيد العملية تلقائيًا.");
                return;
            }
            organizerActivationSuccess=true;
            organizerActivationMessage=moved>0
                ?L($"Automatically arranged {moved} icons. Previous layout saved.",$"رُتّبت {moved} أيقونة تلقائيًا. حُفظ التخطيط السابق.")
                :L("No eligible inbox icons to arrange; existing groups were kept.","لا توجد أيقونات مؤهلة للترتيب؛ بقيت اللوحات الحالية كما هي.");
        }catch(Exception ex){
            Program.Log("Organizer activation arrangement "+ex.GetType().Name+": "+ex.Message);
            organizerActivationMessage=L("Automatic arrangement could not be confirmed. Review the organizer and its snapshots before retrying manually.",
                "تعذّر تأكيد الترتيب التلقائي. راجع المنظّم ونسخه الاحتياطية قبل إعادة المحاولة يدويًا.");
        }
    }
    async Task RestoreActivationLayout()
    {
        string snapshot=organizerActivationSnapshot;
        if(!Guid.TryParse(snapshot,out _))return;
        if(!await Confirm(L("Restore the full organizer layout saved before activation? Later layout edits may be replaced; files themselves are not moved.",
            "استعادة تخطيط المنظّم الكامل المحفوظ قبل التفعيل؟ قد تُستبدل تعديلات التخطيط اللاحقة، ولن تُنقل الملفات نفسها.")))return;
        var result=await OrganizerCli("snapshot","restore",snapshot) as Obj;
        if(result==null||!result.B("changed")||!string.Equals(result.S("restored"),snapshot,StringComparison.OrdinalIgnoreCase)||result.S("warning").Length>0)
            throw new IOException(L("Restore could not be confirmed. Check Layout and backup.","تعذّر تأكيد الاستعادة. راجع التخطيط والنسخ الاحتياطية."));
        organizerActivationSnapshot="";
        organizerActivationSuccess=true;
        organizerActivationMessage=L("Layout before automatic organization restored.","أُعيد التخطيط السابق للترتيب التلقائي.");
        Draw();
    }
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
            "Enable PecoFence and automatically arrange eligible unassigned icons once? Existing Ouzen groups stay saved but temporarily hidden; locked or manually placed items stay where they are. A previous layout is saved before sorting. Files themselves are not moved.",
            "تفعيل بيكو فنس وترتيب الأيقونات المؤهلة غير المصنفة تلقائيًا مرة واحدة؟ تبقى مجموعات أوزن محفوظة وتختفي مؤقتًا؛ تبقى العناصر المقفلة أو المرتبة يدويًا في مكانها. يُحفظ التخطيط السابق قبل الفرز، ولا تُنقل الملفات نفسها.")))return;
        if(!start) HideOrganizerInline();
        else { organizerActivationSnapshot="";organizerActivationMessage="";organizerActivationSuccess=false; }
        await vm.Change(start?"organizerStart":"organizerStop");
        Draw();
        for(int i=0;i<40;i++){
            await Task.Delay(300);
            await vm.Read();
            if(start&&vm.Organizer.B("ready")){
                // This is the explicit Enable command only: do not auto-sort on
                // startup, refresh, redraw, automatic polling or navigation.
                await ArrangeOnExplicitActivation();
                // The durable, visible inline result already reports success
                // or uncertainty; avoid a duplicate global banner taking
                // vertical space from the native settings at small sizes.
                Draw();
                return;
            }
            if(!start&&!vm.Organizer.B("active")){
                organizerFences=new Arr();organizerActivationMessage="";organizerActivationSnapshot="";Draw();return;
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
        // The page already has its own title. Keep its engine controls in a
        // single compact strip so the real integrated settings are visible sooner.
        var card=Stack(6);
        bool inline=ready&&!organizerLayoutStudio;
        if(!inline)items.Children.Add(Box(card,12));
        string stateLabel=!engine.B("available")?L("Engine unavailable","ملفات المحرك غير متوفرة"):
            engine.B("stopping")?L("Restoring desktop…","جارٍ استعادة سطح المكتب…"):
            ready?L("Organizer active","المنظّم يعمل"):
            active?L("Organizer starting…","جارٍ تشغيل المنظّم…"):
            engine.B("conflict")?L("Another standalone organizer is open. Exit it first.","منظّم مستقل آخر مفتوح. أغلقه أولًا."):
            L("Organizer off","المنظّم متوقف");
        var stateText=Txt(stateLabel,16,true,fg,true);
        AutomationProperties.SetAutomationId(stateText,"Ouzen.Organizer.State");
        if(!inline)card.Children.Add(Pair(stateText,Symbol(ready?"\uE73E":"\uE946",19,ready?WorkspaceAccent:muted),8));
        var toggleLabel=active?L("Stop organizer","إيقاف المنظّم"):L("Enable organizer","تفعيل المنظّم");
        var toggle=Btn(toggleLabel,()=>OrganizerLifecycle(!active),!active,active?"\uE711":"\uE768");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(toggle,"Ouzen.Organizer.Toggle");
        AutomationProperties.SetName(toggle,toggleLabel);
        toggle.IsEnabled=active||engine.B("available")&&!engine.B("conflict")&&!vm.Safe;
        var refresh=Btn(L("Refresh status","تحديث الحالة"),async()=>{
            await vm.Read();
            ResetOrganizerInlineRetry();
            Draw();
        },false,"\uE72C");
        AutomationProperties.SetAutomationId(refresh,"Ouzen.Organizer.Refresh");
        AutomationProperties.SetName(refresh,L("Refresh status","تحديث الحالة"));
        if(inline){
            var layout=Btn(L("Layout studio","استوديو الترتيب"),()=>{
                organizerLayoutStudio=true;JumpTop();return Task.CompletedTask;
            },false,"\uE7F4");
            AutomationProperties.SetAutomationId(layout,"Ouzen.Organizer.LayoutStudio");
            AutomationProperties.SetName(layout,L("Layout studio","استوديو الترتيب"));
            card.Children.Add(Strip(stateText,toggle,refresh,layout));
        }else{
            if(ready){
                var settings=Btn(L("Organizer settings","إعدادات بيكو فنس"),()=>{
                    organizerLayoutStudio=false;JumpTop();return Task.CompletedTask;
                },true,"\uE713");
                AutomationProperties.SetAutomationId(settings,"Ouzen.Organizer.SettingsPage");
                AutomationProperties.SetName(settings,L("Organizer settings","إعدادات بيكو فنس"));
                card.Children.Add(Strip(toggle,refresh,settings));
            }else card.Children.Add(Strip(toggle,refresh));
        }
        // Keep the persistent startup option available in the normal Layout
        // Studio and inactive page rather than consuming a full native row.
        if(!inline)Toggle(card,L("Start organizer when Ouzen starts","تشغيل المنظّم عند بدء أوزن"),S.B("organizerStartup"),v=>Run(async()=>{
            var draft=S.Copy();draft["organizerStartup"]=v;await Save(draft);
        }));
        if(!active){
            card.Children.Add(Hint(L("Enable the organizer to edit all its settings here. Saved Ouzen groups remain available below while it is off.",
                "فعّل المنظّم لتحرير إعداداته هنا. تبقى مجموعات أوزن المحفوظة متاحة أدناه أثناء إيقافه.")));
            return;
        }
        if(!ready)return;
        if(organizerActivationMessage.Length>0){
            var message=Txt(organizerActivationMessage,13,true,organizerActivationSuccess?WorkspaceAccent:fg,true);
            if(inline){message.MaxLines=2;message.TextTrimming=TextTrimming.CharacterEllipsis;}
            AutomationProperties.SetAutomationId(message,"Ouzen.Organizer.ActivationResult");
            AutomationProperties.SetName(message,organizerActivationMessage);
            if(Guid.TryParse(organizerActivationSnapshot,out _)){
                var restore=Btn(L("Undo automatic arrangement","تراجع عن الترتيب التلقائي"),RestoreActivationLayout,false,"\uE7A7");
                AutomationProperties.SetAutomationId(restore,"Ouzen.Organizer.ActivationUndo");
                AutomationProperties.SetName(restore,L("Undo automatic arrangement","تراجع عن الترتيب التلقائي"));
                card.Children.Add(Pair(message,restore,8));
            }else card.Children.Add(message);
        }
        if(!inline){
            card.Children.Add(Hint(L("Manual file operations in a desktop fence affect actual files, just as in Explorer.",
                "إجراءات الملفات اليدوية داخل اللوحات تؤثر في الملفات الفعلية مثل مستكشف ويندوز.")));
            return;
        }
        // The toolbar's explicit Layout Studio route keeps all monitor
        // editor, templates, startup, warning and layout undo controls
        // reachable. Leave only lifecycle and activation result/undo above
        // the real native full-page settings, even at 135% text scaling.
        AddOrganizerInline(card);
    }
}
