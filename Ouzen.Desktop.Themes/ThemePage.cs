namespace Ouzen;

internal sealed partial class MainWindow
{
    static readonly (string name, string accent, string bg, string style, bool light)[] Palettes = [
    ("Ouzen Blue","#287EFF","#20242E","modern",false),("Pure Black","#6090DB","#000000","solid",false),("Windows Fluent","#0067C0","#E4EBF4","glass",true),
 ("Minimal White","#215F9F","#FFFFFF","minimal",true),("Graphite","#647788","#2C3036","classic",false),("Midnight","#4058AC","#151930","rounded",false),
 ("Ocean","#027EA0","#0A3345","glass",false),("Forest","#248660","#183D31","modern",false),("Sunset","#C74E31","#3E2230","rounded",false),
 ("Anime","#CE4D92","#271D3C","glass",false),("Gaming","#2969CE","#121722","outline",false),("AMOLED","#008871","#000000","minimal",false),
 ("Purple","#8453C9","#2E2042","rounded",false),("Nordic","#3F708A","#E6EDF1","classic",true),("Classic Windows","#1657AA","#D3D8DB","classic",true),
 (LimeTheme.Name,LimeTheme.Accent,LimeTheme.Background,"modern",false),("Ouzen Glass","#5CC8FF","#0E1117","glass",false)];
    static int DefaultThemeIndex => Array.FindIndex(Palettes,x=>x.name=="Ouzen Glass");
    int ThemeIndex(string name) { int i=Array.FindIndex(Palettes,x=>x.name==name);return i<0?DefaultThemeIndex:i; }
    string ThemeCaption(Obj theme)=>LimeTheme.IsGlassPreset(theme)?L("Ouzen Glass (Dark)","زجاج أوزن (داكن)"):LimeTheme.IsPreset(theme)?L("Ouzen Lime (Dark)","أوزن ليموني (داكن)"):theme.S("name");
    string CurrentInterfaceTheme()=>S.S("workspacePalette")==LimeTheme.GlassPalette&&S.S("appearance")==LimeTheme.Mode&&
        LimeTheme.FollowsPalette(LimeTheme.GlassPalette,S.S("accent",LimeTheme.FollowPalette))?LimeTheme.GlassName:
        S.S("workspacePalette")==LimeTheme.Palette&&S.S("appearance")==LimeTheme.Mode&&
        LimeTheme.FollowsPalette(LimeTheme.Palette,S.S("accent",LimeTheme.FollowPalette))?LimeTheme.Name:S.S("theme");
    static Obj BuiltInThemePreset(int i)
    {
        var x = Palettes[i];
        var value = new Obj { { "v", 1 }, { "name", x.name }, { "accent", x.accent }, { "bg", x.bg }, { "fg", x.name=="Ouzen Glass" ? "#F2F6FC" : x.name==LimeTheme.Name ? LimeTheme.Foreground : x.light ? "#152031" : "#F4F5F7" }, { "appearance", x.light ? "light" : "dark" }, { "style", x.style }, { "limit", i == 10 ? 15 : 60 } };
        return value;
    }
    int themeFilter;
    Obj? chosenTheme;
    async Task ImportTheme()
    {
        var file = (await Pick(false, ".ouzentheme")).FirstOrDefault();
        if (file == null)
            return;
        var result = await Task.Run(() => Packages.Read(file.Path, Path.Combine(Library.Root, "Themes")));
        if (result.S("file") != "")
        {
            var w = await ReadWall(result.S("file"));
            db.Add(w);
        }
        var name = result.S("name");
        if (db.Load("themes").ContainsKey(name) || Palettes.Any(p => p.name == name))
            name += " · " + Access.Id()[..6];
        if (name.Length > 100)
            name = name[..90] + Access.Id()[..6];
        result["name"] = name;
        db.Save("themes", name, result);
        themeFilter=0;
        chosenTheme = result;
        Draw();
    }
    async Task EditTheme(Obj template)
    {
        var t = template.Copy();
        var p = Stack();
        var name = Field(p, L("Name", "الاسم"), t.S("name") + " 2");
        foreach (var (id, label) in new[] { ("accent", L("Accent", "لون التمييز")), ("bg", L("Surface", "الخلفية")), ("fg", L("Text", "النص")) })
            SetText(p, label + "  #RRGGBB", t, id);
        Choice(p, L("Appearance", "المظهر"), t, "appearance", ["dark", "light", "system"], Ar ? ["داكن", "فاتح", "النظام"] : ["Dark", "Light", "System"]);
        Choice(p, L("Panel style", "نمط اللوحات"), t, "style", Styles);
        var walls = vm.Walls;
        if(File.Exists(t.S("file"))&&!walls.Any(w=>w.Path==t.S("file")))
            walls.Insert(0,new Wall(t.S("file"),template.S("name"),Wall.Kind(t.S("file")),"",t.S("file"),false,0,""));
        int i = walls.FindIndex(w => w.Path == t.S("file"));
        var choice = Select(p, L("Include wallpaper", "تضمين الخلفية"), walls.Select(w => w.Name).Prepend(L("None", "بدون")).ToArray(), i + 1);
        int[] limits = [15, 24, 30, 60];
        Select(p, "FPS", limits.Select(x => x.ToString()).ToArray(), Array.IndexOf(limits, t.I("limit", 60)), n => t["limit"] = limits[n]);
        if (!await Dialog(L("Theme editor", "محرر الثيم"), p, L("Save copy", "حفظ نسخة")))
            return;
        var value = name.Text.Trim();
        if (value.Length is < 1 or > 100 || Palettes.Any(x => x.name == value) || !new[] { "accent", "fg", "bg" }.All(k => ValidColor(t.S(k))))
            throw new InvalidDataException(L("Check the colors and choose a unique name.", "تحقق من الألوان واختر اسمًا مميزًا."));
        if (db.Load("themes").ContainsKey(value) && !await Confirm(L("Replace this local theme?", "استبدال هذا الثيم المحلي؟")))
            return;
        t["name"] = value;
        t.Remove("file");
        if (choice.SelectedIndex > 0)
            t["file"] = walls[choice.SelectedIndex - 1].Path;
        db.Save("themes", value, t);
        themeFilter=0;
        chosenTheme = t;
        Draw();
    }
    void Themes()
    {
        var saved = db.Load("themes");
        var current=CurrentInterfaceTheme();
        chosenTheme ??= current=="Ouzen Glass"&&S.S("workspacePalette")=="glass"
            ? BuiltInThemePreset(DefaultThemeIndex)
            : current==LimeTheme.Name&&S.S("workspacePalette")==LimeTheme.Palette
            ? BuiltInThemePreset(ThemeIndex(LimeTheme.Name))
            : saved.GetValueOrDefault(current)??BuiltInThemePreset(ThemeIndex(current));
        var t = chosenTheme;
        heading.Children.Add(Strip(Btn(L("New theme", "ثيم جديد"), () => EditTheme(BuiltInThemePreset(DefaultThemeIndex)), true, "\uE710"), Btn(L("Import", "استيراد"), ImportTheme), Btn(L("Default interface", "المظهر الافتراضي"), async () => { chosenTheme = BuiltInThemePreset(DefaultThemeIndex); await ApplyTheme(chosenTheme, true, false, false, false, false); })));
        heading.Children.Add(Btn(L("Create colors from wallpaper","إنشاء ألوان من الخلفية"),ThemeFromWallpaper,false,"\uE790"));
        string[] filters=Ar?["الكل","مدمجة","محفوظة","داكنة","فاتحة"]:["All","Built-in","Saved","Dark","Light"];
        heading.Children.Add(FilterBar(filters,themeFilter,i=>{themeFilter=i;Draw();}));
        var p = Inspect(ThemeCaption(t));
        bool hasFile = t.S("file") != "";
        if (hasFile)
        {
            var wall = vm.Walls.FirstOrDefault(x => x.Path == t.S("file"));
            var path=wall?.Cover??t.S("file");
            if(File.Exists(path)&&Wall.Kind(path)!="video")
                p.Children.Add(Round(Picture(path, (PanelWidth-38)*.54)));
        }
        var preview = new Border { Background = Brush(t.S("bg")), Padding = new Thickness(12), Child = Txt("Ouzen   "+DateTime.Now.ToString("HH:mm"), 16, true, t.S("fg")), CornerRadius = new(14), BorderThickness = new(2), BorderBrush = Brush(t.S("accent")) };
        p.Children.Add(preview);
        var stage=Act(L("Preview interface in personalization center","معاينة الواجهة في مركز التخصيص"),
            ()=>OpenAppearanceCenter(t),true,"\uE790");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(stage,"Ouzen.Theme.OpenAppearance");
        stage.HorizontalAlignment=HorizontalAlignment.Stretch;
        p.Children.Add(stage);
        p.Children.Add(Hint(L("Preview only the interface. Native widgets keep their customized appearance.","عاين الواجهة فقط؛ تبقى الويدجت بمظهرها المخصّص.")));
        var ui = Toggle(p, L("Interface", "الواجهة"), true);
        var widgets = Toggle(p, L("Also recolor existing widgets", "تلوين الويدجت الحالية أيضًا"), false);
        var dock = Toggle(p, L("Nexus Dock", "نيكسوس دوك"), true);
        var performance = Toggle(p, L("Frame limit", "سقف الإطارات"), false);
        var file = hasFile ? Toggle(p, L("Wallpaper", "الخلفية"), true) : null;
        ButtonFull(p, L("Apply selected parts", "تطبيق العناصر المحددة"), () => ApplyTheme(t, ui.IsOn, widgets.IsOn, dock.IsOn, performance.IsOn, file?.IsOn == true), true);
        ButtonFull(p, L("Edit / copy", "تعديل أو نسخ"), () => EditTheme(t));
        ButtonFull(p, L("Export .ouzentheme", "تصدير ‎.ouzentheme"), async () =>
        {
            var dest = await SaveAs("Ouzen-Theme", ".ouzentheme");
            if (dest == null)
                return;
            await Task.Run(() => Packages.Write(dest.Path, t));
            Warn(L("Theme exported.", "تم تصدير الثيم."), true);
        });
        if (saved.TryGetValue(t.S("name"),out var savedChoice)&&Node.DeepEquals(savedChoice,t)&&!LimeTheme.IsPreset(t)&&!LimeTheme.IsGlassPreset(t))
            ButtonFull(p, L("Remove local theme", "إزالة الثيم المحلي"), async () => { if (await Confirm(L("Remove theme?", "إزالة الثيم؟"))) { db.Exec("DELETE FROM saved WHERE kind='themes' AND name=$p0", t.S("name")); chosenTheme = null; Draw(); } });
        var cards = new List<UIElement>();
        int[] indices=[DefaultThemeIndex,15,0,1,2,5,8,9,10,3,6,7,4,11,12,13,14];
        var catalogue=indices.Select(i=>(item:BuiltInThemePreset(i),custom:false)).Concat(saved.Values.Select(v=>(item:v,custom:true)));
        foreach(var (item,custom) in catalogue)
        {
            var name=item.S("name");
            string caption=ThemeCaption(item);
            if(custom && Palettes.Any(p=>p.name==name))caption += L(" (saved)"," (محفوظ)");
            if(!(name+" "+caption).Contains(vm.Query,StringComparison.CurrentCultureIgnoreCase)||
                themeFilter==1&&custom||themeFilter==2&&!custom||themeFilter==3&&item.S("appearance")!="dark"||themeFilter==4&&item.S("appearance")!="light")continue;
            var tile=new Grid {Height=Math.Clamp(WidthAvailable*(WorkspaceDensity=="compact"?.18:.22),126,198),Background=Brush(item.S("bg")),CornerRadius=new(16)};
            var path=item.S("file");
            if(Wall.Kind(path)=="video")path=vm.Walls.FirstOrDefault(w=>w.Path==path)?.Cover??"";
            if(File.Exists(path))tile.Children.Add(Picture(path,tile.Height));
            else {
                var baseColor=item.S("bg");
                var visualAccent=item.S("accent");
                if(WorkspaceGradients && ValidColor(baseColor)&&ValidColor(visualAccent))
                {
                    // A calm native gradient preview, not a screenshot or
                    // an implied wallpaper asset.
                    tile.Background=WorkspaceVeil(Tint(baseColor,visualAccent,.20),baseColor);
                    var band=new Border{Height=38,Margin=new Thickness(0,0,0,36),
                        Background=WorkspaceVeil(Tint(baseColor,visualAccent,.14),Tint(baseColor,visualAccent,.52)),
                        CornerRadius=new(2,2,8,8),VerticalAlignment=VerticalAlignment.Bottom,IsHitTestVisible=false};
                    tile.Children.Add(band);
                }
                var demo=Stack(7);demo.Margin=new Thickness(18,15,18,52);
                var line=Row(6);
                foreach(string swatch in new[]{item.S("accent"),item.S("fg"),"#9EA6B8"})
                    line.Children.Add(new Border{Width=14,Height=14,CornerRadius=new(9),Background=Brush(swatch)});
                demo.Children.Add(line);
                demo.Children.Add(Txt("Ouzen",21,true,item.S("fg")));
                demo.Children.Add(new Border{Height=6,Width=72,CornerRadius=new(6),HorizontalAlignment=HorizontalAlignment.Left,Background=Brush(item.S("accent"))});
                tile.Children.Add(demo);
            }
            bool selected=Node.DeepEquals(item,t);
            if(selected)tile.Children.Add(CheckMark());
            var row=Pair(Txt(caption,15,true,fg),new Border{Background=Brush(item.S("accent")),Width=14,Height=14,CornerRadius=new(8)});
            row.FlowDirection=Reading;
            tile.Children.Add(new Border {Child=row,Background=WorkspaceSurfaceBrush(),Padding=new Thickness(12,9,12,10),CornerRadius=new(0,0,16,16),VerticalAlignment=VerticalAlignment.Bottom});
            cards.Add(Tile(caption,tile,()=>{chosenTheme=item;Draw();},selected,0));
        }
        if(cards.Count==0)items.Children.Add(Hint(L("No matching themes.","لا توجد ثيمات مطابقة.")));
        else items.Children.Add(Across(cards,WidthAvailable>=591?3:2,13));
    }
    async Task ApplyTheme(Obj t, bool ui, bool widget, bool dock, bool performance, bool wall)
    {
        var s = S.Copy();
        s["theme"] = t.S("name");
        if (ui)
        {
            s["appearance"] = t.S("appearance");
            s["accent"] = t.S("accent");
            s["workspacePalette"] = LimeTheme.IsGlassPreset(t)?"glass":LimeTheme.IsPreset(t)?LimeTheme.Palette:"theme";
            s["workspaceThemeBackground"] = t.S("bg");
            s["workspaceThemeForeground"] = t.S("fg");
        }
        if (widget)
            foreach (var v in s.A("widgets").OfType<Obj>())
                foreach (var key in new[] { "bg", "fg", "accent", "style" })
                    v[key] = t.S(key);
        if (dock && s["nexus"] is Obj nx)
            foreach (var d in nx.A("docks").OfType<Obj>())
                if (!d.B("lockTheme"))
                {
                    d["backgroundColor"] = t.S("bg");
                    d["accentColor"] = t.S("accent");
                    d["textColor"] = t.S("fg");
                }
        if (performance)
            s["limit"] = t.I("limit", 60);
        if (wall)
        {
            var path = t.S("file");
            if (!File.Exists(path))
                throw new FileNotFoundException(path);
            s["walls"] = new Obj { { "*", new Obj { { "path", path } } } };
        }
        await Save(s);
    }
}
