using Microsoft.UI.Xaml.Automation;
namespace Ouzen;

internal sealed partial class MainWindow
{
    readonly QualityEventLog qualityEvents=new();
    Action? refreshQualityEvents;
    string settingsSearchText="";
    void RecordQualityEvent(string kind,string text)
    {
        if(!closed){qualityEvents.Add(kind,text,DateTimeOffset.Now);refreshQualityEvents?.Invoke();}
    }
    void OpenQualityTab(string next)
    {
        if(closed||busy||modal)return;
        if(vm.Page!="settings")Go("settings");
        if(vm.Page=="settings"){tab=next;JumpTop();}
    }
    void SettingsSearchBar()
    {
        var panel=Stack(5);
        var input=new TextBox{PlaceholderText=L("Search all settings…","بحث في جميع الإعدادات…"),
            Text=settingsSearchText,MaxLength=128,FontFamily=InterfaceFont,FlowDirection=Reading};
        AutomationProperties.SetAutomationId(input,"Ouzen.Settings.Search");
        AutomationProperties.SetName(input,L("Search all settings","البحث في جميع الإعدادات"));
        var results=Stack(4);
        panel.Children.Add(input);panel.Children.Add(results);
        void PaintResults()
        {
            results.Children.Clear();settingsSearchText=input.Text;
            var matches=QualitySettingsLogic.Search(input.Text,Ar);
            if(input.Text.Trim().Length==0)return;
            if(matches.Count==0){results.Children.Add(Hint(L("No matching settings","لا توجد إعدادات مطابقة")));return;}
            var groups=matches.GroupBy(match=>match.Tab,StringComparer.Ordinal).ToArray();
            results.Children.Add(Hint(L($"{matches.Count} matching settings · {groups.Length} sections",$"{matches.Count} إعدادات مطابقة · {groups.Length} أقسام")));
            foreach(var group in groups.Take(12))
            {
                var match=group.First();
                var label=string.Join(" · ",group.Take(2).Select(entry=>L(entry.English,entry.Arabic)));
                var b=Act(label,()=>
                {
                    if(tab==match.Tab){
                        settingsSearchText="";input.Text="";
                        if(match.Tab=="appearance"){RevealAppearanceSearchResults();JumpTop();}
                        else scroll.ChangeView(null,0,null,true);
                        return;
                    }
                    async Task Jump()
                    {
                        if(AppearanceDirty&&!await Confirm(L("Leave the unsaved appearance preview?","مغادرة معاينة المظهر غير المحفوظة؟")))return;
                        settingsSearchText="";
                        if(match.Tab=="appearance")RevealAppearanceSearchResults();
                        tab=match.Tab;JumpTop();
                    }
                    Run(Jump);
                });
                b.HorizontalAlignment=HorizontalAlignment.Stretch;
                AutomationProperties.SetAutomationId(b,"Ouzen.Settings.Search.Result."+match.Tab);
                results.Children.Add(b);
            }
        }
        input.TextChanged+=(_,_)=>PaintResults();
        PaintResults();
        items.Children.Add(Box(panel,11));
    }
    // Search opens appearance subsections so the actual matching options are
    // never hidden behind the progressive disclosure UI.
    void RevealAppearanceSearchResults()
    {
        foreach(var section in new[]{"appearance-preview","appearance-typography","appearance-layout","appearance-saved"})
            expandedSettingsSections.Add(section);
    }
    void SearchSettingsFromToolbar(string text)
    {
        settingsSearchText=text[..Math.Min(text.Length,128)];
        var field=AppearanceDescendants<TextBox>(items).FirstOrDefault(x=>AutomationProperties.GetAutomationId(x)=="Ouzen.Settings.Search");
        if(field!=null&&field.Text!=settingsSearchText)field.Text=settingsSearchText;
    }
    void FocusSettingsSearch()
    {
        if(vm.Page!="settings")Go("settings");
        if(vm.Page=="settings")
        {
            var field=AppearanceDescendants<TextBox>(items).FirstOrDefault(x=>AutomationProperties.GetAutomationId(x)=="Ouzen.Settings.Search");
            field?.Focus(FocusState.Keyboard);field?.SelectAll();
        }
    }
    void AccessibilityPanel(StackPanel p)
    {
        var before=S.Copy();var draft=before.Copy();
        p.Children.Add(Hint(L("These controls are independent of your chosen theme. The high-contrast style affects the Ouzen interface only, not Windows or individually customized widgets.",
            "هذه الخيارات مستقلة عن الثيم المختار. يؤثر التباين العالي على واجهة أوزن فقط، وليس ويندوز أو الويدجت المخصصة بشكل مستقل.")));
        var scale=RangeControl(p,L("Text scale","حجم النص"),draft,"scale",100,85,135,"%");
        AutomationProperties.SetAutomationId(scale,"Ouzen.Accessibility.Scale");
        var contrast=Toggle(p,L("High contrast interface","تباين عالٍ للواجهة"),draft.B("accessContrast"),v=>draft["accessContrast"]=v);
        AutomationProperties.SetAutomationId(contrast,"Ouzen.Accessibility.Contrast");
        Line(p);
        var motion=Toggle(p,L("Reduce page and widget motion","تقليل حركة الصفحات والويدجت"),draft.B("reduceMotion"),v=>draft["reduceMotion"]=v);
        AutomationProperties.SetAutomationId(motion,"Ouzen.Accessibility.Motion");
        var dock=Toggle(p,L("Reduce Nexus Dock motion","تقليل حركة نيكسوس دوك"),draft.B("reduce"),v=>draft["reduce"]=v);
        AutomationProperties.SetAutomationId(dock,"Ouzen.Accessibility.Dock");
        var sound=Toggle(p,L("Interface sounds","أصوات الواجهة"),draft.B("uiSounds"),v=>draft["uiSounds"]=v);
        AutomationProperties.SetAutomationId(sound,"Ouzen.Accessibility.Sounds");
        p.Children.Add(Hint(L("Windows reduced motion is respected. You can reduce motion while keeping sounds on, or mute sounds while leaving transitions on.",
            "يحترم أوزن إعداد تقليل الحركة في ويندوز. يمكنك تقليل الحركة مع الأصوات أو كتم الأصوات مع بقاء الانتقالات.")));
        var save=Btn(L("Save accessibility preferences","حفظ إعدادات تسهيل الاستخدام"),async()=>{
            // Merge only explicitly managed fields on a fresh engine revision.
            await vm.Read();var current=S.Copy();
            foreach(var key in new[]{"scale","accessContrast","reduceMotion","reduce","uiSounds"})
                if(draft.ContainsKey(key)&&!Node.DeepEquals(before[key],draft[key]))current[key]=draft[key]?.DeepClone();
            await Save(current);Warn(L("Accessibility preferences saved.","حُفظت إعدادات تسهيل الاستخدام."),true);
        },true);
        AutomationProperties.SetAutomationId(save,"Ouzen.Accessibility.Save");p.Children.Add(save);
    }
    void AddQualityHomeActions()
    {
        var notice=Act(L("Notifications","الإشعارات") + (qualityEvents.Unread>0?$" · {qualityEvents.Unread}":""),()=>OpenQualityTab("notifications"),false,"\uE7E7");
        AutomationProperties.SetAutomationId(notice,"Ouzen.Home.Notifications");
        var changes=Act(L("What’s new","ما الجديد"),()=>OpenQualityTab("changelog"));
        AutomationProperties.SetAutomationId(changes,"Ouzen.Home.ChangeLog");
        heading.Children.Add(Strip(notice,changes));
    }
    void AddFirstRunCard()
    {
        if(vm.Safe||!S.B("onboardingPending"))return;
        var p=Stack(6);
        p.Children.Add(Txt(L("Make Ouzen yours","اجعل أوزن بطريقتك"),20,true));
        p.Children.Add(Hint(L("Choose language, appearance and tools in a quick setup. Nothing on your desktop changes without your choice.", "اختر اللغة والمظهر والأدوات في إعداد سريع. لا يتغيّر سطح مكتبك دون اختيارك.")));
        var start=Btn(L("Start setup","ابدأ الإعداد"),FirstRunWizard,true);
        AutomationProperties.SetAutomationId(start,"Ouzen.Welcome.Start");
        var later=Btn(L("Skip for now","تخطّ الآن"),async()=>{await vm.Read();var next=S.Copy();next["onboardingPending"]=false;await Save(next);});
        AutomationProperties.SetAutomationId(later,"Ouzen.Welcome.Skip");
        p.Children.Add(Strip(start,later));items.Children.Add(Box(p,14));
    }
    async Task FirstRunWizard()
    {
        var panel=Stack(10);var prior=S.Copy();var next=prior.Copy();
        panel.Children.Add(Txt(L("1. Language","1. اللغة"),17,true));
        Select(panel,L("Interface language","لغة الواجهة"),["العربية","English"],Ar?0:1,i=>next["lang"]=i==0?"ar":"en");
        panel.Children.Add(Txt(L("2. Visual preferences","2. المظهر"),17,true));
        string[] styles=["keep","lime","graphite","system"];
        var design=Select(panel,L("Visual style","نمط الواجهة"),[L("Keep my current appearance","احتفظ بمظهري الحالي"),L("Ouzen Lime · dark","أوزن ليموني · داكن"),L("Graphite · dark","غرافيت · داكن"),L("Follow Windows","حسب ويندوز")],0);
        Toggle(panel,L("Reduce motion","تقليل الحركة"),next.B("reduceMotion"),v=>next["reduceMotion"]=v);
        Toggle(panel,L("Enable interface sounds","تفعيل أصوات الواجهة"),next.B("uiSounds"),v=>next["uiSounds"]=v);
        panel.Children.Add(Txt(L("3. Where to start","3. من أين نبدأ"),17,true));
        string[] targets=["home","walls","widgets","dock","groups","files"];
        var target=Select(panel,L("Open after setup","فتح بعد الإعداد"),targets.Select(RouteCaption).ToArray(),0);
        panel.Children.Add(Hint(L("No widgets, dock replacements, file moves or Windows startup registrations are enabled by this wizard.", "لا يفعّل هذا المعالج أي ويدجت أو استبدال للشريط أو نقل للملفات أو تسجيل بدء تشغيل ويندوز تلقائيًا.")));
        if(!await Dialog(L("Welcome to Ouzen","مرحبًا بك في أوزن"),panel,L("Apply and finish","اعتماد وإنهاء")))return;
        await vm.Read();var saved=S.Copy();
        foreach(var key in new[]{"lang","reduceMotion","uiSounds"})
            if(next.ContainsKey(key)&&!Node.DeepEquals(prior[key],next[key]))saved[key]=next[key]?.DeepClone();
        switch(styles[Math.Clamp(design.SelectedIndex,0,styles.Length-1)])
        {
            case "lime":saved["workspacePalette"]="lime";saved["appearance"]="dark";saved["accent"]=LimeTheme.Accent;break;
            case "graphite":saved["workspacePalette"]="graphite";saved["appearance"]="dark";saved["accent"]=LimeTheme.FollowPalette;break;
            case "system":saved["appearance"]="system";break;
        }
        saved["onboardingPending"]=false;
        await Save(saved);
        string route=targets[Math.Clamp(target.SelectedIndex,0,targets.Length-1)];
        DispatcherQueue.TryEnqueue(()=>{if(!closed&&!busy&&!modal)Go(route);});
    }
    void NotificationPanel(StackPanel p)
    {
        var eventRows=Stack(6);var count=Hint("");
        p.Children.Add(count);
        p.Children.Add(Hint(L("Recent actions and warnings from this interface session. Notifications do not upload activity or personal file paths.", "أحدث الأحداث والتنبيهات من جلسة الواجهة الحالية. لا تُرفع الأنشطة أو مسارات الملفات الشخصية.")));
        var controls=Row(7);
        var check=Act(L("Check updates","تحقق من التحديثات"),()=>{_=ReleaseNotice(true);},true);
        AutomationProperties.SetAutomationId(check,"Ouzen.Notifications.Check");
        controls.Children.Add(check);
        void Paint()
        {
            count.Text=L($"{qualityEvents.Entries.Count} events · {qualityEvents.Unread} unread",$"{qualityEvents.Entries.Count} أحداث · {qualityEvents.Unread} غير مقروءة");
            eventRows.Children.Clear();
            foreach(var e in qualityEvents.Entries)
            {
                var row=Stack(3);
                row.Children.Add(Txt((e.Kind=="release"?L("Update","تحديث"):e.Kind=="success"?L("Completed","تم"):L("Alert","تنبيه"))+" · "+e.Time.ToLocalTime().ToString("HH:mm"),14,true));
                row.Children.Add(Hint(e.Text));eventRows.Children.Add(Box(row,10));
            }
            if(qualityEvents.Entries.Count==0)eventRows.Children.Add(Hint(L("No session notifications yet.","لا توجد إشعارات لهذه الجلسة بعد.")));
        }
        controls.Children.Add(Act(L("Mark read","تحديد كمقروء"),()=>{qualityEvents.MarkRead();Paint();}));
        controls.Children.Add(Act(L("Clear session","مسح الجلسة"),()=>{qualityEvents.Clear();Paint();}));
        controls.Children.Add(Act(L("Refresh list","تحديث القائمة"),Paint));
        p.Children.Add(Strip(controls));p.Children.Add(eventRows);refreshQualityEvents=Paint;Paint();
    }
    void ChangeLogPanel(StackPanel p)
    {
        p.Children.Add(Txt("Ouzen Desktop "+GitHubInstall.RunningVersion,22,true));
        p.Children.Add(Hint(L("Release notes included with this installation. Online checks only look for official stable releases.", "ملاحظات الإصدار المرفقة بهذه النسخة. يبحث التحقق عبر الإنترنت عن الإصدارات الرسمية المستقرة فقط.")));
        p.Children.Add(Txt("1.15.0",17,true));
        p.Children.Add(Txt(L("Ouzen Glass UI, in-app controls & fixes","تصميم Ouzen Glass، أزرار نافذة مدمجة وإصلاحات"),17,true));
        p.Children.Add(Hint(L("Applied the new Ouzen Glass midnight frosted aesthetic across Home (circular ring gauges, midnight waves, instant Nexus Dock switch), Wallpapers, Widgets, Nexus Dock, PecoFence, File Manager, Themes, Personalization, and Settings. Moved Minimize/Maximize/Close buttons into an in-app borderless TopBar with a centered floating bottom navigation pill dock. Replaced the app emblem with a faceted crystal-glass prism icon, and fixed Widgets rendering/placement/editor bugs and Nexus Dock magnification, reflections, icon caching, edge-bump reveal, and live module timers.", "تطبيق تصميم Ouzen Glass الزجاجي الليلي على جميع الصفحات (الرئيسية بعدّادات حلقية وموجات مضيئة ومفتاح فوري لنيكسوس دوك، الخلفيات، الويدجت، نيكسوس دوك، بيكو فنس، مدير الملفات، الثيمات، التخصيص، والإعدادات). نقل أزرار التصغير والتكبير والإغلاق داخل شريط علوي مدمج مع شريط تنقّل سفلي عائم متمركز. استبدال شعار البرنامج بشعار منشور زجاجي سداسي، وإصلاح مشاكل رسم وترتيب وتحرير الويدجت، وتكبير وانعكاسات وتخزين أيقونات نيكسوس دوك وإظهاره عند الحافة ومؤقتات الوحدات الحيّة.")));
        p.Children.Add(Txt("1.14.0",17,true));
        p.Children.Add(Txt(L("Nexus Dock, bottom navigation & refined UI","نيكسوس دوك، تنقل سفلي وواجهة محدّثة"),17,true));
        p.Children.Add(Hint(L("Replaced the legacy dock with Nexus Dock (7 settings tabs, themes, modules, magnification/bounce/reflection effects, multi-dock support). Moved the main navigation and toolbar to a floating bottom bar. PecoFence now removes Layout Studio and legacy groups and displays its original settings behind a frosted blur until enabled. Wallpapers now support Static and Video only.", "استُبدل الشريط السابق بشريط نيكسوس دوك (7 تبويبات، ثيمات، وحدات، تأثيرات تكبير وارتداد وانعكاس ودعم عدة أشرطة). نُقل التنقل الرئيسي وشريط الأدوات إلى شريط سفلي عائم. أُزيل استديو الترتيب والمجموعات القديمة من بيكو فنس وتظهر إعداداته الأصلية خلف ضبابية زجاجية حتى التفعيل. الخلفيات الآن تدعم الثابت والفيديو فقط.")));
        p.Children.Add(Txt("1.13.0",17,true));
        p.Children.Add(Txt(L("Ouzen Minimal","تصميم أوزن المبسّط"),17,true));
        p.Children.Add(Hint(L("A quieter dark interface, compact navigation and a clearer desktop overview. Advanced appearance choices are grouped, with all existing preferences retained.","واجهة داكنة أهدأ وقائمة مختصرة ونظرة أوضح على سطح المكتب. جُمعت خيارات المظهر المتقدمة مع الاحتفاظ بالتفضيلات الموجودة.")));
        p.Children.Add(Hint(L("99 widget designs · responsive size presets · local calculated prayer times · two live endpoint-peak audio faces. PecoFence now opens in the normal page, and the optional dock looks and control strips use supported Windows actions.", "99 تصميم ويدجت · أحجام متجاوبة · أوقات صلاة محسوبة محليًا · ويدجت صوتية تتفاعل مع ذروة خرج الصوت. يفتح بيكو فنس داخل الصفحة، وتستخدم أنماط الشريط وشرائط التحكم الاختيارية إجراءات ويندوز المدعومة.")));
        p.Children.Add(Txt("1.12.0",17,true));
        p.Children.Add(Txt(L("Unified organizer appearance","مظهر تنظيم موحّد"),17,true));
        p.Children.Add(Hint(L("The original organizer controls are styled inside Ouzen, following the application appearance without replacing the appearance of saved desktop fences.", "إعدادات المنظّم الأصلية تتناسق بصريًا داخل أوزن، دون تغيير مظهر لوحات سطح المكتب المحفوظة.")));
        p.Children.Add(Txt(L("Clearer controls and navigation","قوائم وأزرار أوضح"),17,true));
        p.Children.Add(Hint(L("More consistent spacing, button hierarchy and responsive menu layout across the interface, while retaining the existing navigation and motion settings.", "مسافات متناسقة وتسلسل أوضح للأزرار وقوائم تتكيّف مع حجم النافذة، مع الحفاظ على التنقل وإعدادات الحركة.")));
        p.Children.Add(Txt(L("Neon navigation","إضاءة النيون"),17,true));
        p.Children.Add(Hint(L("Optional neon glow around the active navigation capsule, a tapered traveling wave, and independent intensity and color controls in Appearance. The integrated Organizer follows Ouzen's presentation and name while retaining the original engine attribution and settings.", "إضاءة نيون اختيارية حول زر القائمة المحدد، وذيل متحرك انسيابي، وتحكم مستقل بالشدة واللون في المظهر. يتبع المنظّم المدمج هوية أوزن واسمه مع الحفاظ على إعدادات المحرّك الأصلي وحقوقه.")));
        p.Children.Add(Txt("1.11.0",17,true));
        p.Children.Add(Txt(L("Performance and appearance","الأداء والمظهر"),17,true));
        p.Children.Add(Hint(L("Optional adaptive resource and battery policies, bounded local preview cache, softer page transitions, wave navigation, adaptive glass and customizable card spacing.", "سياسات اختيارية للموارد والبطارية، ذاكرة معاينات محلية محدودة، انتقالات أهدأ، موجة للتنقل، زجاجية متكيّفة وتخصيص مسافات البطاقات.")));
        p.Children.Add(Txt(L("Widget tools","أدوات الويدجت"),17,true));
        p.Children.Add(Hint(L("Weekly weather on request, local appointments, multi-city clocks, reported battery readings, grouped launchers, visual studio reorder and appearance-only widget packs.", "طقس أسبوعي عند الطلب، مواعيد محلية، ساعات مدن، قراءات بطارية من النظام، مشغّلات مجمعة، ترتيب مرئي وحزم مظهر الويدجت فقط.")));
        p.Children.Add(Txt(L("Application dock","شريط التطبيقات"),17,true));
        p.Children.Add(Hint(L("App folders, drag reorder, favorites separated from running apps, search, display-specific styles, label modes and safe window preview. Download progress is available only from explicitly compatible publishers.", "مجلدات تطبيقات، ترتيب بالسحب، فصل المفضلة عن التطبيقات المفتوحة، بحث، مظهر مستقل للشاشة، أوضاع الأسماء ومعاينة آمنة للنوافذ. تقدم التنزيل للتطبيقات المتوافقة التي تنشره صراحةً فقط.")));
        p.Children.Add(Txt(L("Desktop organization","تنظيم سطح المكتب"),17,true));
        p.Children.Add(Hint(L("Original licensed organizer settings are embedded in Ouzen. Review organization suggestions, protect locked groups and use optional scheduled review without moving downloads automatically.", "إعدادات المنظّم الأصلية المرخّصة مدمجة داخل أوزن. راجع اقتراحات التنظيم، احمِ المجموعات المقفلة واستخدم المراجعة المجدولة اختيارياً دون نقل التنزيلات تلقائيًا.")));
        p.Children.Add(Txt(L("Wallpapers and files","الخلفيات والملفات"),17,true));
        p.Children.Add(Hint(L("Timed wallpaper setup, named favorite collections, local previews, duplicate review, bulk rename preview, local color labels, transfer progress and restored sessions.", "خلفيات مجدولة، مجموعات مفضلة مسماة، معاينات محلية، مراجعة المكررات، معاينة إعادة التسمية دفعة واحدة، علامات لونية محلية، تقدم النقل واستعادة الجلسات.")));
        p.Children.Add(Txt(L("Settings and usability","الإعدادات وسهولة الاستخدام"),17,true));
        p.Children.Add(Hint(L("Search across settings, guided setup, independent accessibility and motion controls, notification center, keyboard shortcut extensions and recovery entry.", "بحث شامل في الإعدادات، معالج إعداد، خيارات مستقلة لتسهيل الاستخدام والحركة، مركز إشعارات، اختصارات موسعة ومدخل للاسترداد.")));
        p.Children.Add(Txt("1.10.0",17,true));
        p.Children.Add(Hint(L("Dark lime default, compact top navigation, 87 widget designs, immediate desktop changes, desktop-only dock and automatic update checks.", "ثيم ليموني داكن افتراضي، قوائم علوية، 87 تصميم ويدجت، تطبيق فوري، شريط خاص بسطح المكتب وتحقق تلقائي من التحديثات.")));
        p.Children.Add(Act(L("Official release history","سجل الإصدارات الرسمي"),()=>Open("https://github.com/osama2005/Ouzen-Desktop/releases")));
    }
}
