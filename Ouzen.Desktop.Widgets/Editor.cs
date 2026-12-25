namespace Ouzen;

internal sealed partial class MainWindow
{
    readonly Stack<Obj> undo = new(), redo = new();
    string selectedId = "";
    string Kind => "widgets";
    static readonly (string id, string en, string ar, string glyph)[] Widgets = [
    ("weeklyweather","Seven-day weather","طقس سبعة أيام","\uE753"),("appointments","Local calendar and appointments","تقويم ومواعيد محلية","\uE787"),
    ("worldcities","Multi-city clocks","ساعات مدن متعددة","\uE774"),("powerdetail","Battery power and runtime","طاقة البطارية ووقت التشغيل","\uE850"),
    ("launchergroup","Grouped shortcuts","مجموعة اختصارات","\uE8A7"),
    ("dayprogress","Day progress","تقدّم اليوم","\uE916"),("yearprogress","Year progress","تقدّم السنة","\uE787"),
    ("vertical","Vertical clock","ساعة عمودية","\uE823"),("compass","Pointer compass","بوصلة المؤشر","\uE707"),
    ("week","Week planner","تقويم الأسبوع","\uE8BF"),("planner","Date and month","تاريخ وتقويم","\uE787"),
    ("forecast","Hourly forecast","توقّعات الساعات","\uE753"),("steps","Steps · manual","الخطوات · يدوي","\uE7FC"),
    ("meeting","Next appointment","الموعد القادم","\uE823"),("agenda","Today’s agenda","جدول اليوم","\uE9D5"),
    ("clock","Digital clock","ساعة رقمية","\uE823"),("analog","Analog clock","ساعة عقارب","\uE121"),("date","Date","التاريخ","\uE787"),("calendar","Calendar","التقويم","\uE8BF"),
 ("weather","Weather","الطقس","\uE706"),("cpu","CPU usage","المعالج","\uE950"),("gpu","GPU usage","معالج الرسوميات","\uE7F4"),("ram","Memory","الذاكرة","\uE964"),
 ("storage","Storage","التخزين","\uEDA2"),("network","Network speed","سرعة الشبكة","\uE968"),("battery","Battery","البطارية","\uE850"),
 ("temperature","Temperature","الحرارة","\uE9CA"),("fps","FPS","إطارات الألعاب","\uE7FC"),("music","Music player","مشغل موسيقى","\uE8D6"),("media","Media controls","التحكم بالوسائط","\uE768"),
 ("notes","Notes","ملاحظات","\uE70B"),("todo","To-do list","المهام","\uE9D5"),("countdown","Countdown","عدّ تنازلي","\uE823"),("pomodoro","Pomodoro","مؤقت التركيز","\uE91E"),
 ("stopwatch","Stopwatch","ساعة إيقاف","\uE916"),("launcher","Quick launcher","اختصار سريع","\uE8A7"),("photo","Photo frame","إطار صورة","\uEB9F"),
 ("uptime","Uptime","وقت تشغيل النظام","\uE7E8"),("volume","Volume","الصوت","\uE767"),("clipboard","Clipboard preview","معاينة الحافظة","\uE77F"),
 ("recycle","Recycle Bin","سلة المحذوفات","\uE74D"),("disk","Disk I/O","قراءة وكتابة القرص","\uE958"),("text","Custom text","نص مخصص","\uE8D2"),
 ("world","World clock","ساعة عالمية","\uE774"),("actions","System actions","قفل وإعدادات وملفات","\uE713")];
    static readonly string[] Styles = ["minimal", "classic", "modern", "transparent", "glass", "compact", "outline", "solid"];
    static readonly string[] Swatches = ["#222630", "#080808", "#F8F8F8", "#132943", "#131822", "#526879", "#252932", "#25121D", "#EAF1FB", "#342042", "#25272D", "#D96B24", "#ECA2B8"];
    Obj? CurrentPanel() => S.A(Kind).OfType<Obj>().FirstOrDefault(x => x.S("id") == selectedId);
    async Task Mutate(Action<Arr> change) => await MutateWidgetState((_, arr) => change(arr));
    async Task MutateWidgetState(Action<Obj, Arr> change)
    {
        var previous = S.Copy();
        try
        {
            var fresh = S.Copy();
            change(fresh, fresh.A(Kind));
            await Save(fresh, false);
        }
        catch (Exception e) when (e.Message.Contains("changed on the desktop", StringComparison.OrdinalIgnoreCase) || e.Message.Contains("تغيّرت الإعدادات من سطح المكتب", StringComparison.Ordinal))
        {
            await vm.Read();
            previous = S.Copy();
            var fresh = S.Copy();
            change(fresh, fresh.A(Kind));
            await Save(fresh, false);
        }
        undo.Push(previous);
        redo.Clear();
        Draw();
    }
    async Task Step(Stack<Obj> from, Stack<Obj> to)
    {
        if (from.Count == 0)
            return;
        var previous = S.Copy();
        await Save(from.Peek(), false);
        from.Pop();
        to.Push(previous);
        Draw();
    }
    async Task CreatePanel(string type, string name)
    {
        int n = S.A(Kind).Count;
        var v = new Obj{{"id",Access.Id()},{"type",type},{"name",name},{"enabled",true},{"x",32+n%4*32},{"y",40+n%6*50},
   {"size",type switch{"calendar"=>15,"clock"=>36,"notes" or "todo" or "storage" or "clipboard" or "weather"=>15,_=>21}},
   {"width",type=="calendar"?280:292},{"height",type switch{"calendar"=>236,"notes" or "todo" or "group" or "photo" or "analog"=>246,_=>120}},{"items",new Arr()}};
        if(Kind=="widgets"){
            v["face"]=dotFace?"dots":"studio"; v["night"]=cardDark??!light;
            if(type is "clock" or "world")v["seconds"]=false;
            v["radius"]=22;v["font"]="Harmattan";v["opacity"]=100;
            v["title"]=type is not ("vertical" or "clock" or "analog" or "compass" or "dayprogress" or "yearprogress" or "date" or "planner" or "calendar" or "week");
            (int cw,int ch)=type switch{
                "dayprogress"=>(188,156),"yearprogress"=>(244,244),"steps"=>(184,160),"vertical"=>(104,208),
                "analog" or "compass"=>(184,184),"date"=>(150,154),"agenda"=>(334,222),
                "clock"=>(310,153),"week"=>(332,146),"planner"=>(405,214),"calendar"=>(280,248),
                "forecast"=>(385,163),"weather"=>(246,160),_=>(v.I("width"),Math.Max(v.I("height"),146))};
            v["width"]=cw;v["height"]=ch;
            TuneAdvancedWidget(v,type);
            if(type is "dayprogress" or "yearprogress" or "calendar" or "week" or "planner" or "date")v["refresh"]=45;
            if(LiveDesign(type)){
                v["face"]="live";v["title"]=false;
                bool wide=WideLiveDesign(type);
                v["width"]=wide?320:208;v["height"]=wide?136:208;
                if(CollectionWidgetDesigns.Is(type)){
                    var dimensions=CollectionWidgetDesigns.Size(type);
                    v["width"]=dimensions.width;v["height"]=dimensions.height;
                    v["style"]="solid";v["island"]=CollectionWidgetDesigns.Island(type);
                    v["clock12"]=false;v["seconds"]=false;
                    if(CollectionWidgetDesigns.Timer(type))v["minutes"]=CollectionWidgetDesigns.Minutes(type);
                    if(type=="ref_water_color"){v["amount"]=0;v["goal"]=2000;}
                    if(type is "ref_mono_date" or "ref_week_ribbon")v["refresh"]=30;
                }
                if(ArabicDesign(type)){
                    v["style"]="glass";v["arabicDigits"]=true;
                    v["clock12"]=false;v["seconds"]=false;
                    v["refresh"]=ArabicClockDesign(type)?1:30;
                    if(type=="arabic_prayer"){v["height"]=208;v["prayerConfigured"]=false;v["prayerMethod"]="mwl";v["prayerAsr"]="standard";}
                }
                if(type=="water"){v["amount"]=0;v["goal"]=2000;}
                if(type is "focus" or "glassfocus")v["minutes"]=25;
                if(type=="cells")v["refresh"]=5;
            }
            if(type=="steps"){v["count"]=0;v["goal"]=10000;}
            if(type=="meeting"){
                var what=await Prompt(L("Appointment title","عنوان الموعد"));
                if(what==null)return;
                v["text"]=what;
                v["until"]=DateTimeOffset.Now.AddHours(1).ToUnixTimeSeconds().ToString();
            }
        }
        if (type == "clipboard" && !await Confirm(L("Show the first 160 characters of your clipboard on the desktop? Anyone looking at the screen can see it.", "عرض أول 160 حرفًا من الحافظة على سطح المكتب؟ قد يراها أي شخص ينظر للشاشة.")))
            return;
        if (type is "photo" or "music" or "launcher")
        {
            string[] ext = type == "photo" ? [".jpg", ".jpeg", ".bmp", ".png", ".webp"] : type == "music" ? [".mp3", ".wav"] : ["*"];
            var file = (await Pick(false, ext)).FirstOrDefault();
            if (file == null)
                return;
            v["file"] = file.Path;
        }
        if (type == "countdown")
            v["until"] = DateTimeOffset.Now.AddHours(1).ToUnixTimeSeconds().ToString();
        if ((type is "weather" or "forecast") && !await Weather(v))
            return;
        if (type is "text" or "notes" or "todo" or "agenda")
        {
            var p = Stack();
            var t = Field(p, L("Text · one task per line", "النص، كل مهمة في سطر"), "", true);
            if (!await Dialog(name, p, L("Create", "إنشاء")))
                return;
            v["text"] = t.Text;
        }
        widgetEditor=true;scroll.ChangeView(null,0,null,true);
        selectedId = v.S("id");
        await MutateWidgetState((state, a) => { state["pauseWidgets"] = false; a.Add(v); });
        if (vm.Safe || vm.Active is "gaming" or "minimal")
            Warn(L("Widget saved, but the current mode hides desktop widgets. Switch profile or leave Safe mode to show it.",
                "حُفظ الويدجت، لكن الوضع الحالي يخفي ويدجت سطح المكتب. بدّل الوضع أو أوقف الوضع الآمن لإظهاره."));
    }
    async Task<bool> Weather(Obj obj)
    {
        var p = Stack();
        p.Children.Add(Hint(L("Fetch a snapshot from Open-Meteo. Only the coordinates you enter go to this provider. The snapshot stays local until you refresh.", "جلب قراءة من Open-Meteo باستخدام الإحداثيات التي تدخلها. تبقى القراءة محلية حتى تطلب تحديثها.")));
        var lat = Field(p, L("Latitude", "خط العرض"), obj.S("lat"));
        var lon = Field(p, L("Longitude", "خط الطول"), obj.S("lon"));
        if (!await Dialog(L("Weather", "الطقس"), p, L("Fetch", "جلب")))
            return false;
        double Parse(string s, int limit)
        {
            if (!double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) || !double.IsFinite(n) || Math.Abs(n) > limit)
                throw new InvalidDataException("Coordinates");
            return n;
        }
        var a = Parse(lat.Text, 90);
        var b = Parse(lon.Text, 180);
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };
        var url = FormattableString.Invariant($"https://api.open-meteo.com/v1/forecast?latitude={a:F3}&longitude={b:F3}&current=temperature_2m,weather_code&hourly=temperature_2m&forecast_hours=6&timezone=auto");
        var data = Node.Parse(await http.GetStringAsync(url))!;
        obj["text"] = $"{data["current"]!["temperature_2m"]} °C   ·   {DateTime.Now:g}\nOpen-Meteo";
        obj["code"]=data["current"]?["weather_code"]?.GetValue<int>()??-1;
        var hourly=data["hourly"]!;
        obj["hours"]=string.Join("    ",Enumerable.Range(0,Math.Min(6,hourly["time"]!.AsArray().Count)).Select(n=>$"{hourly["time"]![n]!.ToString()[11..13]}h {hourly["temperature_2m"]![n]}°"));
        obj["lat"] = lat.Text;
        obj["lon"] = lon.Text;
        return true;
    }
    void Panels()
    {
        var array=S.A(Kind);
        var active=CurrentPanel()??array.OfType<Obj>().FirstOrDefault();
        if(!widgetEditor)
        {
            WidgetLibrary();
            return;
        }
        WidgetSections(true,array.OfType<Obj>().Count());
        if(active==null)
        {
            selectedId="";
            if(undo.Count>0||redo.Count>0)
            {
                var emptyBar=new List<UIElement>();
                if(undo.Count>0)emptyBar.Add(IconBtn("\uE7A7",L("Undo","تراجع"),()=>Run(()=>Step(undo,redo))));
                if(redo.Count>0)emptyBar.Add(IconBtn("\uE7A6",L("Redo","إعادة"),()=>Run(()=>Step(redo,undo))));
                heading.Children.Add(Strip(emptyBar.ToArray()));
            }
            var empty=Section(L("My widgets","الويدجت المضافة"),
                L("No widgets have been added yet. Open the library to choose a design.",
                  "لم تضف أي ويدجت بعد. افتح المكتبة لاختيار تصميم."));
            ButtonFull(empty,L("Browse widget library","تصفّح مكتبة الويدجت"),()=>{
                widgetEditor=false;tab="0";JumpTop();return Task.CompletedTask;
            },true,"\uE710");
            return;
        }
        selectedId=active.S("id");
        var bar=new List<UIElement>();
        bar.Add(Act(L("Add widget","إضافة ويدجت"),()=>{widgetEditor=false;tab="0";JumpTop();},true,"\uE710"));
        var back=IconBtn("\uE7A7",L("Undo","تراجع"),()=>Run(()=>Step(undo,redo)));
        back.IsEnabled=undo.Count>0;
        var next=IconBtn("\uE7A6",L("Redo","إعادة"),()=>Run(()=>Step(redo,undo)));
        next.IsEnabled=redo.Count>0;
        bar.Add(back);bar.Add(next);
        int i=array.IndexOf(active);
        var names=array.OfType<Obj>().Select((a,k)=>$"{k+1}  ·  "+a.S("name")).ToArray();
        var pick=new ComboBox{Width=157,ItemsSource=names,SelectedIndex=i};
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(pick,"Ouzen.Widgets.ActivePanel");
        pick.SelectionChanged+=(_,_)=>{if(!rendering && pick.SelectedIndex>=0 && pick.SelectedIndex<array.Count)
            {selectedId=array[pick.SelectedIndex]!.AsObject().S("id"); Draw();}};
        bar.Add(pick);
        string targetId = active.S("id");
        bar.Add(IconBtn(active.B("enabled",true)?"\uE7B3":"\uED1A",active.B("enabled",true)?L("Hide","إخفاء"):L("Show","إظهار"),()=>Run(()=>MutateWidgetState((state,a)=>{
            var item=a.OfType<Obj>().FirstOrDefault(w=>w.S("id")==targetId);
            if(item==null)return;
            bool nextEnabled=!item.B("enabled",true);
            item["enabled"]=nextEnabled;
            if(nextEnabled)state["pauseWidgets"]=false;
        }))));
        bar.Add(IconBtn(active.B("locked")?"\uE785":"\uE72E",active.B("locked")?L("Unlock","إلغاء القفل"):L("Lock","قفل"),()=>Run(()=>Mutate(a=>{
            var item=a.OfType<Obj>().FirstOrDefault(w=>w.S("id")==targetId);
            if(item!=null)item["locked"]=!item.B("locked");
        }))));
        bar.Add(IconBtn("\uE8C8",L("Duplicate","تكرار"),()=>Run(async()=>{
            var copy=active.Copy();selectedId=Access.Id();copy["id"]=selectedId;copy["x"]=active.I("x")+32;copy["y"]=active.I("y")+32;
            copy["name"]=active.S("name")+" 2";await MutateWidgetState((state,a)=>{state["pauseWidgets"]=false;a.Add(copy);});
        })));
        bar.Add(IconBtn("\uE74D",L("Remove","إزالة"),()=>Run(async()=>{
            if(await Confirm(L("Remove this desktop widget? The original files are preserved.","إزالة الويدجت من سطح المكتب؟ تبقى ملفاتك الأصلية محفوظة.")))
            {
                await Mutate(a=>{
                    var item=a.OfType<Obj>().FirstOrDefault(w=>w.S("id")==targetId);
                    if(item!=null)a.Remove(item);
                });
            }
        })));
        heading.Children.Add(Strip(bar.ToArray()));
        EditPanel(active,false,true);
        InstalledWidgets(active);
        items.Children.Add(Txt(L("Desktop layout","تخطيط سطح المكتب"),17,true));
        items.Children.Add(WidgetStage(active));
        items.Children.Add(Hint(active.B("locked")?L("Unlock to move this widget.","ألغِ القفل لتغيير موقع الويدجت."):
            L("Position and size are saved when you release the pointer. Use Undo to revert.","يُحفظ الموقع والحجم عند إفلات المؤشر. استخدم زر التراجع للعودة.")));
    }
    StackPanel WidgetEditSection(StackPanel owner,string title,bool expanded,string automationId="")
    {
        var content = Stack(8);
        var section = new Expander
        {
            Header = Txt(title,15,true,null,true),
            Content = content,
            IsExpanded = expanded,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch
        };
        ToolTipService.SetToolTip(section,title);
        if(automationId!="")Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(section,automationId);
        owner.Children.Add(section);
        return content;
    }
    void EditPanel(Obj v, bool dock, bool widget)
    {
        var p = Inspect(v.S("name",L("Properties","الخصائص")));
        var inspectorRoot = p;
        if(!v.B("enabled",true))p.Children.Add(Hint(L("Hidden on desktop","مخفي على سطح المكتب")));
        var o = v.Copy();
        int i = S.A(Kind).IndexOf(v);
        string type = o.S("type");
        async Task ApplyDraft()
        {
            if(widget&&type=="arabic_prayer"){
                string city=o.S("prayerCity").Trim();
                string Normalize(string input)=>string.Concat(input.Trim().Select(ch=>ch is >= '٠' and <= '٩'?(char)('0'+ch-'٠'):ch=='٫'?'.':ch=='−'?'-':ch));
                var lat=Normalize(o.S("prayerLat"));var lon=Normalize(o.S("prayerLon"));var offset=Normalize(o.S("prayerOffset"));
                var culture=System.Globalization.CultureInfo.InvariantCulture;
                if(city==""&&lat==""&&lon==""&&offset==""){
                    o["prayerConfigured"]=false;
                    foreach(var field in new[]{"prayerCity","prayerLat","prayerLon","prayerOffset"})o.Remove(field);
                }else if(city.Length is <1 or >80||city.Any(char.IsControl)||
                    !double.TryParse(lat,System.Globalization.NumberStyles.Float,culture,out double latitude)||!double.IsFinite(latitude)||latitude< -89.999||latitude>89.999||
                    !double.TryParse(lon,System.Globalization.NumberStyles.Float,culture,out double longitude)||!double.IsFinite(longitude)||longitude< -180||longitude>180||
                    !int.TryParse(offset,System.Globalization.NumberStyles.Integer,culture,out int minutes)||minutes< -720||minutes>840){
                    Warn(L("Enter city, valid latitude/longitude and UTC offset in minutes, or clear all four fields to disable.","أدخل المدينة والإحداثيات الصحيحة وفارق UTC بالدقائق أو امسح الحقول الأربعة لإيقاف الحساب."));
                    return;
                }else{
                    o["prayerCity"]=city;o["prayerLat"]=latitude;o["prayerLon"]=longitude;o["prayerOffset"]=minutes;o["prayerConfigured"]=true;
                }
            }
            if(widget&&type=="appointments"){
                try{o["appointments"]=AdvancedWidgetLogic.Appointments(o.S("appointments"));}
                catch(InvalidDataException error){Warn(error.Message);return;}
            }
            if(widget)
                await MutateWidgetState((state,arr)=>{if(o.B("enabled",true))state["pauseWidgets"]=false;InstalledWidgetLogic.Apply(arr,v,o);});
            else
                await Mutate(arr=>{var match=arr.OfType<Obj>().FirstOrDefault(w=>w.S("id")==v.S("id"));if(match!=null)arr[arr.IndexOf(match)]=o.Copy();});
            if(widget&&vm.Warning.Length==0)
                Warn(L("Widget updated on desktop.","تم تحديث الويدجت على سطح المكتب."),true);
        }
        if(widget)
        {
            var apply=Btn(L("Apply changes","تطبيق التغييرات"),ApplyDraft,true,"\uE73E");
            apply.HorizontalAlignment=HorizontalAlignment.Stretch;
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(apply,"Ouzen.Widgets.ApplyInstance");
            p.Children.Add(apply);
            WidgetDraftPreview(p,o);
        }
        else ButtonFull(p,L("Apply changes","تطبيق التغييرات"),ApplyDraft,true,"\uE73E");

        if(type=="composition"){
            var studio=Btn(L("Edit composition","تعديل التركيب"),()=>OpenWidgetStudio(v),true,"\uE70F");
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(studio,"Ouzen.Widgets.EditStudio");
            p.Children.Add(studio);
            p.Children.Add(Hint(L("Apply other changes here first. Studio edits this same widget without replacing its appearance or position.", "طبّق التغييرات الأخرى هنا أولًا. يعدّل الاستوديو الويدجت نفسه دون استبدال مظهره أو موقعه.")));
        }
        StackPanel appearance=p, placement=p, content=p, advanced=p;
        NumberBox? presetX=null,presetY=null;
        Action refreshPresets=()=>{};
        Action<string> syncBgColor=_=>{}, syncFgColor=_=>{};
        if(widget){
            appearance=WidgetEditSection(inspectorRoot,L("Appearance","المظهر"),true);
            placement=WidgetEditSection(inspectorRoot,L("Size and position","الحجم والموقع"),false,"Ouzen.Widget.Edit.Placement");
            content=WidgetEditSection(inspectorRoot,L("Content and behavior","المحتوى والتفاعل"),false,"Ouzen.Widget.Edit.Content");
            content.Children.Add(Hint(L("Available options depend on this widget's type.", "تختلف الخيارات المتاحة حسب نوع الويدجت.")));
            advanced=WidgetEditSection(inspectorRoot,L("Advanced","خيارات متقدمة"),false,"Ouzen.Widget.Edit.Advanced");
            p=appearance;
            var themes = new[] {"light", "dark", "system"};
            var currentTheme = o.S("widgetTheme", o.B("night",true) ? "dark" : "light");
            Select(p,L("Widget colors","ألوان البطاقة"),Ar?["فاتح","داكن","حسب ويندوز"]:["Light","Dark","Follow Windows"],
                Math.Max(0,Array.IndexOf(themes,currentTheme)),k=>{
                o["widgetTheme"]=themes[k];
                bool isDark = k == 2 ? !light : k == 1;
                if(k!=2)o["night"]=k==1;
                o["face"]=o.S("face","studio");o.Remove("bg");o.Remove("fg");
                syncBgColor(isDark ? "#20242E" : "#FFFFFF");
                syncFgColor(isDark ? "#F4F5F7" : "#111217");
            });
            // The most-used controls stay together and are visible without
            // expanding placement, content or advanced sections.
            RangeControl(appearance,L("Opacity","نسبة الظهور"),o,"opacity",98,12,100,"%");
            var presetPanel=Stack(4);
            appearance.Children.Add(presetPanel);
            var widthBox=Num(appearance,L("Width","العرض"),o,"width",260,96,1600);
            var heightBox=Num(appearance,L("Height","الارتفاع"),o,"height",120,52,1600);
            bool square=WidgetLayoutLogic.SquareFace(type);
            presetPanel.Children.Add(Txt(square?L("Grid size","حجم الشبكة"):L("Size presets · keep shape","أحجام جاهزة · حفظ الشكل"),14,true));
            presetPanel.Children.Add(Hint(square?L("One, four or nine slots; each cell is 112 DIP plus spacing.","خانة، أربع أو تسع خانات؛ كل خانة ١١٢ بكسل منطقي مع التباعد."):
                L("Sizes retain this widget’s width-to-height ratio. Manual dimensions remain available.","تحافظ الأحجام على نسبة عرض الويدجت لارتفاعه. ويمكن ضبط الحجم يدويًا.")));
            WidgetLayoutLogic.Preset? AllowedPreset(int slots){
                string screenId=o.S("screen");
                var display=vm.Displays.OfType<Obj>().FirstOrDefault(d=>screenId==""?d.B("primary"):d.S("id")==screenId);
                if(display==null)return null;
                int dpi=display.I("dpi",0);
                if(dpi<48||dpi>768)return null;
                int workW=display.I("workWidth",0)*96/dpi,workH=display.I("workHeight",0)*96/dpi;
                return WidgetLayoutLogic.SizePreset(type,slots,o.I("gridGap",12),workW,workH,o.I("width",260),o.I("height",120),
                    o.I("x",32),o.I("y",40),o.B("autoGrid"),o.B("locked"));
            }
            var presetNames=square?new[]{L("Small 1×1","صغير ١×١"),L("Medium 2×2","متوسط ٢×٢"),L("Large 3×3","كبير ٣×٣")}:
                new[]{L("Small","صغير"),L("Medium","متوسط"),L("Large","كبير")};
            var presetButtons=new List<Button>();
            for(int k=0;k<3;k++){
                int slots=k+1;
                var button=Act(presetNames[k],()=>{
                    var fit=AllowedPreset(slots);
                    if(fit is not {} result){Warn(L("This size cannot fit safely; choose another preset or use manual size.","لا يتّسع هذا الحجم بأمان؛ اختر حجماً آخر أو اضبطه يدويًا."));return;}
                    widthBox.Value=result.Width;heightBox.Value=result.Height;
                    if(!o.B("autoGrid")){
                        if(presetX!=null)presetX.Value=result.X;else o["x"]=result.X;
                        if(presetY!=null)presetY.Value=result.Y;else o["y"]=result.Y;
                    }
                    refreshPresets();
                });
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(button,"Ouzen.Widgets.SizePreset."+slots);
                presetButtons.Add(button);
            }
            presetPanel.Children.Add(Across(presetButtons,1,4));
            var presetHint=Hint("");presetPanel.Children.Add(presetHint);
            refreshPresets=()=>{
                for(int k=0;k<3;k++)presetButtons[k].IsEnabled=AllowedPreset(k+1)!=null;
                presetHint.Text=presetButtons.Any(b=>!b.IsEnabled)?L("Unavailable sizes are below this design’s readable minimum or do not fit the selected display.","الأحجام غير المتاحة أصغر من الحد المقروء لهذا التصميم أو لا تتّسع في الشاشة المختارة."):"";
            };
            widthBox.ValueChanged+=(_,_)=>refreshPresets();heightBox.ValueChanged+=(_,_)=>refreshPresets();
            refreshPresets();
            syncBgColor=ColorChoices(appearance,L("Background","الخلفية"),o,"bg",!o.B("night",true)?"#FFFFFF":"#20242E");
            syncFgColor=ColorChoices(appearance,L("Text","النص"),o,"fg",!o.B("night",true)?"#111217":"#F4F5F7");
            advanced.Children.Add(Hint(L("On the desktop, right-click this widget and choose Customize this widget. Changes affect only the selected widget.", "اضغط بالزر الأيمن على الويدجت في سطح المكتب واختر تخصيص هذا الويدجت. التعديلات تخص المحدد فقط.")));
            Toggle(placement,L("Arrange in desktop grid","الترتيب ضمن شبكة سطح المكتب"),o.B("autoGrid"),v=>{o["autoGrid"]=v;refreshPresets();});
            var gapBox=Num(placement,L("Grid spacing (px at 100%)","تباعد الشبكة (بكسل عند 100٪)"),o,"gridGap",12,0,64);
            gapBox.ValueChanged+=(_,_)=>refreshPresets();
            Bool(placement,L("Animate grid arrival","حركة ظهور الودجت في الشبكة"),o,"gridMotion",true);
            Bool(appearance,L("Pill / island shape","شكل كبسولة / جزيرة"),o,"island");
            if(type is "media" or "actions" or "agenda" or "pomodoro" or "stopwatch" or "focus" or "glassfocus" or "zenplayer" or "composition" || CollectionWidgetDesigns.Buttons(type))
                Choice(appearance,L("Widget button shape","شكل أزرار الويدجت"),o,"controlStyle",["original","round","soft","outline"],Ar?["أصلي","دائري","ناعم","إطار"]:["Original","Rounded","Soft","Outline"],"original");
            var adaptive=Choice(advanced,L("Automatic widget appearance","مظهر الويدجت التلقائي"),o,"adaptiveWidget",
                ["off","time","ac"],Ar?["متوقف","حسب الساعة المحلية","حسب مصدر الطاقة"]:["Off","Local time","Power source"],"off");
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(adaptive,"Ouzen.Widget.Adaptive.Mode");
            Bool(advanced,L("Switch to glass style in the dark phase","التحويل إلى التصميم الزجاجي في المرحلة الداكنة"),o,"adaptiveGlass");
            advanced.Children.Add(Hint(L("Optional: light by day (07:00–19:00) or when plugged in; dark at night or on battery. Explicit background and text colors are preserved. Unknown power source keeps the selected theme.","اختياري: فاتح نهارًا (٠٧:٠٠–١٩:٠٠) أو عند توصيل الكهرباء، داكن ليلًا أو على البطارية. الألوان المخصصة محفوظة. المصدر غير المعروف يُبقي الثيم المختار.")));
            Choice(advanced,L("Desktop menu layout","ترتيب قائمة الزر الأيمن"),o,"menuStyle",["full","compact","grouped"],Ar?["كاملة","مختصرة","مقسمة"]:["Full","Compact","Grouped"],"full");
            placement.Children.Add(Hint(L("Only opted-in widgets move. Drag a widget to keep it manual. If a card does not fit, reduce its size or spacing, or choose another display.", "يتغيّر مكان الودجت التي تختار ترتيبها فقط. اسحب الودجت لتثبيت مكانها يدويًا. إذا لم تتّسع البطاقة، صغّر الحجم أو التباعد أو اختر شاشة أخرى.")));
            if(LiveDesign(type)){
                content.Children.Add(Hint(Gesture(type)));
                if(ArabicDesign(type)){
                    Bool(content,L("Arabic-Indic numerals","أرقام عربية ١٢٣"),o,"arabicDigits",true);
                    if(type=="arabic_prayer"){
                        void PrayerField(string key,string en,string translated){
                            var input=Field(content,L(en,translated),o.S(key));
                            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(input,"Ouzen.Widget.Prayer."+key);
                            input.TextChanged+=(_,_)=>o[key]=input.Text;
                        }
                        PrayerField("prayerCity","City label","اسم المدينة");
                        PrayerField("prayerLat","Latitude (−89.999 to 89.999)","خط العرض");
                        PrayerField("prayerLon","Longitude (−180 to 180)","خط الطول");
                        PrayerField("prayerOffset","UTC offset in minutes (e.g. +120)","فارق UTC بالدقائق (مثال +120)");
                        Choice(content,L("Calculation method","طريقة الحساب"),o,"prayerMethod",["mwl","egyptian","isna","karachi"],Ar?["رابطة العالم الإسلامي","الهيئة المصرية","أمريكا الشمالية","كراتشي"]:["Muslim World League","Egyptian","ISNA","Karachi"],"mwl");
                        Choice(content,L("Asr convention","طريقة حساب العصر"),o,"prayerAsr",["standard","hanafi"],Ar?["قياسي","حنفي"]:["Standard","Hanafi"],"standard");
                        content.Children.Add(Hint(L("No location is detected automatically. Update the fixed offset when daylight saving changes. Calculated estimates may differ from your mosque; unavailable times are not guessed.","لا يتم تحديد الموقع تلقائيًا. حدّث فرق UTC عند تغيير التوقيت الصيفي. المواقيت حسابية وقد تختلف عن المسجد المحلي؛ لا نخمن مواعيد غير متاحة.")));
                    }
                    if(ArabicClockDesign(type)){
                        Bool(content,L("12-hour time","نظام ١٢ ساعة"),o,"clock12");
                        Bool(content,L("Show seconds","عرض الثواني"),o,"seconds");
                    }
                }
                if(CollectionWidgetDesigns.Clock(type))Bool(content,L("12-hour time","نظام ١٢ ساعة"),o,"clock12");
                if(type=="water"||type=="ref_water_color"){
                    Num(content,L("Water in ml","كمية الماء بالملليلتر"),o,"amount",0,0,20000);
                    Num(content,L("Goal in ml","الهدف بالملليلتر"),o,"goal",2000,250,20000);
                }
            }else if(type!="composition"){
                var design=Choice(p,L("Design","التصميم"),o,"face",["studio","dots"],Ar?["ناعم","منقّط"]:["Studio","Dots"],"studio");
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(design,"Ouzen.Widgets.InstanceDesign");
            }
            if(type=="steps"){
                Num(content,L("Steps entered manually","الخطوات المدخلة يدويًا"),o,"count",0,0,999999);
                Num(content,L("Goal","الهدف"),o,"goal",10000,1,999999);
            }
            if(type is "dayprogress" or "yearprogress")content.Children.Add(Hint(L("Click the card to switch between day and year.","انقر على البطاقة للتبديل بين اليوم والسنة.")));
            if(type is "calendar" or "week" or "planner")content.Children.Add(Hint(L("Scroll to browse. Click the center for today.","مرّر للتنقّل وانقر في الوسط للعودة لليوم.")));
            if(type=="compass")content.Children.Add(Hint(L("Follows your pointer, not magnetic north. Click to freeze.","يتبع السهم مؤشر الماوس. انقر لتثبيته.")));
        }
        if(!widget){
            RangeControl(p,L("Opacity","نسبة الظهور"),o,"opacity",98,12,100,"%");
            ColorChoices(p,L("Background","الخلفية"),o,"bg","#20242E");
        }
        var radiusSlider = RangeControl(p,L("Corners","الزوايا"),o,"radius",14,0,90," px");
        if(widget)
        {
            var name=Field(p,L("Name","الاسم"),o.S("name"));
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(name,"Ouzen.Widgets.InstanceName");
            name.TextChanged+=(_,_)=>o["name"]=name.Text;
        }
        else SetText(p, L("Name", "الاسم"), o, "name");
        p=placement;
        var displayChoice=Choice(p, L("Display", "الشاشة"), o, "screen", DisplayKeys(false), DisplayNames(false));
        if(widget)displayChoice.SelectionChanged+=(_,_)=>refreshPresets();
        var profiles = ProfileList();
        Choice(p, L("Visible in", "يظهر في"), o, "profile", profiles.ids.Prepend("").ToArray(), profiles.labels.Prepend(L("All profiles", "جميع الأوضاع")).ToArray());
        if (dock)
        {
            Choice(p, L("Position", "الموقع"), o, "side", ["bottom", "top", "left", "right"], Ar ? ["أسفل", "أعلى", "يسار", "يمين"] : ["Bottom", "Top", "Left", "Right"]);
            Num(p, L("Icon size", "حجم الأيقونات"), o, "icon", 38, 16, 128);
            Num(p, L("Icon spacing", "المسافات"), o, "spacing", 14, 4, 48);
            Num(p, L("From edge", "البعد عن الحافة"), o, "edge", 10, 0, 300);
            Bool(p, L("Auto-hide", "إخفاء تلقائي"), o, "autohide");
            Bool(p, L("Show running apps", "عرض التطبيقات المفتوحة"), o, "running");
            Bool(p, L("Running indicator", "تمييز التطبيقات النشطة"), o, "indicator", true);
            Bool(p, L("Zoom on hover", "تكبير عند المرور"), o, "zoom", true);
            Bool(p, L("Labels · horizontal", "الأسماء عند العرض الأفقي"), o, "labels");
        }
        else
        {
            p=content;
            if(widget)AdvancedWidgetContent(p,o,type,ApplyDraft);
            if (type is "notes" or "todo" or "text" or "agenda" or "meeting")
                SetText(p, L("Content", "المحتوى"), o, "text", "", true);
            if (type is "pomodoro" or "focus" or "glassfocus" || CollectionWidgetDesigns.Timer(type))
                Num(p, L("Minutes", "الدقائق"), o, "minutes", CollectionWidgetDesigns.Is(type)?CollectionWidgetDesigns.Minutes(type):25, 1, 180);
            if (type is "countdown" or "meeting")
            {
                var target = DateTimeOffset.FromUnixTimeSeconds(long.TryParse(o.S("until"), out long t) ? t : 0).ToLocalTime();
                var pick = new CalendarDatePicker { Date = target };
                var time = new TimePicker { Time = target.TimeOfDay, ClockIdentifier = "24HourClock" };
                p.Children.Add(pick);
                p.Children.Add(time);
                void Update()
                {
                    if (pick.Date != null)
                        o["until"] = new DateTimeOffset(pick.Date.Value.Date + time.Time).ToUnixTimeSeconds().ToString();
                }
                pick.DateChanged += (_, _) => Update();
                time.TimeChanged += (_, _) => Update();
            }
            if (type == "world")
                Num(p, L("UTC offset in minutes", "فرق التوقيت بالدقائق"), o, "offset", 0, -720, 840);
            if (type is "weather" or "forecast" || CollectionWidgetDesigns.Weather(type))
                ButtonFull(p, L("Refresh weather", "تحديث الطقس"), async () => { if (await Weather(o)) await ApplyDraft(); });
            if (type is "clock" or "world")
                Bool(p, L("Show seconds", "عرض الثواني"), o, "seconds", true);
            if (type is "pomodoro" or "stopwatch")
                p.Children.Add(Hint(L("Click the timer to start or pause. Right-click to reset.", "انقر للتشغيل أو الإيقاف، وانقر بالزر الأيمن للتصفير.")));
            if (widget && !LiveDesign(type))
                Bool(appearance, L("Show title", "عرض العنوان"), o, "title", true);
            else if(!widget)
                Bool(p, L("Collapse", "طي المحتويات"), o, "collapsed");
            p=placement;
            if(widget)Toggle(p,L("Lock position","تثبيت الموقع"),o.B("locked"),v=>{o["locked"]=v;refreshPresets();});
            else Bool(p, L("Lock position", "تثبيت الموقع"), o, "locked");
            Bool(advanced, L("Click through", "تمرير النقرات"), o, "through");
            if(widget)advanced.Children.Add(Hint(L("Click-through disables desktop gestures and right-click customization. Turn it off here to restore direct editing.", "تمرير النقرات يمنع الإيماءات والتخصيص المباشر بزر الفأرة الأيمن. أوقفه هنا لاستعادة التخصيص المباشر.")));
            Bool(p, L("Snap to grid", "محاذاة للشبكة"), o, "snap", true);
            if(widget){
                Bool(p,L("Smart alignment guides","أدلة المحاذاة الذكية"),o,"smartSnap",true);
                p.Children.Add(Hint(L("Drag near another widget or the screen edge to align; hold Alt to bypass.", "اسحب قرب ويدجت آخر أو حافة الشاشة للمحاذاة؛ اضغط Alt لتجاوز الأدلة.")));
            }
            if(!widget){
                Num(p, L("Width", "العرض"), o, "width", 260, 96, 1600);
                Num(p, L("Height", "الارتفاع"), o, "height", 120, 52, 1600);
            }
            presetX=Num(p, "X", o, "x", 32, -8192, 32768);
            presetY=Num(p, "Y", o, "y", 40, -8192, 32768);
            if(widget){presetX.ValueChanged+=(_,_)=>refreshPresets();presetY.ValueChanged+=(_,_)=>refreshPresets();}
            ButtonFull(p, L("Reset position", "إعادة الموقع"), () => Mutate(arr => {
                var match = arr.OfType<Obj>().FirstOrDefault(w => w.S("id") == v.S("id"));
                if (match == null) return;
                match["x"] = 32;
                match["y"] = 40;
                match["screen"] = "";
                match["autoGrid"] = false;
            }));
        }
        p=appearance;
        Line(p);
        var styles = Styles;
        var styleLabels = widget && Ar ? new[] {"بسيط","تقليدي","عصري","شفاف","زجاجي","مدمج","إطار","مصمت"} : styles;
        Select(p, L("Style", "النمط"), styleLabels, Array.IndexOf(styles, o.S("style", "modern")), j =>
        {
            var style = styles[j];
            o["style"] = style;
            int nextRadius = style switch
            {
                "classic" => 2,
                "rounded" => 45,
                "minimal" => 0,
                "modern" or "glass" => 22,
                "macOS" => 23,
                _ => 14
            };
            o["radius"] = nextRadius;
            radiusSlider.Value = nextRadius;
            o["border"] = style is "glass" or "outline" or "macOS";
            o["shadow"] = style is "floating" or "macOS";
            if (style == "compact")
            {
                o["icon"] = 26;
                o["spacing"] = 6;
                o["pad"] = 6;
                o["size"] = 14;
            }
            if (dock)
                o["bg"] = Swatches[j];
            if(dock&&style is "keycaps" or "ember" or "prism")o["fg"]=style=="prism"?"#22243A":"#F4F5F7";
            if (!widget && !rendering)
                Run(() => Mutate(arr => { var match = arr.OfType<Obj>().FirstOrDefault(w => w.S("id") == v.S("id")); if (match != null) arr[arr.IndexOf(match)] = o.Copy(); }));
        });
        p=advanced;
        if(!widget) SetText(p, L("Text color", "لون النص"), o, "fg", "#F4F5F7");
        if(!LiveDesign(type)||ArabicDesign(type)||CollectionWidgetDesigns.Is(type))SetText(p, L("Accent", "لون التمييز"), o, "accent", accent);
        if (widget && (!LiveDesign(type)||ArabicDesign(type)||CollectionWidgetDesigns.Is(type)))
        {
            if(ArabicDesign(type)){
                var fontNames=new[]{"harmattan","segoe","naskh","ruqah","thuluth"}.Select(InstalledArabicFamily).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                var existing=o.S("font","Harmattan");if(!fontNames.Contains(existing,StringComparer.OrdinalIgnoreCase))fontNames.Add(existing);
                var labels=fontNames.Select(f=>f==existing&&!new[]{"harmattan","segoe","naskh","ruqah","thuluth"}.Select(InstalledArabicFamily).Contains(f)?f+L(" (saved; fallback if unavailable)"," (محفوظ؛ بديل عند عدم التوفر)"):f).ToArray();
                var fontChoice=Choice(p,L("Arabic widget font","خط الويدجت العربي"),o,"font",fontNames.ToArray(),labels,"Harmattan");
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(fontChoice,"Ouzen.Widget.ArabicFont");
            }else SetText(p, L("Font", "الخط"), o, "font", "Harmattan");
            Num(p, L("Font size", "حجم الخط"), o, "size", 20, 9, 136);
        }
        if (!dock && !LiveDesign(type))
            Num(p, L("Padding", "الهوامش الداخلية"), o, "pad", 12, 0, 50);
        if ((widget || dock) && !LiveDesign(type))
            Num(p, L("Refresh · seconds", "التحديث بالثواني"), o, "refresh", dock ? 4 : 1, 1, 3600);
        Bool(appearance, L("Border", "الحدود"), o, "border");
        Bool(appearance, L("Shadow", "الظل"), o, "shadow");
        ButtonFull(inspectorRoot, L("Save", "حفظ"), ApplyDraft, true);
    }
}
