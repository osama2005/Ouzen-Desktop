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
        var p = Section(L("Active · ", "النشط · ") + ProfileName(vm.Active), L("Manual selection suspends rules. A higher number wins. The first matching rule wins a tie.", "الاختيار اليدوي يوقف القواعد. الرقم الأكبر له الأولوية، وعند التعادل تُطبّق أول قاعدة مطابقة."));
        QuickProfile(p);
        p.Children.Add(Hint(L("Gaming releases live backgrounds and hides desktop panels. Battery saver slows sampling and stops video. Work adds a calendar. Minimal shows a clock. Assign widgets and docks to a profile in their properties.", "وضع الألعاب يحرّر الخلفيات الحية ويخفي اللوحات. التوفير يوقف الفيديو ويقلل التحديث. العمل يضيف تقويمًا، والبسيط يعرض ساعة. خصّص الويدجت والأشرطة لكل وضع من خصائصها.")));
        var profiles = ProfileList();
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
        q.Children.Add(Btn(L("Add rule", "إضافة قاعدة"), () => Edit(null), true, "\uE710"));
        foreach (var r in S.A("rules").OfType<Obj>().OrderByDescending(x => x.I("priority")))
        {
            var controls = Row();
            controls.Children.Add(Btn(L("Edit", "تحرير"), () => Edit(r)));
            controls.Children.Add(IconBtn("\uE74D", L("Remove", "حذف"), () => Run(async () => { S.A("rules").Remove(r); await Save(); })));
            q.Children.Add(Pair(Txt($"{r.I("priority")}   ·   {names[Math.Max(0, Array.IndexOf(ids, r.S("trigger")))]}   →   {ProfileName(r.S("profile"))}", 14, false, r.B("enabled", true) ? fg : muted), controls));
        }
        var c = Section(L("Custom profiles", "أوضاع مخصصة"));
        c.Children.Add(Btn(L("New profile", "وضع جديد"), async () =>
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
        }, false, "\uE710"));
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
