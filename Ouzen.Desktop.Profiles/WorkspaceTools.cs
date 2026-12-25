namespace Ouzen;

internal sealed partial class MainWindow
{
    void WorkspaceTools()
    {
        var p=Section(L("Temporary workspace", "مساحة عمل مؤقتة"));
        p.Children.Add(Hint(L("Hide Ouzen widgets and Nexus Dock temporarily without changing your settings. Windows icons, files, wallpaper and the PecoFence organizer are not hidden by this control. This is not screen-sharing privacy.",
            "أخفِ ويدجت أوزن ونيكسوس دوك مؤقتًا دون تغيير الإعدادات. لا يخفي هذا الخيار أيقونات ويندوز أو الملفات أو الخلفية أو لوحات PecoFence. ليس وضع خصوصية لمشاركة الشاشة.")));
        var active=Txt(L("Checking workspace…","جارٍ التحقق من مساحة العمل…"),14,true,null,true);
        p.Children.Add(active);
        async Task UpdateWorkspaceStatus(bool retry=false)
        {
            try
            {
                var status=await Pipe.Ask(new Obj{{"cmd",retry?"workspaceRetryKeys":"workspaceStatus"}});
                var clean=status.B("clean");
                var scheme=status.S("scheme");
                active.Text=(clean?L("Clean desktop enabled · restore anytime, also from tray", "سطح نظيف مفعّل · استعده في أي وقت حتى من رمز الساعة"):
                    L("Normal desktop", "سطح المكتب العادي"))+"\n"+
                    (scheme=="off"?L("Keyboard shortcuts off","اختصارات لوحة المفاتيح متوقفة"):
                    status.B("registered")?L("Keyboard shortcuts active","اختصارات لوحة المفاتيح فعّالة"):
                    L("Shortcuts unavailable: choose another combination or retry.","الاختصارات غير متاحة: اختر مجموعة أخرى أو أعد المحاولة."));
            }
            catch { active.Text=L("Workspace status unavailable; refresh to reconnect.","تعذّر التحقق من مساحة العمل؛ حدّث الصفحة لإعادة الاتصال."); }
        }
        async Task Clean(bool value)
        {
            await Pipe.Ask(new Obj{{"cmd","workspaceClean"},{"value",value}});
            await vm.Read();
            Draw();
        }
        p.Children.Add(Strip(Btn(L("Clean desktop", "سطح نظيف"),()=>Clean(true),true),
            Btn(L("Restore usual view","استعادة العرض العادي"),()=>Clean(false))));
        Line(p);
        string[] keys=["off","arrows","function"];
        var scheme=Select(p,L("Profile keyboard shortcuts (optional)","اختصارات تبديل الأوضاع (اختيارية)"),
            [L("Off","متوقفة"),"Ctrl + Alt + Shift + ← / →","Ctrl + Alt + Shift + F9 / F10"],
            Math.Max(0,Array.IndexOf(keys,S.S("workspaceHotkeys","off"))));
        p.Children.Add(Btn(L("Save shortcut choice","حفظ اختيار الاختصار"),async()=>{
            if(scheme.SelectedIndex<0)return;
            var option=keys[scheme.SelectedIndex];
            await vm.Read();
            var next=S.Copy();next["workspaceHotkeys"]=option;
            await Save(next);
        }));
        p.Children.Add(Btn(L("Retry unavailable shortcuts","إعادة محاولة الاختصارات"),()=>UpdateWorkspaceStatus(true)));
        p.Children.Add(Hint(L("Switch between the built-in and custom profiles. A shortcut selects a manual profile and pauses automatic rules; turn automatic switching back on in this page. No Windows key shortcuts or keyboard hooks are used.",
            "تنقّل بين الأوضاع المدمجة والمخصصة. اختيار وضع بالاختصار يوقف القواعد التلقائية؛ يمكنك إعادة تفعيلها من هذه الصفحة. لا نستبدل اختصارات مفتاح ويندوز ولا نراقب لوحة المفاتيح.")));
        _=UpdateWorkspaceStatus();

        var snapshots=Section(L("Named customization snapshots","نسخ تخصيصات مسمّاة"));
        snapshots.Children.Add(Hint(L("Stored privately on this PC. Includes profiles, widget content and local paths, not copies of your files. Login startup, updates, shortcut registration and the organizer profile remain unchanged. Clipboard widgets and Windows taskbar replacement require re-enabling after restore.",
            "تُحفظ محليًا على هذا الجهاز، وتشمل الأوضاع ومحتوى الويدجت ومسارات الملفات دون نسخ الملفات نفسها. تبقى إعدادات بدء ويندوز والتحديثات والاختصارات وملف المنظّم الحالية كما هي. تحتاج ويدجت الحافظة واستبدال شريط مهام ويندوز إلى تفعيلٍ جديد بعد الاستعادة.")));
        snapshots.Children.Add(Btn(L("Create named snapshot","إنشاء نسخة باسم"),async()=>{
            var name=await Prompt(L("Snapshot name","اسم النسخة"));
            if(name==null)return;
            if(!WorkspaceSnapshots.GoodName(name))throw new InvalidDataException(L("Choose a name of up to 80 characters.","اختر اسماً لا يتجاوز 80 حرفاً."));
            if(db.Load(WorkspaceSnapshots.Kind).Keys.Contains(name,StringComparer.OrdinalIgnoreCase))
                throw new InvalidDataException(L("That name already exists. Choose another.","الاسم موجود مسبقاً؛ اختر اسماً آخر."));
            await vm.Read();
            WorkspaceSnapshots.SaveNew(db,name,S);
            Draw(); Warn(L("Snapshot saved.","تم حفظ النسخة."),true);
        },true,"\uE74E"));
        foreach(var (name,row) in db.Load(WorkspaceSnapshots.Kind)){
            if(row["settings"] is not Obj data)continue;
            var caption=Stack(4);
            caption.Children.Add(Txt(name,14,true,null,true));
            if(DateTimeOffset.TryParse(row.S("created"),out var created))
                caption.Children.Add(Hint(created.ToLocalTime().ToString("g")));
            var controls=Row(8);
            controls.Children.Add(Btn(L("Preview / restore","معاينة واستعادة"),async()=>{
                int Count(string key)=>data[key] switch{Arr a=>a.Count,Obj o=>o.Count,_=>0};
                var detail=Stack(8);
                detail.Children.Add(Txt(name,18,true,null,true));
                int nexusCount=data["nexus"] is Obj nx?nx.A("docks").Count:0;
                detail.Children.Add(Hint($"{L("Theme","الثيم")}: {data.S("theme","—")}\n{L("Profile","الوضع")}: {data.S("profile","—")}\n"+
                    $"{Count("widgets")} {L("widgets","ويدجت")} · {nexusCount} {L("Nexus docks","أشرطة نيكسوس")}\n"+
                    $"{Count("walls")} {L("wallpaper entries","خلفيات")} · {Count("rules")} {L("rules","قواعد")}"));
                detail.Children.Add(Hint(L("Replace customization settings with this snapshot? A private copy of the current customization is saved first. This does not move or delete any files.",
                    "استبدال التخصيصات بهذه النسخة؟ تُحفظ نسخة خاصة من التخصيص الحالي قبل الاستعادة. لا يُنقل أي ملف ولا يُحذف.")));
                if(!await Dialog(L("Preview snapshot","معاينة النسخة"),detail,L("Restore customization","استعادة التخصيص")))return;
                await vm.Read();
                var next=WorkspaceSnapshots.Merge(S,data);
                // Fail before changing settings if safety backup cannot be written.
                WorkspaceSnapshots.SaveNew(db,(Ar?"قبل الاستعادة ":"Before restore ")+DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss")+" · "+Access.Id()[..6],S);
                await Save(next);
                Warn(L("Snapshot restored. The prior customization was saved.","تمت الاستعادة وحُفظت نسخة من التخصيص السابق."),true);
            }));
            controls.Children.Add(IconBtn("\uE74D",L("Delete snapshot","حذف النسخة"),()=>Run(async()=>{
                if(!await Confirm(L("Delete this saved snapshot only? No files or current settings will be removed.","حذف النسخة المحفوظة فقط؟ لن تُحذف ملفات أو إعدادات حالية.")))return;
                db.Exec("DELETE FROM saved WHERE kind=$p0 AND name=$p1",WorkspaceSnapshots.Kind,name);Draw();
            })));
            snapshots.Children.Add(Pair(caption,controls));
        }
    }
}
