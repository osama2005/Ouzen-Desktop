namespace Ouzen;

internal sealed partial class MainWindow
{
    static readonly string[] Basics = ["desktop", "gaming", "work", "night", "anime", "minimal", "battery"];
    (string[] ids, string[] labels) ProfileList()
    {
        var custom = S.A("custom").OfType<Obj>().Select(c => c.S("name")).ToArray();
        string[] labels = Ar ? ["سطح المكتب", "الألعاب", "العمل", "الليل", "أنمي", "البسيط", "توفير البطارية"] : ["Desktop", "Gaming", "Work", "Night", "Anime", "Minimal", "Battery saver"];
        return ([.. Basics, .. custom], [.. labels, .. custom]);
    }
    string ProfileName(string id)
    {
        var (ids, names) = ProfileList();
        int i = Array.IndexOf(ids, id);
        return i < 0 ? id : names[i];
    }
    void QuickProfile(StackPanel p)
    {
        var (ids, names) = ProfileList();
        var select = Select(p, L("Manual profile", "الوضع اليدوي"), names, Array.IndexOf(ids, S.S("profile", "desktop")), i => Run(async () =>
        {
            S["profile"] = ids[i];
            S["automatic"] = false;
            await Save();
        }));
        Toggle(p, L("Enable automatic switching", "تفعيل التبديل التلقائي"), S.B("automatic", true), v => Run(async () => { S["automatic"] = v; await Save(); }));
    }
    void Profiles()
    {
        var profiles = ProfileList();
        async Task Choose(string id)
        {
            var state=S.Copy();state["profile"]=id;state["automatic"]=false;await Save(state);
        }
        // Keep active (engine-provided) separate from manually saved choice.
        var status=Stack(9);
        status.Children.Add(SectionHeader(L("Current profile","الوضع الحالي"),"\uE945"));
        var current=Live("profile",25,true);
        current.Text=ProfileName(vm.Active);
        status.Children.Add(current);
        status.Children.Add(Hint(S.B("automatic",true)?L("Automatic switching follows your enabled rules.","التبديل التلقائي يتبع القواعد المفعّلة."):
            L("Manual selection · automatic rules paused.","اختيار يدوي · القواعد التلقائية متوقفة.")));
        Line(status);
        Toggle(status,L("Enable automatic switching","تفعيل التبديل التلقائي"),S.B("automatic",true),v=>Run(async()=>{S["automatic"]=v;await Save();}));
        status.Children.Add(Hint(L("Choosing a profile pauses automatic rules. Larger priorities win. The first matching rule breaks a tie.","اختيار وضع يدوي يوقف القواعد. الرقم الأكبر له الأولوية، وعند التعادل تُطبّق أول قاعدة مطابقة.")));
        items.Children.Add(Box(status,16));
        items.Children.Add(Txt(L("Profiles","الأوضاع"),17,true,fg,true));
        var tiles=new List<UIElement>();
        string[] icons=["\uE7F4","\uE7FC","\uE821","\uE708","\uE734","\uE81E","\uE850"];
        string[] notes=Ar?["الوضع الرئيسي","أداء أفضل للألعاب","تركيز وتنظيم","ألوان ليلية","مظهر أنمي","سطح مكتب بسيط","استهلاك أقل"]:
            ["Default mode","Focus on games","Productivity","Night colors","Anime setup","Simple desktop","Save energy"];
        for(int i=0;i<profiles.ids.Length;i++)
        {
            string id=profiles.ids[i],name=profiles.labels[i];
            var col=Stack(8);
            var icon=new Grid{Height=44};
            bool active=vm.Active==id;
            var badge=SectionIcon(i<7?icons[i]:"\uE77B",42,active?WorkspaceAccent:fg);
            icon.Children.Add(badge);
            Border? mark=active?CheckMark():null;
            if(mark is not null)icon.Children.Add(mark);
            col.Children.Add(icon);
            var nameLabel=Txt(name,16,true,fg,true);
            nameLabel.TextAlignment=TextAlignment.Center;
            col.Children.Add(nameLabel);
            var note=Hint(i<7?notes[i]:L("Custom profile","وضع مخصّص"));
            note.TextAlignment=TextAlignment.Center;
            col.Children.Add(note);
            var tile=Tile(name,col,()=>Run(()=>Choose(id)),active,14);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetItemStatus(tile,active?L("Active","نشط"):"");
            liveDraw.Add(_=>{
                bool now=vm.Active==id;
                if(now==active)return;
                active=now;
                if(mark is not null){icon.Children.Remove(mark);mark=null;}
                if(now){mark=CheckMark();icon.Children.Add(mark);}
                if(badge.Child is FontIcon glyph)glyph.Foreground=Brush(IconInk(elevated,now?WorkspaceAccent:fg));
                tile.Background=now?Brush(elevated):WorkspaceSurfaceBrush();
                tile.BorderBrush=Brush(now?WorkspaceAccent:border);tile.BorderThickness=new(now?2:1);
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetItemStatus(tile,now?L("Active","نشط"):"");
            });
            tiles.Add(tile);
        }
        var add=Stack(8);
        add.VerticalAlignment=VerticalAlignment.Center;
        add.Children.Add(SectionIcon("\uE710",42));
        var newLabel=Txt(L("Create profile","إنشاء وضع"),15,true,fg,true);
        newLabel.TextAlignment=TextAlignment.Center;add.Children.Add(newLabel);
        tiles.Add(Tile(L("New profile","وضع جديد"),add,()=>Run(CreateProfile)));
        items.Children.Add(Across(tiles,SectionColumns(WidthAvailable,150,4),12));
        WorkspaceTools();
        WindowLayoutsSection();
        AppearanceScheduleCard();
        var q = Section(L("Automatic rules", "القواعد التلقائية"));
        string[] ids = ["game", "fullscreen", "app", "time", "battery", "ac", "low", "lock", "wake"];
        string[] names = Ar ? ["لعبة Direct3D", "ملء الشاشة", "برنامج قيد التشغيل", "وقت محدد", "على البطارية", "الشاحن موصول", "بطارية منخفضة", "قفل الجهاز", "أول دقيقة بعد الاستئناف"] : ["Direct3D game", "Full screen", "Running app", "Time range", "On battery", "Plugged in", "Low battery", "Locked", "First minute after resume"];
        async Task Edit(Obj? old)
        {
            var v = old?.Copy() ?? new Obj { { "trigger", "fullscreen" }, { "profile", "gaming" }, { "priority", 50 } };
            var form = Stack();
            var extra = Stack();
            form.Children.Add(extra);
            void Fields()
            {
                extra.Children.Clear();
                switch (v.S("trigger"))
                {
                    case "app":
                        SetText(extra, L("Executable name, e.g. notepad.exe", "اسم التطبيق مثل notepad.exe"), v, "app");
                        break;
                    case "low":
                        Num(extra, L("Battery at or below %", "البطارية أقل من أو تساوي %"), v, "threshold", 20, 1, 100);
                        break;
                    case "time":
                        foreach (var (k, label, def) in new[] { ("start", L("Start", "من"), 1320), ("end", L("End", "حتى"), 420) })
                        {
                            var picker = new TimePicker { Header = label, Time = TimeSpan.FromMinutes(v.I(k, def)), ClockIdentifier = "24HourClock" };
                            picker.TimeChanged += (_, e) => v[k] = (int)e.NewTime.TotalMinutes;
                            extra.Children.Add(picker);
                        }
                        break;
                }
            }
            var select = Select(form, L("When", "الشرط"), names, Array.IndexOf(ids, v.S("trigger")), i => { v["trigger"] = ids[i]; Fields(); });
            form.Children.Remove(extra);
            form.Children.Add(extra);
            Fields();
            Choice(form, L("Activate", "تفعيل"), v, "profile", profiles.ids, profiles.labels, "gaming");
            Num(form, L("Priority", "الأولوية"), v, "priority", 50, 0, 999);
            Bool(form, L("Enabled", "مفعّلة"), v, "enabled", true);
            if (!await Dialog(L("Profile rule", "قاعدة الوضع"), form, L("Save", "حفظ")))
                return;
            if (v.S("trigger") == "app" && !v.S("app").EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("App.exe");
            var list = S.A("rules");
            if (old == null)
                list.Add(v);
            else
                list[list.IndexOf(old)] = v;
            S["automatic"] = true;
            await Save();
        }
        string[] suggested=["game","battery","time"];
        foreach(var trigger in suggested)
        {
            var rule=S.A("rules").OfType<Obj>().FirstOrDefault(r=>r.S("trigger")==trigger);
            if(rule!=null)continue;
            var label=trigger=="game"?L("Gaming mode during games","وضع الألعاب عند تشغيل لعبة"):
                trigger=="battery"?L("Battery saver when unplugged","توفير الطاقة عند فصل الشاحن"):L("Night mode · 22:00 – 07:00","الوضع الليلي من 22:00 حتى 07:00");
            Toggle(q,label,false,v=>Run(async()=>{
                if(!v)return;
                var option=new Obj {{"trigger",trigger},{"profile",trigger=="game"?"gaming":trigger=="battery"?"battery":"night"},
                    {"enabled",true},{"priority",trigger=="game"?90:trigger=="battery"?60:30}};
                if(trigger=="time"){option["start"]=1320;option["end"]=420;}
                S.A("rules").Add(option);S["automatic"]=true;await Save();
            }));
        }
        q.Children.Add(Btn(L("Add rule", "إضافة قاعدة"), () => Edit(null), true, "\uE710"));
        if(S.A("rules").Count==0)
            q.Children.Add(Hint(L("No rules saved yet. Enable a preset above or add your own.","لا توجد قواعد محفوظة بعد. فعّل اقتراحًا أعلاه أو أضف قاعدة خاصة بك.")));
        int ruleIndex=0;
        foreach (var r in S.A("rules").OfType<Obj>().OrderByDescending(x => x.I("priority")))
        {
            string ruleTitle=names[Math.Max(0,Array.IndexOf(ids,r.S("trigger")))]+ " → "+ProfileName(r.S("profile"));
            string priority=L("Priority ","الأولوية ")+r.I("priority");
            var controls = Row();
            var enabled=new ToggleSwitch { IsOn=r.B("enabled",true),MinWidth=0,Width=48,OnContent="",OffContent="" };
            // Meaningful accessibility label and unique rendered identity for
            // the real switch, independent of visual two-line/wrapped layout.
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(enabled,"Ouzen.Rules.Toggle."+ruleIndex++);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(enabled,L("Enable rule","تفعيل قاعدة")+" · "+ruleTitle+" · "+priority);
            enabled.Toggled+=(_,_)=>Run(async()=>{r["enabled"]=enabled.IsOn;await Save();});
            controls.Children.Add(enabled);
            controls.Children.Add(Btn(L("Edit", "تحرير"), () => Edit(r)));
            controls.Children.Add(IconBtn("\uE74D", L("Remove", "حذف"), () => Run(async () => { S.A("rules").Remove(r); await Save(); })));
            var label=Stack(3);
            label.Children.Add(Txt(ruleTitle,
                14,true,r.B("enabled",true)?fg:muted,true));
            label.Children.Add(Hint(priority));
            var row=Stack(7);
            if(WidthAvailable>=560*zoom)row.Children.Add(Pair(label,controls));
            else {row.Children.Add(label);row.Children.Add(controls);}
            q.Children.Add(new Border{Child=row,Padding=new(10),Background=Brush(elevated),
                BorderBrush=Brush(border),BorderThickness=new(1),CornerRadius=new(WorkspaceTileRadius*.75)});
        }
        async Task CreateProfile()
        {
            var form = Stack();
            var n = Field(form, L("Name", "الاسم"));
            var b = Select(form, L("Based on", "مبني على"), profiles.labels[..7], 0);
            var walls = vm.Walls;
            var w = Select(form, L("Wallpaper override", "خلفية مخصصة"), walls.Select(w => w.Name).Prepend(L("Keep current", "الإبقاء على الحالية")).ToArray(), 0);
            if (await Dialog(L("Custom profile", "وضع مخصص"), form, L("Create", "إنشاء")))
            {
                var name = n.Text.Trim();
                if (name.Length == 0 || profiles.ids.Contains(name, StringComparer.OrdinalIgnoreCase))
                    throw new IOException(L("Choose a unique name.", "اختر اسمًا مختلفًا."));
                var v = new Obj { { "name", name }, { "base", Basics[b.SelectedIndex] } };
                if (w.SelectedIndex > 0)
                    v["wall"] = walls[w.SelectedIndex - 1].Path;
                S.A("custom").Add(v);
                await Save();
            }
        }
        if(S.A("custom").Count==0)return;
        var c=Section(L("Custom profiles","أوضاع مخصصة"));
        foreach (var profile in S.A("custom").OfType<Obj>())
            c.Children.Add(Pair(Txt(profile.S("name") + " · " + ProfileName(profile.S("base"))), Btn(L("Remove", "إزالة"), async () =>
            {
                if (!await Confirm(L("Remove the profile and its rules?", "إزالة الوضع وقواعده؟")))
                    return;
                S.A("custom").Remove(profile);
                string name = profile.S("name");
                if (S.S("profile") == name)
                    S["profile"] = "desktop";
                foreach (var rule in S.A("rules").OfType<Obj>().Where(x => x.S("profile") == name).ToArray())
                    S.A("rules").Remove(rule);
                foreach (var kind in new[] { "groups", "docks", "widgets" })
                    foreach (var x in S.A(kind).OfType<Obj>())
                        if (x.S("profile") == name)
                            x["profile"] = "";
                await Save();
            })));
    }
}
