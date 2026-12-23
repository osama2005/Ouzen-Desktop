using System.Diagnostics;
using System.Text;

namespace Ouzen;

internal sealed partial class MainWindow
{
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
        Draw();
        for(int i=0;i<40;i++){
            await Task.Delay(300);
            await vm.Read();
            if(start&&vm.Organizer.B("ready")){
                await LoadOrganizerPanels();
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
            L("Real glass fences, live folders, tabs, automatic rules and saved layouts. The original standalone configuration is not touched.",
            "لوحات زجاجية حقيقية ومجلدات حية وتبويبات وقواعد تلقائية وتخطيطات محفوظة. لا تتغيّر إعدادات نسخة PecoFence المستقلة."));
        string stateLabel=!engine.B("available")?L("Engine unavailable","ملفات المحرك غير متوفرة"):
            engine.B("stopping")?L("Restoring desktop…","جارٍ استعادة سطح المكتب…"):
            ready?L("Organizer active","المنظّم يعمل"):
            active?L("Organizer starting…","جارٍ تشغيل المنظّم…"):
            engine.B("conflict")?L("Standalone PecoFence is open. Exit it first.","نسخة PecoFence المستقلة مفتوحة. أغلقها أولًا."):
            L("Organizer off","المنظّم متوقف");
        card.Children.Add(Txt(stateLabel,16,true));
        var toggle=Btn(active?L("Stop organizer","إيقاف المنظّم"):L("Enable organizer","تفعيل المنظّم"),()=>OrganizerLifecycle(!active),true,active?"\uE711":"\uE768");
        toggle.IsEnabled=active||engine.B("available")&&!engine.B("conflict")&&!vm.Safe;
        card.Children.Add(Strip(toggle,Btn(L("Refresh status","تحديث الحالة"),async()=>{
            await vm.Read();
            if(vm.Organizer.B("ready"))await LoadOrganizerPanels();
            else {organizerFences=new Arr();Draw();}
        })));
        Toggle(card,L("Start organizer when Ouzen starts","تشغيل المنظّم عند بدء أوزن"),S.B("organizerStartup"),v=>Run(async()=>{
            var draft=S.Copy();draft["organizerStartup"]=v;await Save(draft);
        }));
        if(!active){
            card.Children.Add(Hint(L("Previous Ouzen groups are available below. Enabling the organizer is optional.","مجموعات أوزن السابقة متاحة أدناه. تفعيل المنظّم اختياري.")));
            return;
        }
        if(!ready)return;
        var actions=Section(L("Create and manage panels","إنشاء اللوحات وإدارتها"),
            L("Advanced native settings and each fence's context menu expose all PecoFence options.","تعرض الإعدادات الأصلية المتقدمة وقائمة كل لوحة جميع خيارات PecoFence."));
        actions.Children.Add(Strip(
            Btn(L("New fence","لوحة جديدة"),async()=>{
                var name=await Prompt(L("Fence name","اسم اللوحة"));if(string.IsNullOrWhiteSpace(name))return;
                await OrganizerAction("fence","create","--title",name);
            },true,"\uE710"),
            Btn(L("Live folder","مجلد حي"),async()=>{
                if(await Folder() is {} f)await OrganizerAction("fence","create","--portal",f.Path);
            },false,"\uE8B7"),
            Btn(L("Smart fence","لوحة ذكية"),async()=>{
                var choices=new[]{"downloads","screenshots","large","psd","recent"};
                var form=Stack();
                var choice=Select(form,L("Saved search","بحث محفوظ"),Ar?["التنزيلات","لقطات الشاشة","ملفات كبيرة","تصاميم PSD","الملفات الحديثة"]:["Downloads","Screenshots","Large files","PSD designs","Recent files"],0);
                if(await Dialog(L("New smart fence","لوحة ذكية جديدة"),form,L("Create","إنشاء")))
                    await OrganizerAction("fence","create","--smart",choices[choice.SelectedIndex]);
            },false,"\uE721")));
        actions.Children.Add(Strip(
            Btn(L("Search / Peek","البحث والمعاينة"),async()=>{await OrganizerCli("peek","start");}),
            Btn(L("Full organizer settings","إعدادات المنظّم الكاملة"),async()=>{await OrganizerCli("settings","open-ui");},true,"\uE713"),
            Btn(L("Show Windows desktop","إظهار سطح مكتب ويندوز"),async()=>{await OrganizerCli("windows-desktop","start");}),
            Btn(L("Return to fences","الرجوع للوحات"),async()=>{await OrganizerCli("windows-desktop","end");})));
        var panel=Section(L("Active fences","اللوحات الحالية"));
        panel.Children.Add(Hint(L("Fold and expand use the organizer's native animated height and content transition. Windows reduced-motion preferences are respected.",
            "يستخدم الطي والتوسيع الحركة الأصلية السلسة لارتفاع اللوحة ومحتواها. تُحترم إعدادات تقليل الحركة في ويندوز.")));
        if(organizerFences.Count==0)panel.Children.Add(Hint(L("Refresh the list after opening the organizer.","حدّث القائمة بعد فتح المنظّم.")));
        foreach(var fence in organizerFences.OfType<Obj>().Where(f=>f.S("title").Contains(vm.Query,StringComparison.CurrentCultureIgnoreCase))){
            string id=fence.S("id"), title=fence.S("title");
            if(string.IsNullOrEmpty(id))continue;
            var buttons=Row(2);
            buttons.Children.Add(Btn(L("Options","الخيارات"),async()=>{await OrganizerCli("fence","open-options",id);}));
            buttons.Children.Add(Btn(L("Fit","ملاءمة"),()=>OrganizerAction("fence","fit",id)));
            buttons.Children.Add(Btn(L("Fold","طي"),()=>OrganizerAction("fence","roll",id)));
            buttons.Children.Add(Btn(L("Expand","توسيع"),()=>OrganizerAction("fence","unroll",id)));
            panel.Children.Add(Txt(title,15,true));
            panel.Children.Add(Strip(buttons));
        }
        var layouts=Section(L("Layout snapshots","لقطات التخطيط"),
            L("A snapshot saves fence layout, not file contents. Sorting rules, exclusions, tab merging, locks and presentation mode are in the full native settings and desktop menus.",
                "تحفظ اللقطة تخطيط اللوحات لا محتوى الملفات. قواعد الفرز والاستثناءات ودمج التبويبات والقفل ووضع العرض موجودة في الإعدادات الأصلية وقوائم سطح المكتب."));
        layouts.Children.Add(Strip(
            Btn(L("Save snapshot","حفظ لقطة"),async()=>{
                var name=await Prompt(L("Snapshot name","اسم اللقطة"));
                if(!string.IsNullOrWhiteSpace(name))await OrganizerAction("snapshot","save",name);
            }),
            Btn(L("Restore snapshot","استعادة لقطة"),async()=>{
                var snapshots=OrganizerArray(await OrganizerCli("snapshot","list")).OfType<Obj>().ToArray();
                if(snapshots.Length==0){Warn(L("No saved snapshots.","لا توجد لقطات محفوظة."));return;}
                var form=Stack();
                var selected=Select(form,L("Snapshot","اللقطة"),snapshots.Select(x=>x.S("name",x.S("id"))).ToArray(),0);
                if(await Dialog(L("Restore fence layout?","استعادة تخطيط اللوحات؟"),form,L("Restore","استعادة"))){
                    var id=snapshots[selected.SelectedIndex].S("id");
                    if(!string.IsNullOrEmpty(id))await OrganizerAction("snapshot","restore",id);
                }
            })));
        layouts.Children.Add(Hint(L("Manual file actions in a native fence (move, rename, delete) affect actual files, just as in Explorer.","إجراءات الملفات اليدوية في اللوحة الأصلية (النقل وإعادة التسمية والحذف) تؤثر في الملفات الفعلية مثل مستكشف ويندوز.")));
    }
}
