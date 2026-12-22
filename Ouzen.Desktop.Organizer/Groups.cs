namespace Ouzen;

internal sealed partial class MainWindow
{
    async Task AddLinks(IEnumerable<string> entries)
    {
        var active = CurrentPanel() ?? S.A(Kind).OfType<Obj>().FirstOrDefault();
        if (active == null)
            throw new InvalidOperationException(L("Create a dock or group first.", "أنشئ شريطًا أو مجموعة أولًا."));
        int i = S.A(Kind).IndexOf(active);
        await Mutate(arr =>
        {
            var links = arr[i]!.AsObject().A("items");
            foreach (var e in entries.Where(s => !string.IsNullOrWhiteSpace(s) && !s.StartsWith(@"\\")))
                if (!links.Any(x => string.Equals(x?.ToString(), e, StringComparison.OrdinalIgnoreCase)))
                    links.Add(e);
        });
    }
    void Links(Obj active, bool dock)
    {
        int i = S.A(Kind).IndexOf(active);
        var list = active.A("items");
        var p = Section(active.S("name"));
        var buttons = new List<UIElement>{
   Btn(L("Files","ملفات"),async()=>await AddLinks((await Pick(true)).Select(x=>x.Path)),true,"\uE710"),
   Btn(L("Folder","مجلد"),async()=>{if(await Folder() is {} f)await AddLinks(new[] { f.Path });}),
   Btn(L("Website","موقع"),async()=>{var u=await Prompt("https://");if(u==null)return;if(!Uri.TryCreate(u,UriKind.Absolute,out var uri)||uri.Scheme is not ("http" or "https"))throw new InvalidDataException("HTTPS / HTTP");await AddLinks(new[] { uri.AbsoluteUri });}),
   Btn(L("Store app","تطبيق المتجر"),async()=>{
    var packages=await Task.Run(()=>{
     var list=new SortedDictionary<string,string>();var manager=new Windows.Management.Deployment.PackageManager();
     foreach(var package in manager.FindPackagesForUser(""))try{foreach(var entry in package.GetAppListEntries())list[entry.DisplayInfo.DisplayName]=entry.AppUserModelId;}catch{}
     return list;
    });
    if(packages.Count==0)throw new Exception(L("No Store apps are accessible.","لم تتوفر تطبيقات المتجر."));
    var form=Stack();var select=Select(form,"",packages.Keys.ToArray(),0);if(await Dialog(L("Store apps","تطبيقات المتجر"),form,L("Add","إضافة")))await AddLinks(new[] { @"shell:AppsFolder\"+packages.Values.ElementAt(select.SelectedIndex) });
   }),
   Btn(L("Sort A–Z","ترتيب"),()=>Mutate(arr=>{var a=arr[i]!.AsObject().A("items");var values=a.Select(x=>x!.ToString()).OrderBy(x=>Path.GetFileName(x)).ToArray();a.Clear();foreach(var v in values)a.Add(v);}))};
        if (!dock)
            buttons.Add(Btn(L("Smart selection", "تحديد ذكي"), SmartGroup));
        p.Children.Add(Strip(buttons.ToArray()));
        for (int j = 0; j < list.Count; j++)
        {
            int k = j;
            var path = list[j]!.ToString();
            if (!path.Contains(vm.Query, StringComparison.CurrentCultureIgnoreCase))
                continue;
            var actions = Row(2);
            Task Move(int dest) => Mutate(arr => { var a = arr[i]!["items"]!.AsArray(); a.RemoveAt(k); if (dest >= 0) a.Insert(dest, path); });
            if (k > 0)
                actions.Children.Add(IconBtn("\uE74A", L("Up", "أعلى"), () => Run(() => Move(k - 1))));
            if (k + 1 < list.Count)
                actions.Children.Add(IconBtn("\uE74B", L("Down", "أسفل"), () => Run(() => Move(k + 1))));
            actions.Children.Add(IconBtn("\uE711", L("Unpin", "إزالة الاختصار"), () => Run(() => Move(-1))));
            var label = Txt(path.StartsWith("http") ? path : Path.GetFileName(path), 13);
            Tip(label, path);
            p.Children.Add(Pair(label, actions));
        }
    }
    async Task SmartGroup()
    {
        var form = Stack();
        var rule = Select(form, L("Match desktop files by", "تصنيف ملفات سطح المكتب حسب"), Ar ? ["الامتداد", "الاسم", "المجلدات", "الصور", "المستندات", "الحجم الأدنى MB", "أيام منذ التعديل", "أيام منذ الإنشاء"] : ["Extension", "Name contains", "Folders", "Pictures", "Documents", "Minimum MB", "Modified in days", "Created in days"], 0);
        var text = Field(form, L("Extension, name, days or MB", "الامتداد أو الاسم أو الأيام أو الحجم"), ".lnk");
        if (!await Dialog(L("Preview matches", "معاينة النتائج"), form, L("Find", "بحث")))
            return;
        string key = text.Text.Trim();
        int.TryParse(key, out int n);
        int which = rule.SelectedIndex;
        var found = await Task.Run(() => new DirectoryInfo(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)).EnumerateFileSystemInfos().Where(f => (f.Attributes & (System.IO.FileAttributes.Hidden | System.IO.FileAttributes.System)) == 0 && (which switch
        {
            0 => f.Extension.Equals("." + key.TrimStart('.'), StringComparison.OrdinalIgnoreCase),
            1 => f.Name.Contains(key, StringComparison.CurrentCultureIgnoreCase),
            2 => f is DirectoryInfo,
            3 => Wall.Kind(f.Name) == "image",
            4 => new[] { ".pdf", ".doc", ".docx", ".txt", ".xlsx", ".pptx" }.Contains(f.Extension.ToLowerInvariant()),
            5 => f is FileInfo fi && fi.Length >= n * 1048576L,
            6 => (DateTime.Now - f.LastWriteTime).TotalDays <= n,
            _ => (DateTime.Now - f.CreationTime).TotalDays <= n
        })).Select(f => f.FullName).ToList());
        if (found.Count == 0)
        {
            Warn(L("No matching files.", "لا توجد ملفات مطابقة."));
            return;
        }
        if (await Confirm(L($"Add {found.Count} virtual shortcuts?\n", $"إضافة {found.Count} اختصارات افتراضية؟\n") + string.Join('\n', found.Take(15).Select(x => Path.GetFileName(x)))))
            await AddLinks(found);
    }
    void Layouts()
    {
        var p = Section(L("Windows icon layouts", "تخطيطات أيقونات ويندوز"), L("Turn off automatic arrangement in Explorer before restoring positions.", "أوقف الترتيب التلقائي للأيقونات قبل استعادة المواقع."));
        p.Children.Add(Strip(Btn(L("Save layout", "حفظ التخطيط"), async () => { var name = await Prompt(L("Name", "الاسم")); if (name == null) return; var v = await Pipe.Ask(new() { { "cmd", "snapshot" } }); db.Save("layouts", name, v.O("positions")); Draw(); }), Btn(L("Undo last restore", "تراجع عن الاستعادة"), () => Command("undoLayout"))));
        foreach (var pair in db.Load("layouts"))
            p.Children.Add(Pair(Txt(pair.Key), Btn(L("Restore", "استعادة"), async () => { if (await Confirm(L("Apply this layout?", "تطبيق التخطيط؟"))) await Pipe.Ask(new() { { "cmd", "arrange" }, { "positions", pair.Value.Copy() } }); })));
    }
}
