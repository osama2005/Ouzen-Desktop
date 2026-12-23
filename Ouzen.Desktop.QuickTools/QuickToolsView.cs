using Microsoft.UI.Xaml.Automation;
namespace Ouzen;

internal sealed partial class MainWindow
{
    readonly SessionClipboard quickClipboard=new();
    readonly QuickFocusSession quickFocus=new();
    DispatcherTimer? quickFocusTick;
    TextBlock? quickFocusText;
    Flyout? quickToolsFlyout;
    bool quickToolsClosedHook;
    string quickToolsTab="system";
    bool QuickFocusQuiet=>quickFocus.QuietActive;

    Button QuickToolsButton()
    {
        var b=IconBtn("\uE713",L("Quick tools","أدوات سريعة"),()=>{});
        b.Click += (_,_)=>OpenQuickTools(b);
        AutomationProperties.SetAutomationId(b,"Ouzen.QuickTools.Open");
        return b;
    }
    void OpenQuickTools(FrameworkElement anchor)
    {
        if(closed||busy||modal||!ready)return;
        quickToolsFlyout?.Hide();
        if(!quickToolsClosedHook){
            quickToolsClosedHook=true;
            Closed+=(_,_)=>{
                quickToolsFlyout?.Hide();quickClipboard.Disable();quickFocus.Stop();
                quickFocusTick?.Stop();quickFocusText=null;
            };
        }
        var container=Stack(10);container.FlowDirection=Reading;
        var tabs=Stack(5);var panel=Stack(10);
        container.Children.Add(Txt(L("Quick tools","أدوات سريعة"),20,true));
        container.Children.Add(tabs);
        container.Children.Add(panel);
        var fly=new Flyout{Content=new ScrollViewer{Content=container,MaxHeight=Math.Max(220,root.ActualHeight-140),
            Width=Math.Clamp(root.ActualWidth*.44,300,470),VerticalScrollBarVisibility=ScrollBarVisibility.Auto},
            Placement=FlyoutPlacementMode.Bottom};
        quickToolsFlyout=fly;
        void render()
        {
            if(quickToolsFlyout!=fly)return;
            quickFocusText=null; tabs.Children.Clear();panel.Children.Clear();
            var options=new (string id,string en,string ar)[]{("system","System","النظام"),("clipboard","Clipboard","الحافظة"),("notes","Notes & tasks","ملاحظات ومهام"),("focus","Focus","تركيز")};
            tabs.Children.Add(Across(options.Select(o=>(UIElement)Act(L(o.en,o.ar),()=>{quickToolsTab=o.id;render();},quickToolsTab==o.id)),2,5));
            switch(quickToolsTab){
                case "clipboard":DrawQuickClipboard(panel,render);break;
                case "notes":DrawQuickNotes(panel,render);break;
                case "focus":DrawQuickFocus(panel);break;
                default:DrawQuickSystem(panel);break;
            }
        }
        fly.Closed+=(_,_)=>{if(quickToolsFlyout==fly){quickToolsFlyout=null;quickFocusText=null;}container.Children.Clear();};
        render();fly.ShowAt(anchor);
    }
    void DrawQuickSystem(StackPanel p)
    {
        var a=QuickSystemActions.GetAudio();
        var audioLabel=Hint(a is null?L("Default audio endpoint unavailable","مخرج الصوت الافتراضي غير متاح"):
            L($"Volume {a.Value.Percent}% · {(a.Value.Muted?"Muted":"Not muted")}",$"الصوت {a.Value.Percent}% · {(a.Value.Muted?"صامت":"غير صامت")}"));
        p.Children.Add(Txt(L("Default output volume","صوت مخرج التشغيل الافتراضي"),16,true));
        p.Children.Add(audioLabel);
        if(a is not null){
            var volume=new Slider{Minimum=0,Maximum=100,StepFrequency=1,Value=a.Value.Percent};
            AutomationProperties.SetName(volume,L("Master volume","مستوى الصوت الرئيسي"));
            var mute=new CheckBox{Content=L("Mute","كتم"),IsChecked=a.Value.Muted};
            p.Children.Add(volume);p.Children.Add(mute);
            p.Children.Add(Act(L("Apply sound","تطبيق الصوت"),()=>{
                bool ok=QuickSystemActions.ApplyAudio(a.Value.DeviceId,(int)volume.Value,mute.IsChecked==true);
                var real=QuickSystemActions.GetAudio();
                audioLabel.Text=real is null||!ok?L("Could not apply or output changed; reopen this panel or use Windows sound settings","تعذّر التطبيق أو تغيّر المخرج؛ أعد فتح اللوحة أو إعدادات الصوت"):
                    L($"Read back: {real.Value.Percent}% · {(real.Value.Muted?"Muted":"Not muted")}",$"القراءة الفعلية: {real.Value.Percent}% · {(real.Value.Muted?"صامت":"غير صامت")}");
            },true));
        }
        p.Children.Add(Act(L("Windows sound settings","إعدادات الصوت في ويندوز"),()=>Open("ms-settings:sound")));

        p.Children.Add(Txt(L("Display brightness","سطوع الشاشة"),16,true));
        var brightnessLabel=Hint(L("Read current display brightness when requested.","اقرأ سطوع الشاشة الحالية عند الطلب."));
        p.Children.Add(brightnessLabel);
        var brightness=new Slider{Minimum=0,Maximum=100,Value=50,IsEnabled=false};
        AutomationProperties.SetName(brightness,L("Current display brightness percent","نسبة سطوع الشاشة الحالية"));
        p.Children.Add(brightness);
        var apply=MakeButton(L("Apply brightness","تطبيق السطوع"),true,null);
        apply.IsEnabled=false;
        var read=MakeButton(L("Read brightness","قراءة السطوع"),false,null);
        bool changing=false; nint lastDisplay=0;
        async Task ChangeBrightness(bool write)
        {
            if(changing||closed)return;
            changing=true;read.IsEnabled=false;apply.IsEnabled=false;brightness.IsEnabled=false;
            try{
                brightnessLabel.Text=L("Reading display…","قراءة الشاشة…");
                var display=QuickSystemActions.DisplayFor(hwnd);
                if(write&&display!=lastDisplay){lastDisplay=0;brightnessLabel.Text=L("Display changed. Read again before applying.","تغيّرت الشاشة. اقرأ السطوع مجددًا قبل التطبيق.");return;}
                int? value=write?await QuickSystemActions.WriteBrightness(display,(int)brightness.Value):await QuickSystemActions.ReadBrightness(display);
                lastDisplay=value.HasValue?display:0;
                if(closed)return;
                if(value is int v){brightness.Value=v;brightness.IsEnabled=true;apply.IsEnabled=true;brightnessLabel.Text=L($"Read back: {v}%",$"القراءة الفعلية: {v}%");}
                else brightnessLabel.Text=L("Direct control unavailable for this display. Use Windows display settings.","التحكم المباشر غير متاح لهذه الشاشة. استخدم إعدادات العرض في ويندوز.");
            }finally{read.IsEnabled=true;changing=false;}
        }
        read.Click+=async(_,_)=>await ChangeBrightness(false);
        apply.Click+=async(_,_)=>await ChangeBrightness(true);
        p.Children.Add(Across(new UIElement[]{read,apply},2));
        p.Children.Add(Hint(L("Direct control is available only on single DDC/CI-compatible displays. Some internal/virtual displays need Windows settings.","التحكم المباشر للشاشات الفردية المتوافقة مع DDC/CI فقط. الشاشات الداخلية أو الافتراضية قد تحتاج إعدادات ويندوز.")));
        p.Children.Add(Act(L("Windows display settings","إعدادات العرض في ويندوز"),()=>Open("ms-settings:display")));
        p.Children.Add(Txt(L("Network status","حالة الشبكة"),16,true));
        var network=Hint("");
        void Status()=>network.Text=QuickSystemActions.NetworkAvailable() switch{
            true=>L("Local network interface is available. Internet access is not tested.","توجد واجهة شبكة محلية؛ لم يُفحص اتصال الإنترنت."),
            false=>L("No available local network interface.","لا توجد واجهة شبكة محلية متاحة."),
            _=>L("Network status unavailable.","حالة الشبكة غير متاحة.")};
        Status();p.Children.Add(network);p.Children.Add(Act(L("Refresh network status","تحديث حالة الشبكة"),Status));
        p.Children.Add(Act(L("Windows network settings","إعدادات الشبكة في ويندوز"),()=>Open("ms-settings:network-status")));
    }
    void DrawQuickClipboard(StackPanel p,Action render)
    {
        p.Children.Add(Hint(L("Off by default. No automatic capture or disk/network history. Items and pins are cleared when this editor closes or you disable the tool. Never capture passwords or recovery codes.","معطّلة افتراضيًا. لا التقاط تلقائي أو سجل على القرص أو الشبكة. تُمسح العناصر والمثبّتة عند إغلاق المحرّر أو تعطيل الأداة. لا تلتقط كلمات المرور أو رموز الاسترداد.")));
        if(!quickClipboard.Enabled){p.Children.Add(Act(L("Enable session clipboard","تفعيل حافظة الجلسة"),()=>{quickClipboard.Enable();render();},true));return;}
        var captureConsent=new CheckBox{Content=L("Current clipboard text is safe to keep in this session","نص الحافظة الحالي آمن للحفظ في هذه الجلسة"),IsChecked=false};
        // Explicit opt-in plus per-capture confirmation; no secret heuristics claim.
        p.Children.Add(captureConsent);
        var capture=Act(L("Capture current text","التقاط النص الحالي"),()=>{
            if(captureConsent.IsChecked!=true)return;
            var v=QuickSystemActions.ReadClipboard(hwnd);
            if(v is not null&&quickClipboard.Add(v))render();
            else Warn(L("No supported text, too long, clipboard in use, or all slots pinned.","لا يوجد نص مدعوم، أو النص طويل، أو الحافظة مشغولة، أو كل الخانات مثبتة."));
        },true);
        capture.IsEnabled=false;captureConsent.Checked+=(_,_)=>capture.IsEnabled=true;captureConsent.Unchecked+=(_,_)=>capture.IsEnabled=false;p.Children.Add(capture);
        p.Children.Add(Across(new UIElement[]{Act(L("Clear all","مسح الكل"),()=>{quickClipboard.Clear();render();}),Act(L("Disable & erase","تعطيل ومسح"),()=>{quickClipboard.Disable();render();})},2));
        p.Children.Add(Hint(L($"{quickClipboard.Entries.Count}/{SessionClipboard.MaxItems} entries · up to {SessionClipboard.MaxChars} characters per text",$"{quickClipboard.Entries.Count}/{SessionClipboard.MaxItems} عنصرًا · حتى {SessionClipboard.MaxChars} حرف لكل نص")));
        int i=0;
        foreach(var entry in quickClipboard.Entries.ToArray()){
            var block=Stack(5);var preview=Txt(L($"Item {++i}: {entry.Text.Length} characters",$"عنصر {i}: {entry.Text.Length} حرف"),14,true,null,true);
            block.Children.Add(preview);
            var reveal=Act(L("Reveal","إظهار"),()=>{preview.Text=entry.Text;});block.Children.Add(reveal);
            block.Children.Add(Across(new UIElement[]{
                Act(L("Copy back","نسخ مجددًا"),()=>{
                    try{
                        var data=new DataPackage();data.SetText(entry.Text);
                        var options=new ClipboardContentOptions{IsAllowedInHistory=false,IsRoamable=false};
                        if(!Clipboard.SetContentWithOptions(data,options))Warn(L("Clipboard copy was rejected.","تعذّر النسخ إلى الحافظة."));
                    }catch{Warn(L("Clipboard unavailable.","الحافظة غير متاحة."));}
                }),
                Act(entry.Pinned?L("Unpin","إلغاء التثبيت"):L("Pin for session","تثبيت للجلسة"),()=>{quickClipboard.Pin(entry.Id);render();}),
                Act(L("Remove","إزالة"),()=>{quickClipboard.Remove(entry.Id);render();})
            },2));
            p.Children.Add(Box(block,10));
        }
    }

