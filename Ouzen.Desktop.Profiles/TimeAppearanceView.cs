using Windows.Graphics.Imaging;
namespace Ouzen;

internal sealed partial class MainWindow
{
    DispatcherTimer? timeAppearanceClock;
    string lastScheduledPhase="";
    Obj? timedAppearanceStyle;
    void RefreshTimedAppearanceStyle()
    {
        var now=DateTime.Now;
        var effective=TimeAppearanceLogic.Effective(S,now.Hour*60+now.Minute,vm.Safe);
        timedAppearanceStyle=ReferenceEquals(effective,S)?null:effective;
    }
    void SyncAppearanceClock()
    {
        bool enabled=S[TimeAppearanceLogic.Key] is Obj schedule&&schedule.B("enabled");
        lastScheduledPhase=TimeAppearanceLogic.Phase(S,DateTime.Now.Hour*60+DateTime.Now.Minute,vm.Safe);
        if(!enabled){timeAppearanceClock?.Stop();return;}
        if(timeAppearanceClock==null)
        {
            timeAppearanceClock=new DispatcherTimer{Interval=TimeSpan.FromSeconds(15)};
            timeAppearanceClock.Tick+=async (_,_) =>
            {
                if(closed||!ready||busy||modal||rendering||refreshing||!(vm.Page is "home" or "monitor"||vm.Page=="walls"&&!wallDetail))return;
                try
                {
                    // Only a local engine read; no network. Avoid replacing
                    // unsaved edit forms on an automatic boundary.
                    var reply=await Pipe.Ask(new Obj{{"cmd","get"}});
                    if(closed||busy||modal||rendering||!(vm.Page is "home" or "monitor"||vm.Page=="walls"&&!wallDetail))return;
                    vm.Accept(reply);
                    string phase=TimeAppearanceLogic.Phase(S,DateTime.Now.Hour*60+DateTime.Now.Minute,vm.Safe);
                    if(phase!=lastScheduledPhase&&(vm.Page is "home" or "monitor"||vm.Page=="walls"&&!wallDetail))
                    {lastScheduledPhase=phase;Draw();}
                }
                catch(Exception){ /* Native scheduling remains active; manual refresh can recover UI. */ }
            };
            Closed+=(_,_)=>timeAppearanceClock.Stop();
        }
        if(!timeAppearanceClock.IsEnabled)timeAppearanceClock.Start();
    }
    void AppearanceScheduleCard()
    {
        var p=Section(L("Time-based wallpaper and app theme","جدولة الخلفية وثيم التطبيق حسب الوقت"),
            L("Choose the day and night appearance explicitly. Smart Modes must be enabled. A custom profile wallpaper wins; scheduled colors affect only the app interface, not widgets, dock or groups.","اختر مظهر النهار والليل بنفسك. يلزم تفعيل الأوضاع الذكية. تتقدّم خلفية الوضع المخصص؛ ألوان الجدولة تغيّر واجهة التطبيق فقط، ولا تغيّر الويدجت أو الشريط أو المجموعات."));
        string phase=TimeAppearanceLogic.Phase(S,DateTime.Now.Hour*60+DateTime.Now.Minute,vm.Safe);
        p.Children.Add(Hint(phase.Length==0?L("Inactive. Manual preferences remain saved.","غير مفعّلة. تبقى التفضيلات اليدوية محفوظة."):
            phase=="night"?L("Night schedule active","جدولة الليل مفعّلة"):L("Day schedule active","جدولة النهار مفعّلة")));
        p.Children.Add(Hint(L("Appearance editors keep unsaved edits until you leave; the next redraw adopts the scheduled colors.","يبقى التعديل غير المحفوظ في محرّر المظهر حتى مغادرته؛ تُعتمد ألوان الجدولة عند إعادة الرسم التالية.")));
        var button=Btn(L("Configure day / night schedule","ضبط جدول النهار والليل"),EditAppearanceSchedule,true,"\uE823");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(button,"Ouzen.Schedule.Configure");
        p.Children.Add(button);
    }
    async Task EditAppearanceSchedule()
    {
        var source=(S[TimeAppearanceLogic.Key] as Obj)?.Copy()??new Obj();
        var form=Stack(12);
        var enabled=Toggle(form,L("Enable this schedule","تفعيل هذا الجدول"),source.B("enabled"));
        form.Children.Add(Hint(L("During the night interval the night choices apply; all other hours use day. Choose different start and end times. Leave a choice empty to retain the normal wallpaper or theme.","خلال فترة الليل تُستخدم اختيارات الليل، وفي باقي الساعات اختيارات النهار. اختر وقتي بداية ونهاية مختلفين. اترك الاختيار فارغًا للإبقاء على الخلفية أو الثيم العادي.")));
        var start=new TimePicker{Header=L("Night starts (local time)","بداية الليل (بتوقيت الجهاز)"),ClockIdentifier="24HourClock",Time=TimeSpan.FromMinutes(Math.Clamp(source.I("start",1140),0,1439))};
        var end=new TimePicker{Header=L("Night ends (local time)","نهاية الليل (بتوقيت الجهاز)"),ClockIdentifier="24HourClock",Time=TimeSpan.FromMinutes(Math.Clamp(source.I("end",420),0,1439))};
        form.Children.Add(start);form.Children.Add(end);
        var walls=vm.Walls.Where(w=>w.Type=="image").Take(512).Where(w=>TimeAppearanceLogic.LocalStill(w.Path)).ToList();
        var themes=Enumerable.Range(0,Palettes.Length).Select(BuiltInThemePreset).Concat(db.Load("themes").Values)
            .Select(TimeAppearanceLogic.ThemeSnapshot).OfType<Obj>().ToList();
        var choices=new Dictionary<string,(ComboBox Wall,ComboBox Theme,List<Wall> Walls,List<Obj> Themes)>();
        foreach(string phase in new[]{"day","night"})
        {
            var slot=source[phase] as Obj??new Obj();
            form.Children.Add(Txt(phase=="day"?L("Day appearance","مظهر النهار"):L("Night appearance","مظهر الليل"),17,true));
            var localWalls=walls.ToList();
            string prior=slot.S("wallpaper");
            if(prior.Length!=0&&!localWalls.Any(w=>w.Path==prior))localWalls.Add(new Wall(prior,L("Previous wallpaper (unavailable)","الخلفية السابقة (غير متاحة)"),"image","","",false,0,""));
            var localThemes=themes.Select(t=>t.Copy()).ToList();
            if(TimeAppearanceLogic.ThemeSnapshot(slot["theme"] as Obj) is Obj old&&!localThemes.Any(t=>Node.DeepEquals(t,old)))localThemes.Add(old);
            var wall=Select(form,L("Wallpaper from local library","خلفية من المكتبة المحلية"),localWalls.Select(w=>w.Name).Prepend(L("Keep normal wallpaper","الإبقاء على الخلفية العادية")).ToArray(),localWalls.FindIndex(w=>w.Path==prior)+1);
            var theme=Select(form,L("Named app theme","ثيم واجهة التطبيق"),localThemes.Select(t=>t.S("name")).Prepend(L("Keep manual theme","الإبقاء على الثيم اليدوي")).ToArray(),localThemes.FindIndex(t=>Node.DeepEquals(t,slot["theme"]))+1);
            choices[phase]=(wall,theme,localWalls,localThemes);
        }
        if(!S.B("automatic",true))form.Children.Add(Hint(L("Smart Modes are currently paused. Saving does not turn existing automatic rules back on.","الأوضاع الذكية متوقفة حاليًا. الحفظ لا يعيد تفعيل القواعد التلقائية الأخرى.")));
        if(!await Dialog(L("Appearance schedule","جدولة المظهر"),form,L("Save schedule","حفظ الجدول")))return;
        int a=(int)start.Time.TotalMinutes,b=(int)end.Time.TotalMinutes;
        if(enabled.IsOn&&a==b)throw new InvalidDataException(L("Choose different start and end times.","اختر وقتي بداية ونهاية مختلفين."));
        var draft=new Obj{{"enabled",enabled.IsOn},{"start",a},{"end",b}};
        foreach(var pair in choices)
        {
            var c=pair.Value;var slot=new Obj();
            if(c.Wall.SelectedIndex>0)
            {
                var path=c.Walls[c.Wall.SelectedIndex-1].Path;
                if(enabled.IsOn&&!TimeAppearanceLogic.LocalStill(path))throw new IOException(L("Choose an available local wallpaper or Keep normal.","اختر خلفية محلية متاحة أو الإبقاء على العادية."));
                slot["wallpaper"]=path;
            }
            if(c.Theme.SelectedIndex>0)slot["theme"]=c.Themes[c.Theme.SelectedIndex-1].Copy();
            draft[pair.Key]=slot;
        }
        if(enabled.IsOn&&new[]{"day","night"}.All(k=>draft[k] is Obj o&&o.Count==0))
            throw new InvalidDataException(L("Choose at least one wallpaper or theme, or leave the schedule disabled.","اختر خلفية أو ثيمًا واحدًا على الأقل، أو اترك الجدول معطّلًا."));
        await vm.Read();
        var next=S.Copy();next[TimeAppearanceLogic.Key]=draft;await Save(next);
    }
    async Task ThemeFromWallpaper()
    {
        var candidates=vm.Walls.Where(w=>w.Type=="image").Take(512).Where(w=>TimeAppearanceLogic.LocalStill(w.Path)).ToArray();
        if(candidates.Length==0){Warn(L("Add a local still wallpaper first.","أضف خلفية صورة محلية أولًا."));return;}
        var selectForm=Stack();
        selectForm.Children.Add(Hint(L("Colors are extracted on this device from a tiny image sample. The image is not uploaded, included in the theme or modified.","تُستخرج الألوان على الجهاز من عينة صغيرة. لا تُرفع الصورة ولا تُضمّن في الثيم ولا تُعدّل.")));
        var picker=Select(selectForm,L("Wallpaper","الخلفية"),candidates.Select(w=>w.Name).ToArray(),0);
        if(!await Dialog(L("Create theme from wallpaper","إنشاء ثيم من الخلفية"),selectForm,L("Preview colors","معاينة الألوان")))return;
        var wall=candidates[Math.Clamp(picker.SelectedIndex,0,candidates.Length-1)];
        if(!TimeAppearanceLogic.LocalStill(wall.Path))throw new IOException(L("The local image is unavailable.","الصورة المحلية غير متاحة."));
        var info=new FileInfo(wall.Path);
        if(info.Length>64L*1024*1024)throw new InvalidDataException(L("Choose an image smaller than 64 MB.","اختر صورة أصغر من 64 ميجابايت."));
        using var input=await (await StorageFile.GetFileFromPathAsync(wall.Path)).OpenReadAsync();
        var decoder=await BitmapDecoder.CreateAsync(input);
        if(decoder.PixelWidth==0||decoder.PixelHeight==0||(long)decoder.PixelWidth*decoder.PixelHeight>70_000_000)
            throw new InvalidDataException(L("Image is too large to sample.","الصورة كبيرة جدًا لأخذ عينة."));
        double scale=Math.Min(1,64d/Math.Max(decoder.PixelWidth,decoder.PixelHeight));
        var transform=new BitmapTransform{ScaledWidth=Math.Max(1u,(uint)(decoder.PixelWidth*scale)),ScaledHeight=Math.Max(1u,(uint)(decoder.PixelHeight*scale))};
        var sample=await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8,BitmapAlphaMode.Straight,transform,
            ExifOrientationMode.IgnoreExifOrientation,ColorManagementMode.ColorManageToSRgb);
        var palette=WallpaperColorLogic.FromBgra(sample.DetachPixelData());
        var preview=Stack(10);
        var colors=Stack(8);
        colors.Children.Add(Txt("Ouzen Desktop",22,true,palette.Foreground));
        colors.Children.Add(new Border{Child=Txt(L("Accent sample","معاينة لون التمييز"),15,true,OnFill(palette.Accent)),Background=Brush(palette.Accent),CornerRadius=new(12),Padding=new Thickness(9)});
        preview.Children.Add(new Border{Child=colors,Background=Brush(palette.Background),Padding=new Thickness(18),CornerRadius=new(18)});
        preview.Children.Add(Hint(L("Text contrast: ","تباين النص: ")+WallpaperColorLogic.Contrast(palette.Background,palette.Foreground).ToString("F1",CultureInfo.InvariantCulture)+":1"));
        var name=Field(preview,L("Theme name","اسم الثيم"),wall.Name[..Math.Min(80,wall.Name.Length)]+L(" colors"," ألوان"));
        if(!await Dialog(L("Preview generated theme","معاينة الثيم المستخرج"),preview,L("Save named theme","حفظ الثيم باسم")))return;
        string label=name.Text.Trim();
        if(label.Length is <1 or >100||label.Any(char.IsControl)||Palettes.Any(t=>t.name.Equals(label,StringComparison.OrdinalIgnoreCase))||
            db.Load("themes").Keys.Any(k=>k.Equals(label,StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException(L("Choose a unique theme name.","اختر اسم ثيم غير مستخدم."));
        var theme=new Obj{{"v",1},{"name",label},{"accent",palette.Accent},{"bg",palette.Background},{"fg",palette.Foreground},{"appearance",palette.Appearance},{"style","modern"},{"limit",60}};
        db.Save("themes",label,theme);
        chosenTheme=theme;themeFilter=0;Draw();
        Warn(L("Theme saved. Apply selected parts when ready; widget colors are unchanged.","حُفظ الثيم. طبّق العناصر التي تختارها لاحقًا؛ لم تتغيّر ألوان الويدجت."),true);
    }
}
