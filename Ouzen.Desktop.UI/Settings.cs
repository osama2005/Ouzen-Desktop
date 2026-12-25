namespace Ouzen;

internal sealed partial class MainWindow
{
    // Presentation-only state, deliberately not persisted in the engine's
    // preferences. Opening advanced controls never changes or applies settings.
    readonly HashSet<string> expandedSettingsSections = new(StringComparer.Ordinal);
    (StackPanel Panel, Button Header, Action Reveal) SettingsFold(StackPanel parent, string id, string title)
    {
        var details = Stack(10);
        bool expanded = expandedSettingsSections.Contains(id);
        var header = Act(title, () => {});
        header.HorizontalAlignment = HorizontalAlignment.Stretch;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(header, "Ouzen.Settings.Fold." + id);
        void SetExpanded(bool value)
        {
            expanded = value;
            if (value) expandedSettingsSections.Add(id); else expandedSettingsSections.Remove(id);
            details.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
            header.Content = title + (value ? "  ▴" : "  ▾");
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(header, title);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetItemStatus(header, value ? L("Expanded","موسّع") : L("Collapsed","مطوي"));
        }
        header.Click += (_,_) => SetExpanded(!expanded);
        SetExpanded(expanded);
        parent.Children.Add(header);
        parent.Children.Add(details);
        return (details, header, () => SetExpanded(true));
    }
    async Task<bool> ChangeLogin(bool enabled, Func<Task> save)
    {
        var store = new WindowsLoginEntryStore();
        var command = LoginStartup.Command(Pipe.Core);
        var before = store.Read();
        if (enabled)
        {
            if (!File.Exists(Pipe.Core))
                throw new FileNotFoundException(L("The Ouzen engine is missing. Repair the installation first.", "ملف محرك أوزن مفقود. أصلح التثبيت أولًا."));
            if (before != null && !LoginStartup.IsCurrent(before, command) &&
                !await Confirm(L("Another Ouzen installation is already registered to start with Windows. Replace its startup registration with this installation?", "تم تسجيل نسخة أخرى من أوزن للتشغيل مع ويندوز. هل تريد استبدال تسجيلها بهذه النسخة؟")))
                return false;
        }
        await LoginStartup.ApplyAsync(store, before, LoginStartup.Desired(before, command, enabled), save);
        return true;
    }
    void Settings()
    {
        string[] ids = ["general", "appearance", "performance", "updates", "displays", "storage", "accessibility", "shortcuts", "notifications", "advanced", "changelog"];
        string[] names = Ar ? ["عام", "المظهر", "الأداء", "التحديثات", "الشاشات", "التخزين", "تسهيل الاستخدام", "الاختصارات", "الإشعارات", "متقدمة", "ما الجديد"] : ["General", "Appearance", "Performance", "Updates", "Displays", "Storage", "Accessibility", "Shortcuts", "Notifications", "Advanced", "What’s new"];
        if (!ids.Contains(tab))
            tab = "general";
        SideMenu(ids,names,["\uE713","\uE790","\uE945","\uE895","\uE7F4","\uEDA2","\uE776","\uE765","\uE7E7","\uE9D9","\uE946"]);
        SettingsSearchBar();
        Obj baseline = S.Copy();
        Obj draft = tab=="appearance" ? appearanceDraft??CopyAppearance(baseline) : baseline.Copy();
        bool startupTouched = false;
        var p = Section(names[Array.IndexOf(ids, tab)]);
        if (tab == "shortcuts")ShortcutSettings(p);
        if(tab=="accessibility")AccessibilityPanel(p);
        if(tab=="notifications")NotificationPanel(p);
        if(tab=="changelog")ChangeLogPanel(p);
        if (tab == "general")
        {
            InlineChoice(p,L("Language","اللغة"),["العربية","English"],Ar?0:1,i=>draft["lang"]=i==0?"ar":"en");
            Line(p);
            p.Children.Add(Txt(L("Startup & background", "بدء التشغيل والخلفية"), 17, true));
            try
            {
                var entry = new WindowsLoginEntryStore().Read();
                bool registered = LoginStartup.IsCurrent(entry, LoginStartup.Command(Pipe.Core));
                Toggle(p, L("Start with Windows", "تشغيل مع ويندوز"), registered, value =>
                {
                    if (rendering) return;
                    startupTouched = true;
                    draft["startup"] = value;
                });
                p.Children.Add(Hint(registered
                    ? L("This installation is registered at login. Windows can still disable it in Startup Apps.", "هذه النسخة مسجّلة عند تسجيل الدخول. يمكن لويندوز تعطيل تشغيلها من تطبيقات بدء التشغيل.")
                    : entry != null
                        ? L("A different Ouzen startup command exists. You can explicitly replace it.", "يوجد أمر بدء تشغيل لنسخة أخرى من أوزن. يمكنك اختيار استبداله.")
                        : L("Not registered at login. Turn on and save to enable startup.", "غير مسجّلة عند تسجيل الدخول. فعّل الخيار واحفظ لتشغيلها تلقائيًا.")));
            }
            catch
            {
                p.Children.Add(Hint(L("Cannot read startup registration. Check Windows Startup Apps; no startup change will be made.", "تعذّر قراءة تسجيل بدء التشغيل. راجع تطبيقات بدء التشغيل في ويندوز؛ لن يُغيّر التسجيل.")));
            }
            p.Children.Add(Act(L("Open Windows Startup Apps", "فتح تطبيقات بدء التشغيل في ويندوز"), () => Open("ms-settings:startupapps")));
            Bool(p, L("Start in the tray at login", "بدء التشغيل مصغّرًا بجوار الساعة"), draft, "minimized", true);
            Bool(p, L("Close window to tray (keep desktop features running)", "إغلاق النافذة إلى جوار الساعة (تبقى ميزات سطح المكتب قيد التشغيل)"), draft, "tray", true);
            Bool(p, L("Confirm exit", "تأكيد الخروج"), draft, "confirmExit", true);
            Line(p);
            p.Children.Add(Btn(L("Open guided setup","فتح معالج الإعداد"),FirstRunWizard));
            p.Children.Add(Pair(Txt(L("Settings folder","مجلد حفظ الإعدادات"),14,true),IconBtn("\uE8B7",L("Open folder","فتح المجلد"),()=>Open(Library.Root))));
            p.Children.Add(Box(Txt(Library.Root,13,false,muted,true),11));
            p.Children.Add(Hint(L("Closing to the tray releases the interface while the desktop engine keeps running. Double-click the tray icon or choose Open to reopen. Use Exit to stop the engine and restore temporary changes. A still wallpaper stays in Windows until you restore or change it.", "إغلاق النافذة إلى جوار الساعة يحرّر ذاكرة الواجهة مع استمرار محرك سطح المكتب. انقر مرتين على الأيقونة أو اختر فتح لإعادة النافذة. استخدم خروج لإيقاف المحرك واستعادة التغييرات المؤقتة. تبقى الخلفية الثابتة في ويندوز حتى تستعيدها أو تغيّرها.")));
            p.Children.Add(Btn(L("Exit Ouzen completely", "خروج كامل من أوزن"), async () =>
            {
                if (!S.B("confirmExit", true) || await Confirm(L("Exit Ouzen? Still wallpapers will remain. Live wallpapers and temporary desktop changes will stop.", "الخروج من أوزن؟ ستبقى الخلفيات الثابتة، وتتوقف الخلفيات المتحركة وتُستعاد تغييرات سطح المكتب المؤقتة.")))
                    await ExitAll();
            }));
        }
        if (tab == "appearance")
        {
            var themeAnchor=Txt(L("Quick interface appearance","مظهر الواجهة السريع"),19,true);
            p.Children.Add(themeAnchor);
            string[] modes=["dark","light","system"];
            string[] labels=Ar?["داكن","فاتح","حسب النظام"]:["Dark","Light","System"];
            string[] symbols=["\uE708","\uE706","\uE7F4"];
            var pick=Row(10);
            var choices=new List<Button>();
            for(int i=0;i<3;i++)
            {
                int n=i;
                var b=Act(labels[n],()=>{
                    draft["appearance"]=modes[n];
                    for(int k=0;k<3;k++)choices[k].Background=Brush(k==n?WorkspacePrimaryFill:elevated);
                    QueueAppearancePreview();
                },draft.S("appearance","light")==modes[n],symbols[n]);
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(b,"Ouzen.Appearance.Mode."+modes[n]);
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetItemStatus(b,draft.S("appearance","light")==modes[n]?L("Selected","محدد"):"");
                choices.Add(b);pick.Children.Add(b);
            }
            p.Children.Add(Strip(pick));
            WorkspacePaletteOptions(p,draft);
            WorkspaceGlassOption(p,draft);
            AppearanceActions(p);
            var colors=Row(13);
            var swatches=new List<Button>();
            foreach(string hex in new[]{"#287EFF","#5CC8FF","#8B7BFF","#8244D5","#C5417A","#00875B","#D57320","#C18A19",LimeTheme.Accent,"#E9FF53"})
            {
                var swatch=Act("",()=>{});
                string fill=hex==LimeTheme.FollowPalette?(PaletteId=="graphite"?"#E9FF53":PaletteId==LimeTheme.Palette?LimeTheme.Accent:Palette.Accent):hex;
                swatch.Width=46;swatch.Height=44;swatch.Padding=new(0);swatch.Background=Brush(fill);
                if(draft.S("accent","#287EFF")==hex)swatch.Content=Symbol("\uE73E",16,OnFill(fill));
                swatch.Click+=(_,_)=>{
                    draft["accent"]=hex;
                    appearanceHexInput=hex;
                    foreach(var button in swatches)button.Content="";
                    swatch.Content=Symbol("\uE73E",16,OnFill(fill));
                    if(p.Tag is TextBox manual)manual.Text=hex;
                    QueueAppearancePreview();
                };
                Tip(swatch,hex=="#287EFF"?L("Use palette accent","استخدام لون تمييز الثيم"):hex);
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(swatch,"Ouzen.Appearance.Accent."+hex);
                swatches.Add(swatch);colors.Children.Add(swatch);
            }
            p.Children.Add(Txt(L("Accent color","لون التمييز"),15,true));
            p.Children.Add(Strip(colors));
            p.Children.Add(Hint(L("The first swatch follows the selected palette. Choose another color to override it.","تتبع العينة الأولى لون الثيم المختار. اختر لونًا آخر لتخصيصه.")));
            var custom=new TextBox {Text=appearanceHexInput??draft.S("accent","#287EFF"),MaxLength=7,Width=134,FlowDirection=FlowDirection.LeftToRight,
                FontFamily=InterfaceFont,FontSize=17*zoom};
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(custom,L("Custom color","لون مخصّص"));
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(custom,"Ouzen.Appearance.Hex");
            var hexStatus=Hint(ValidColor(custom.Text)?"":L("Enter a complete hex color (#RRGGBB).","أدخل لونًا سداسيًا كاملاً (#RRGGBB)."));
            custom.TextChanged+=(_,_)=>{
                if(rendering)return;
                appearanceHexInput=custom.Text;
                if(ValidColor(custom.Text))
                {
                    draft["accent"]=custom.Text;
                    hexStatus.Text="";
                    QueueAppearancePreview();
                }
                else hexStatus.Text=L("Enter a complete hex color (#RRGGBB).","أدخل لونًا سداسيًا كاملاً (#RRGGBB).");
            };
            void PreviewHex()
            {
                if(!rendering && ValidColor(custom.Text) && AppearanceDirty)
                    QueueAppearancePreview();
            }
            custom.LostFocus+=(_,_)=>PreviewHex();
            custom.KeyDown+=(_,e)=>{if(e.Key==Windows.System.VirtualKey.Enter){PreviewHex();e.Handled=true;}};
            p.Tag=custom;
            p.Children.Add(Pair(Txt(L("Custom color","لون مخصّص")),custom));
            p.Children.Add(hexStatus);
            Line(p);
            var specimen=SettingsFold(p,"appearance-preview",L("Preview cards","بطاقات المعاينة"));
            PersonalizationCenterPreview(specimen.Panel);
            var typography=SettingsFold(p,"appearance-typography",L("Typography and text size","الخطوط وحجم النص"));
            WorkspaceTypographyOptions(typography.Panel,draft);
            var scaleSlider=RangeControl(typography.Panel,L("Text scale","حجم النص"),draft,"scale",100,85,135,"%");
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(scaleSlider,"Ouzen.Appearance.Scale");
            // Do not destroy the moving thumb/captured pointer while a user
            // drags. End-of-edit starts the live redraw.
            scaleSlider.AddHandler(UIElement.PointerReleasedEvent,new Microsoft.UI.Xaml.Input.PointerEventHandler((_,_)=>QueueAppearancePreview()),true);
            scaleSlider.PointerCaptureLost+=(_,_)=>QueueAppearancePreview();
            scaleSlider.AddHandler(UIElement.KeyUpEvent,new Microsoft.UI.Xaml.Input.KeyEventHandler((_,_)=>QueueAppearancePreview()),true);
            scaleSlider.LostFocus+=(_,_)=>QueueAppearancePreview();
            var layout=SettingsFold(p,"appearance-layout",L("Layout, motion and glow","التخطيط والحركة والنيون"));
            WorkspaceDetailOptions(layout.Panel,draft);
            var compactToggle=Toggle(layout.Panel,L("Compact top menu (icons only)","قائمة علوية صغيرة (أيقونات فقط)"),draft.B("compact"),
                compact=>{if(rendering)return;SetSidebarPreference(draft,compact);QueueAppearancePreview();});
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(compactToggle,"Ouzen.Appearance.Compact");
            var motionToggle=Toggle(layout.Panel,L("Reduce page and widget motion","تقليل حركة الصفحات والويدجت"),draft.B("reduceMotion"),
                value=>{if(rendering)return;draft["reduceMotion"]=value;QueueAppearancePreview();});
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(motionToggle,"Ouzen.Appearance.ReduceMotion");
            var dockMotion=Toggle(layout.Panel,L("Reduce dock motion (applies after saving)","تقليل حركة الشريط (بعد الاعتماد)"),draft.B("reduce"),
                value=>{if(rendering)return;draft["reduce"]=value;QueueAppearancePreview();});
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(dockMotion,"Ouzen.Appearance.ReduceDockMotion");
            var saved=SettingsFold(p,"appearance-saved",L("Saved appearances","المظاهر المحفوظة"));
            AppearancePresetsPanel(saved.Panel);
            // Stable top-level jumps keep the expanded center easy to use even
            // on a small window or at 135% text scale. They scroll the actual
            // page and do not change, apply, or discard the current draft.
            Button Jump(string id,string label,Action move)
            {
                var button=Act(label,move);
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(button,"Ouzen.Appearance.Jump."+id);
                return button;
            }
            void Reveal(FrameworkElement target)=>target.StartBringIntoView(
                new BringIntoViewOptions{AnimationDesired=IsMotionAllowed,VerticalAlignmentRatio=0});
            heading.Children.Add(Strip(
                Jump("Preview",L("Quick controls","تحكم سريع"),()=>scroll.ChangeView(null,0,null,!IsMotionAllowed)),
                Jump("Specimen",L("Preview cards","بطاقات المعاينة"),()=>{specimen.Reveal();Reveal(specimen.Header);}),
                Jump("Theme",L("Theme and glass","الثيم والزجاجية"),()=>Reveal(themeAnchor)),
                Jump("Typography",L("Typography","الخطوط"),()=>{typography.Reveal();Reveal(typography.Header);}),
                Jump("Layout",L("Layout","التخطيط"),()=>{layout.Reveal();Reveal(layout.Header);}),
                Jump("Saved",L("Saved","المحفوظات"),()=>{saved.Reveal();Reveal(saved.Header);})));
        }
        if (tab == "performance")
        {
            string[] idsQ = ["low", "balanced", "high", "custom"];
            int[] frames = [15, 24, 30, 60];
            int[] rates = [4, 2, 1, 2];
            var mode = Select(p, L("Performance mode", "وضع الأداء"), Ar ? ["منخفض", "متوازن", "جودة عالية", "مخصص"] : ["Low", "Balanced", "High quality", "Custom"], Array.IndexOf(idsQ, draft.S("quality", "balanced")));
            var fps = Select(p, L("Maximum FPS", "أقصى معدل إطارات"), frames.Select(n => n.ToString()).ToArray(), Array.IndexOf(frames, draft.I("limit", draft.S("quality") == "high" ? 60 : 30)), i => draft["limit"] = frames[i]);
            var rate = Num(p, L("Monitor interval, seconds", "تحديث المراقبة بالثواني"), draft, "rate", 2, 1, 30);
            mode.SelectionChanged += (_, _) => { var i = mode.SelectedIndex; if (i < 0) return; draft["quality"] = idsQ[i]; if (i < 3) { fps.SelectedIndex = new[] { 0, 2, 3 }[i]; rate.Value = rates[i]; } };
            Bool(p, L("Hardware video acceleration", "تسريع الفيديو بالعتاد"), draft, "hardware", true);
            Bool(p, L("Pause video in full screen", "إيقاف الفيديو عند ملء الشاشة"), draft, "pauseFull", true);
            Bool(p, L("Pause on battery", "إيقاف على البطارية"), draft, "pauseBattery", true);
            Bool(p, L("Pause when locked", "إيقاف عند القفل"), draft, "pauseLock", true);
            var adaptiveToggle=Toggle(p,L("Adaptive motion under sustained CPU load","تقليل الحركة تلقائيًا عند استمرار ضغط المعالج"),draft.B("adaptiveMotion"),enabled=>draft["adaptiveMotion"]=enabled);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(adaptiveToggle,"Ouzen.Performance.AdaptiveMotion");
            p.Children.Add(Hint(L("Reduces motion after sustained CPU pressure and restores it after recovery. Your chosen motion and quality settings are not overwritten.","تُخفّض الحركة عند استمرار ضغط المعالج وتعود بعد زواله. لا تتغيّر إعدادات الحركة والجودة التي اخترتها.")));
            var batteryToggle=Toggle(p,L("Automatic battery saver","توفير الطاقة تلقائيًا على البطارية"),draft.B("autoBatterySaver"),enabled=>draft["autoBatterySaver"]=enabled);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(batteryToggle,"Ouzen.Performance.AutoBatterySaver");
            p.Children.Add(Hint(L("While Windows confirms battery power, reduce motion and frame rate and pause live wallpaper. Resume your selected performance mode on AC.","عند تأكيد ويندوز تشغيل الجهاز على البطارية، تُخفّض الحركة والإطارات وتتوقف الخلفية الحية مؤقتًا. يعود وضع الأداء المختار عند توصيل الشاحن.")));
            Line(p);
            var smartToggle=Toggle(p,L("Smart widget performance","أداء ذكي للويدجت"),draft.B("smartPerformance"),
                enabled=>draft["smartPerformance"]=enabled);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(smartToggle,"Ouzen.Performance.Smart.Enable");
            p.Children.Add(Hint(L(
                "Optional: skip periodic work for hidden or wholly off-screen widgets. Direct3D full-screen game detection limits periodic widget drawing and background metric sampling to at most once every five seconds. Visible widgets stay interactive; regular app overlays are not treated as hidden.",
                "اختياري: يتوقف التحديث الدوري للويدجت المخفية أو خارج جميع الشاشات بالكامل. عند رصد لعبة Direct3D بملء الشاشة يتباطأ الرسم الدوري وقراءة مقاييس الخلفية إلى مرة كل خمس ثوانٍ كحد أقصى. تبقى الويدجت الظاهرة تفاعلية؛ لا يعتبر المحرك تداخل نوافذ التطبيقات العادية إخفاءً.")));
            var smartReceipt=Stack(4);
            var smartRead=Btn(L("Read current engine counters","قراءة عدادات المحرك الحالية"),async()=>{
                var current=await Pipe.Ask(new Obj{{"cmd","smartPerformanceStatus"}});
                smartReceipt.Children.Clear();
                void Counter(string id,string label,string value){
                    var row=Hint(label+" : "+value);
                    Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(row,"Ouzen.Performance.Smart."+id);
                    Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(row,label+" : "+value);
                    smartReceipt.Children.Add(row);
                }
                Counter("State",L("Enabled","مفعّل"),current.B("enabled")?L("Yes","نعم"):L("No","لا"));
                Counter("Widgets",L("Visible / omitted widgets","الويدجت الظاهرة / المستبعدة"),
                    $"{current.I("visible")} / {current.I("skipped")}");
                Counter("Skipped",L("Skipped periodic widget ticks","نبضات تحديث الويدجت المتجاوزة"),
                    current.S("skippedWidgetTicks","0"));
                Counter("GameWidget",L("Game throttled widget ticks","نبضات الويدجت المؤجلة أثناء اللعب"),
                    current.S("gameDeferredWidgetTicks","0"));
                Counter("GameMetrics",L("Game throttled metric requests","طلبات القياس المؤجلة أثناء اللعب"),
                    current.S("gameDeferredMetricSamples","0"));
                Counter("GameDetected",L("Windows reports a Direct3D game","ويندوز يرصد لعبة Direct3D"),
                    current.B("gameDetected")?L("Yes","نعم"):L("No","لا"));
                smartReceipt.Children.Add(Hint(L("Engine-session counts; not estimated CPU/RAM savings.","عدادات فعلية منذ بدء المحرك؛ ليست تقديرًا لتوفير المعالج أو الذاكرة.")));
            });
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(smartRead,"Ouzen.Performance.Smart.Counters");
            p.Children.Add(smartRead);p.Children.Add(smartReceipt);
        }
        if (tab == "displays")
        {
            foreach (var d in vm.Displays.OfType<Obj>())
            {
                int index = vm.Displays.IndexOf(d);
                var row = Stack();
                row.Children.Add(Txt(DisplayNames(true)[index + 1], 16, true));
                row.Children.Add(Hint($"DPI {d.I("dpi")}   ·   {d.S("current")}"));
                p.Children.Add(Pair(row, Act(L("Wallpaper", "الخلفية"), () => { wallKey = d.S("id"); optionsId = ""; Go("walls"); })));
            }
            p.Children.Add(Act(L("Arrange displays in Windows", "ترتيب الشاشات في ويندوز"), () => Open("ms-settings:display")));
            p.Children.Add(Btn(L("Detect displays", "إعادة اكتشاف الشاشات"), () => Command("reload")));
        }
        if (tab == "storage")
        {
            Directory.CreateDirectory(Library.Cache);
            long bytes = new DirectoryInfo(Library.Cache).GetFiles("*.jpg").Sum(f => f.Length);
            p.Children.Add(Hint(L("Media stays in its original folders. Settings, thumbnails and themes are stored here.", "تبقى ملفات الوسائط في مجلداتها. تحفظ الإعدادات والمعاينات والثيمات هنا.") + "\n" + Library.Root));
            p.Children.Add(Act(L("Open local data", "فتح البيانات المحلية"), () => Open(Library.Root)));
            p.Children.Add(Btn(L($"Rebuild thumbnail cache · {bytes / 1048576d:N1} MB", $"إعادة بناء المعاينات · {bytes / 1048576d:N1} MB"), async () =>
            {
                if(!ThumbnailCachePolicy.SafeDirectory(Library.Cache))throw new IOException(L("Thumbnail cache directory is unavailable or redirected.","مجلد المعاينات غير متاح أو محوّل."));
                foreach (var f in new DirectoryInfo(Library.Cache).EnumerateFiles("*.jpg"))
                    if (ThumbnailCachePolicy.GeneratedName(f.Name)&&(f.Attributes&System.IO.FileAttributes.ReparsePoint)==0){
                        db.ForgetThumbnail(f.FullName);
                        f.Delete();
                    }
                coverImages.Clear();coverOrder.Clear();
                await AddFiles(vm.Walls.Select(x => x.Path), false, true);
                Draw();
            }));
            p.Children.Add(Btn(L("Export settings", "تصدير الإعدادات"), async () =>
            {
                if (!await Confirm(L("This backup includes personal notes, file paths and shortcuts. Keep it private.", "تتضمن النسخة ملاحظاتك ومسارات الملفات والاختصارات. احتفظ بها في مكان خاص.")))
                    return;
                var file = await SaveAs("Ouzen-settings", ".json");
                if (file != null)
                    await File.WriteAllTextAsync(file.Path, S.ToJsonString());
            }));
            p.Children.Add(Btn(L("Restore settings", "استيراد الإعدادات"), async () =>
            {
                var file = (await Pick(false, ".json")).FirstOrDefault();
                if (file == null)
                    return;
                if (new FileInfo(file.Path).Length > 4194304)
                    throw new InvalidDataException("4 MiB");
                var next = Backup.Parse(await File.ReadAllBytesAsync(file.Path));
                if (!await Confirm(L("Use only a trusted personal backup. Replace current settings, wallpapers and shortcuts? Clipboard and login startup are disabled on import.", "استخدم نسخة شخصية موثوقة فقط. هل تريد استبدال الإعدادات والخلفيات والاختصارات؟ تُعطّل الحافظة والتشغيل التلقائي عند الاستيراد.")))
                    return;
                await ChangeLogin(false, () => Save(next, false));
                Draw();
            }));
            p.Children.Add(Btn(L("Erase monitor history", "مسح سجل الأداء"), async () => { if (await Confirm(L("Clear saved samples?", "مسح القراءات؟"))) { db.Exec("DELETE FROM history"); recent.Clear(); S["history"] = false; await Save(); } }));
        }
        if (tab == "updates")
        {
            Bool(p,L("Automatically check for GitHub updates and notify me","التحقق تلقائيًا من تحديثات GitHub وإشعاري"),draft,"githubUpdates",true);
            p.Children.Add(Hint(L("Checks stable releases when Ouzen opens and about every 20 minutes, even in the tray. Installation always requires your approval. Offline, safe mode, gaming and battery saver delay checks.",
                "يتحقق من الإصدارات المستقرة عند الفتح وكل 20 دقيقة تقريبًا، حتى بجوار الساعة. التثبيت بموافقتك فقط. يؤجّل التحقق عند انقطاع الاتصال والوضع الآمن والألعاب وتوفير البطارية.")));
            p.Children.Add(Act(L("Check now","تحقّق الآن"),()=>{ _=ReleaseNotice(true); },true,"\uE72C"));
            Line(p);
            p.Children.Add(Txt(L("Offline verification","التحقق من ملف محلي"),15,true));
            p.Children.Add(Hint(S.S("feed", L("No manifest selected", "لم يتم تحديد ملف"))));
            p.Children.Add(Btn(L("Choose local release manifest", "اختيار ملف تعريف الإصدار"), async () => { var f = (await Pick(false, ".json")).FirstOrDefault(); if (f != null) { S["feed"] = f.Path; await Save(); } }));
            Bool(p, L("Check this file at startup", "التحقق من هذا الملف عند بدء الواجهة"), draft, "autoUpdates");
            p.Children.Add(Btn(L("Verify local file", "فحص الملف المحلي"), () => CheckUpdate(true)));
            p.Children.Add(Hint(GitHubInstall.RunningVersion + "  ·  " + L("See What’s new for the included changes.", "اطّلع على ما الجديد لمعرفة التحسينات المرفقة.")));
            p.Children.Add(Act(L("GitHub releases","إصدارات GitHub"),()=>Open("https://github.com/osama2005/Ouzen-Desktop/releases")));
        }
        if (tab == "advanced")
        {
            p.Children.Add(Hint(L("If the full interface cannot open, exit Ouzen completely and use Ouzen Desktop - Safe mode from Start. Portable: run Ouzen.Desktop.Core.exe --safe. Your saved preferences are retained.","عند تعذّر فتح الواجهة الكاملة، أغلق أوزن بالكامل ثم افتح Ouzen Desktop - Safe mode من ابدأ. للنسخة المحمولة شغّل Ouzen.Desktop.Core.exe --safe. تبقى إعداداتك محفوظة.")));
            p.Children.Add(Btn(vm.Safe ? L("Leave safe mode", "الخروج من الوضع الآمن") : L("Enter safe mode", "تفعيل الوضع الآمن"), () => Command("safe", !vm.Safe)));
            p.Children.Add(Btn(L("Reload desktop components", "إعادة تحميل مكونات سطح المكتب"), () => Command("reload")));
            p.Children.Add(Btn(L("View diagnostics", "عرض التشخيص"), async () =>
            {
                var logs = new[] { "startup.log", "ui.log", "engine.log" }.Select(n => Path.Combine(Library.Root, n)).Where(File.Exists);
                var log = string.Join("\n\n", logs.Select(f => Path.GetFileName(f) + "\n" + string.Join("\n", File.ReadLines(f).TakeLast(10))));
                if (log.Length == 0)
                    log = L("No logs yet.", "لا توجد سجلات بعد.");
                var view = Stack();
                view.Children.Add(Hint(log));
                await Dialog(L("Diagnostics", "التشخيص"), view, L("Done", "تم"));
            }));
            p.Children.Add(Btn(L("Restore Windows settings", "استعادة إعدادات ويندوز"), Restore));
            p.Children.Add(Btn(L("Reset engine preferences", "إعادة ضبط إعدادات المحرك"), async () =>
            {
                if (!await Confirm(L("Remove widgets, Nexus Dock and profile definitions? Your files and media library are kept.", "إزالة الويدجت ونيكسوس دوك وتعريفات الأوضاع؟ ستبقى ملفاتك والمكتبة.")))
                    return;
                await ChangeLogin(false, () => vm.Change("reset"));
                Draw();
            }));
            p.Children.Add(Btn(L("Exit Ouzen Desktop", "خروج من Ouzen Desktop"), async () => { if (!S.B("confirmExit", true) || await Confirm(L("Exit Ouzen? Still wallpapers will remain. Video wallpapers and temporary desktop changes will stop.", "الخروج من أوزن؟ ستبقى الخلفيات الثابتة، وتتوقف خلفيات الفيديو وتُستعاد تغييرات سطح المكتب المؤقتة."))) await ExitAll(); }));
        }
        if (tab is "general" or "performance" or "updates")
            p.Children.Add(Btn(L("Save settings", "حفظ الإعدادات"), async () =>
            {
                if (!ValidColor(draft.S("accent", "#287EFF")))
                    throw new InvalidDataException("#RRGGBB");
                // Merge only fields the user actually edited against the latest
                // engine state: a wallpaper/widget/dock change while Settings is
                // open must not be discarded by saving an unrelated toggle.
                await vm.Read();
                bool wasEnabled=S.B("githubUpdates",true);
                var merged=S.Copy();
                foreach(var key in baseline.Select(pair=>pair.Key).Concat(draft.Select(pair=>pair.Key)).Distinct(StringComparer.Ordinal))
                {
                    if(baseline.ContainsKey(key)==draft.ContainsKey(key)&&Node.DeepEquals(baseline[key],draft[key]))continue;
                    if(draft.ContainsKey(key))merged[key]=draft[key]?.DeepClone();
                    else merged.Remove(key);
                }
                if (startupTouched)
                {
                    if (!await ChangeLogin(draft.B("startup"), () => Save(merged, false))) return;
                    Draw();
                }
                else await Save(merged);
                if (!S.B("githubUpdates",true) && downloadCancellation == null) { Notice.IsOpen=false;shownRelease=""; }
                else if(!wasEnabled) _=ReleaseNotice(false,true);
            }, true, "\uE74E"));
    }
    async Task Restore()
    {
        if (await Confirm(L("Stop Ouzen wallpapers, restore icons and cursor, and switch to the desktop profile?", "إيقاف خلفيات Ouzen واستعادة الأيقونات والمؤشر والتحويل لوضع سطح المكتب؟")))
            await Command("restore");
    }
    void Personalize()
    {
        var center=Act(L("Live personalization center","مركز التخصيص المباشر"),()=>OpenAppearanceCenter(),true,"\uE790");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(center,"Ouzen.Personal.OpenAppearance");
        heading.Children.Add(center);
        string[] ids=["desktop","cursor","windows"];
        string[] names=Ar?["الأيقونات","المؤشر","مظهر ويندوز"]:["Icons","Cursor","Windows"];
        if(!ids.Contains(tab))tab=ids[0];
        SideMenu(ids,names,["\uECA5","\uE962","\uE790"]);
        if(tab=="desktop")
        {
        var dockCard=Stack(8);
        dockCard.Children.Add(Pair(Txt(L("Desktop & Nexus Dock","سطح المكتب ونيكسوس دوك"),16,true),
            Act(L("Open Nexus Dock","فتح نيكسوس دوك"),()=>Go("dock"),false,"\uE952")));
        dockCard.Children.Add(Hint(L("Manage Windows desktop icons below, or open Nexus Dock to customize shortcuts, live reflections, modules and effects.","أدِر أيقونات سطح مكتب ويندوز أدناه، أو افتح نيكسوس دوك لتخصيص الاختصارات والانعكاسات الحية والوحدات والمؤثرات.")));
        items.Children.Add(Box(dockCard,14));
        var p = Section(L("Desktop icons", "أيقونات سطح المكتب"));
        Toggle(p, L("Hide desktop icons", "إخفاء أيقونات سطح المكتب"), S.B("hideIcons"), v => Run(async () => { S["hideIcons"] = v; await Save(); }));
        int[] sizes = [0, 32, 48, 72, 96, 128];
        Select(p, L("Icon size", "حجم الأيقونات"), sizes.Select(n => n == 0 ? L("Original", "الأصلي") : n + " px").ToArray(), Array.IndexOf(sizes, S.I("iconSize")), i => Run(async () => { S["iconSize"] = sizes[i]; await Save(); }));
        var shortcuts = Section(L("Shortcut icons", "أيقونات الاختصارات"), L("Only the chosen .lnk is updated. The original icon can be restored here. This change persists after exit.", "يتم تعديل الاختصار المحدد فقط، ويستمر التغيير بعد الخروج. يمكنك استعادة أيقونته الأصلية هنا."));
        async Task Shortcut(bool restore)
        {
            var file = ShortcutPath();
            if (file == null)
                return;
            string icon = "";
            if (!restore)
            {
                var ico = (await Pick(false, ".ico")).FirstOrDefault();
                if (ico == null)
                    return;
                icon = ico.Path;
            }
            if (!await Confirm(L("Update this shortcut icon?", "تعديل أيقونة هذا الاختصار؟") + "\n" + file))
                return;
            await Pipe.Ask(new() { { "cmd", "shortcut" }, { "link", file }, { "icon", icon }, { "restore", restore } });
            Warn(L("Shortcut saved.", "تم حفظ الاختصار."), true);
        }
        shortcuts.Children.Add(Strip(Btn(L("Change .lnk icon", "تغيير أيقونة ‎.lnk"), () => Shortcut(false)), Btn(L("Restore original", "استعادة الأصل"), () => Shortcut(true))));
        return;
        }
        if(tab=="cursor")
        {
        var c = Section(L("Mouse pointer", "مؤشر الفأرة"), L("Replace the primary arrow for this session. Ouzen reloads your Windows scheme on exit.", "تغيير السهم الرئيسي خلال الجلسة. يستعيد البرنامج مخطط ويندوز عند الخروج."));
        c.Children.Add(Hint(S.S("cursor")));
        c.Children.Add(Strip(Btn(L("Apply CUR / ANI", "تطبيق CUR / ANI"), async () => { var file = (await Pick(false, ".cur", ".ani")).FirstOrDefault(); if (file == null) return; S["cursor"] = file.Path; await Save(); }), Btn(L("Reset cursor", "استعادة المؤشر"), async () => { S["cursor"] = ""; await Save(); })));
        return;
        }
        var w = Section(L("Windows personalization", "تخصيص ويندوز"), L("Use Windows settings for taskbar, system colors, transparency and pointer schemes. Changes you make there stay in Windows.", "تُفتح إعدادات ويندوز لشريط المهام والألوان والشفافية ومخططات المؤشر. التعديلات التي تجريها فيها تبقى في ويندوز."));
        foreach (var (en, ar, uri) in new[] { ("Taskbar", "شريط المهام", "taskbar"), ("Colors and transparency", "الألوان والشفافية", "colors"), ("Themes", "ثيمات ويندوز", "themes"), ("Mouse", "الفأرة", "mousetouchpad") })
            w.Children.Add(Act(L(en, ar), () => Open("ms-settings:" + uri), false, "\uE8A7"));
        w.Children.Add(Btn(L("Restore managed settings", "استعادة إعدادات Ouzen الخاصة بويندوز"), Restore));
    }
    void About()
    {
        var p = Section("Ouzen Desktop   "+GitHubInstall.RunningVersion);
        var logo = Picture(Path.Combine(Library.Assets, "Ouzen.png"), 86, 86);
        logo.HorizontalAlignment = HorizontalAlignment.Left;
        p.Children.Add(logo);
        p.Children.Add(Txt("Your Desktop, Your Rules.", 21, true));
        p.Children.Add(Txt(L("Project by Osama Mohammed Al-Haj", "قام على المشروع أسامة محمد الحاج"), 16, true));
        p.Children.Add(Hint(L("Free • Local storage • No account • C++20 and WinUI 3", "مجاني • تخزين محلي • دون حساب • C++20 وWinUI 3")));
        p.Children.Add(Hint(L("Weather snapshots provided by Open-Meteo at your request. Media compatibility depends on installed Windows codecs.", "قراءات الطقس من Open-Meteo عند الطلب. يعتمد دعم الوسائط على الترميزات المثبّتة في ويندوز.")));
        p.Children.Add(Act("Open-Meteo", () => Open("https://open-meteo.com/")));
        p.Children.Add(Act(L("Check GitHub for updates","التحقّق من تحديثات GitHub"),()=>{ _=ReleaseNotice(true); },true));
        p.Children.Add(Btn(L("Check for a local release", "التحقق من إصدار محلي"), () => CheckUpdate(true)));
    }
}