    static IEnumerable<Obj> QuickNotesFrom(Obj data)=>
        (data["widgets"] as Arr??new Arr()).OfType<Obj>().Where(x=>x.S("type") is "notes" or "todo");
    void DrawQuickNotes(StackPanel p,Action render)
    {
        p.Children.Add(Hint(L("This panel edits the same saved desktop notes and to-do widgets, including hidden ones; no second notes database. Choose a card, edit, then Save. New cards start hidden.","تعدل اللوحة نفس ملاحظات ومهام ويدجت سطح المكتب المحفوظة، بما فيها المخفية؛ لا توجد قاعدة ملاحظات ثانية. اختر بطاقة وعدّلها ثم احفظ. البطاقات الجديدة مخفية بدايةً.")));
        var list=QuickNotesFrom(S).ToArray();
        var options=new ComboBox{PlaceholderText=L("Choose a note or task list","اختر ملاحظة أو قائمة مهام"),HorizontalAlignment=HorizontalAlignment.Stretch};
        foreach(var n in list) options.Items.Add(n.S("name",n.S("type"))+(n.B("enabled")?"":L(" (hidden)"," (مخفية)")));
        var editor=Stack(6);p.Children.Add(options);p.Children.Add(editor);
        var status=Hint("");p.Children.Add(status);
        bool saving=false;
        void Choose()
        {
            editor.Children.Clear(); int idx=options.SelectedIndex;
            if(idx<0||idx>=list.Length)return;
            var original=list[idx];string id=original.S("id"),before=original.S("text"),type=original.S("type");
            // Configure multiline and length before assigning stored content.
            var field=new TextBox{AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,MinHeight=100,MaxLength=Math.Max(8192,before.Length)};
            field.Text=before;
            AutomationProperties.SetName(field,L("Saved note or tasks","الملاحظة أو المهام المحفوظة"));
            editor.Children.Add(field);
            if(type=="todo"){
                editor.Children.Add(Hint(L("One task per line. [x] marks done. The same check mark is used on the desktop widget.","مهمة في كل سطر. [x] تعني منجزة. نفس العلامة تُستخدم في ويدجت سطح المكتب.")));
                var index=new NumberBox{Minimum=1,Maximum=Math.Max(1,QuickTaskLines.Count(before)),Value=1,SpinButtonPlacementMode=NumberBoxSpinButtonPlacementMode.Inline};
                AutomationProperties.SetName(index,L("Task line","سطر المهمة"));
                AutomationProperties.SetAutomationId(index,"Ouzen.QuickTasks.Line");
                field.TextChanged+=(_,_)=>{index.Maximum=Math.Max(1,QuickTaskLines.Count(field.Text));};
                editor.Children.Add(index);editor.Children.Add(Act(L("Toggle selected task line","تبديل حالة سطر المهمة"),()=>{if(double.IsFinite(index.Value))field.Text=QuickTaskLines.Toggle(field.Text,(int)index.Value-1);}));
            }
            var save=MakeButton(L("Save this card","حفظ هذه البطاقة"),true,null);
            save.Click+=async(_,_)=>{
                if(saving||closed)return;saving=true;save.IsEnabled=false;
                try{
                    await vm.Read();var fresh=S.Copy();
                    var target=QuickNotesFrom(fresh).SingleOrDefault(x=>x.S("id")==id&&x.S("type")==type);
                    if(target is null||target.S("text")!=before){status.Text=L("Card changed elsewhere. Reopen the panel before saving.","تغيرت البطاقة من مكان آخر. أعد فتح اللوحة قبل الحفظ.");return;}
                    // Preserve notes as entered, but tasks share a native LF-only list model.
                    string savedText=type=="todo"?QuickTaskLines.Normalize(field.Text):field.Text;
                    target["text"]=savedText;await Save(fresh,false);
                    if(QuickNotesFrom(S).SingleOrDefault(x=>x.S("id")==id)?.S("text")!=savedText)throw new InvalidOperationException();
                    render();
                }catch{status.Text=L("Save failed; card was not confirmed saved.","تعذّر الحفظ؛ لم يتم تأكيد حفظ البطاقة.");}
                finally{saving=false;save.IsEnabled=true;}
            };
            editor.Children.Add(save);
        }
        options.SelectionChanged+=(_,_)=>Choose();if(list.Length>0)options.SelectedIndex=0;
        var title=new TextBox{PlaceholderText=L("New card name","اسم البطاقة الجديدة"),MaxLength=100};p.Children.Add(title);
        async Task Add(string type){
            if(saving||closed)return;
            if(string.IsNullOrWhiteSpace(title.Text)){status.Text=L("Enter a name first.","أدخل اسمًا أولًا.");return;}
            saving=true;
            try{
                await vm.Read();var fresh=S.Copy();
                if(QuickNotesFrom(fresh).Count()>=50){status.Text=L("Maximum 50 quick note/task cards.","الحد الأقصى 50 بطاقة ملاحظات ومهام.");return;}
                var id=Access.Id();
                fresh.A("widgets").Add(new Obj{{"id",id},{"type",type},{"name",title.Text.Trim()},{"text",""},{"enabled",false},{"x",32},{"y",40},{"size",15},{"width",292},{"height",246},{"items",new Arr()},{"face","studio"},{"night",!light},{"radius",22},{"font","Harmattan"},{"opacity",100},{"title",true}});
                await Save(fresh,false);
                if(!QuickNotesFrom(S).Any(x=>x.S("id")==id))throw new InvalidOperationException();
                render();
            }catch{status.Text=L("Creation failed; no new card confirmed.","تعذّر الإنشاء؛ لم يتم تأكيد إضافة بطاقة.");}
            finally{saving=false;}
        }
        var newNote=MakeButton(L("New note","ملاحظة جديدة"),false,null);newNote.Click+=async(_,_)=>await Add("notes");
        var newTask=MakeButton(L("New tasks","مهام جديدة"),false,null);newTask.Click+=async(_,_)=>await Add("todo");
        p.Children.Add(Across(new UIElement[]{newNote,newTask},2));
    }
    void DrawQuickFocus(StackPanel p)
    {
        p.Children.Add(Hint(L("Timer runs while the full editor stays open, even with this panel closed. Quiet mode suppresses Ouzen navigation sounds only; Windows notifications are unchanged.","يعمل المؤقت طالما المحرّر الكامل مفتوحًا ولو أغلقت اللوحة. الهدوء يكتم أصوات التنقل في أوزن فقط؛ إشعارات ويندوز لا تتغير.")));
        var duration=new NumberBox{Header=L("Minutes","الدقائق"),Minimum=1,Maximum=180,Value=25,SpinButtonPlacementMode=NumberBoxSpinButtonPlacementMode.Inline};
        var quietBox=new CheckBox{Content=L("Quiet Ouzen navigation during focus","كتم أصوات تنقل أوزن أثناء التركيز"),IsChecked=quickFocus.Quiet};
        p.Children.Add(duration);p.Children.Add(quietBox);
        quickFocusText=Txt("",28,true,null,true);p.Children.Add(quickFocusText);
        void update(){
            if(quickFocusText is not null){var remaining=quickFocus.Remaining;quickFocusText.Text=$"{(int)remaining.TotalHours:00}:{remaining.Minutes:00}:{remaining.Seconds:00}";}
        }
        quickFocusTick??=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
        quickFocusTick.Tick-=QuickFocusTick;
        quickFocusTick.Tick+=QuickFocusTick;
        p.Children.Add(Across(new UIElement[]{
            Act(L("Start new","بدء جديد"),()=>{
                if(!double.IsFinite(duration.Value)||duration.Value<1||duration.Value>180)return;
                quickFocus.Start((int)duration.Value,quietBox.IsChecked==true);quickFocusTick.Start();update();
            },true),
            Act(L("Pause / resume","إيقاف مؤقت / استئناف"),()=>{
                if(quickFocus.Running&&quickFocus.Remaining==TimeSpan.Zero){QuickFocusTick(null,null);update();return;}
                if(quickFocus.Running){quickFocus.Pause();quickFocusTick.Stop();}
                else if(quickFocus.Remaining>TimeSpan.Zero){quickFocus.Resume();quickFocusTick.Start();}
                update();
            }),
            Act(L("Stop","إيقاف"),()=>{quickFocus.Stop();quickFocusTick.Stop();update();})
        },2));
        p.Children.Add(Act(L("Windows notification / Do Not Disturb settings","إعدادات الإشعارات وعدم الإزعاج في ويندوز"),()=>Open("ms-settings:notifications")));
        update();
    }
    void QuickFocusTick(object? sender,object? args)
    {
        if(quickFocus.FinishIfDue()){
            quickFocusTick?.Stop();Warn(L("Focus session complete.","انتهت جلسة التركيز."),true);
        }
        if(quickFocusText is not null){
            var remain=quickFocus.Remaining;
            quickFocusText.Text=$"{(int)remain.TotalHours:00}:{remain.Minutes:00}:{remain.Seconds:00}";
        }
    }
}
