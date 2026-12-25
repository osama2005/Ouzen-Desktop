using System.Runtime.InteropServices.WindowsRuntime;
namespace Ouzen;
internal sealed partial class MainWindow
{
    static readonly (string id,string en,string ar,string glyph)[] LiveDesigns=[
        ("rings","Activity rings","حلقات الأداء","\uE9D9"),
        ("waves","Listening","موجات الصوت","\uE8D6"),
        ("dial","Speed dial","عداد الأداء","\uEC4A"),
        ("flip","Flip clock","الساعة القلّابة","\uE823"),
        ("solar","Day arc","قوس اليوم","\uE706"),
        ("cells","Battery cells","خلايا البطارية","\uE850"),
        ("orbit","Orbit clock","الساعة المدارية","\uE823"),
        ("player","Audio strip","شريط الموسيقى","\uE768"),
        ("trace","Resource graph","منحنى الأداء","\uE9D9"),
        ("water","Water · manual","الماء · يدوي","\uE9C4"),
        ("focus","Focus dial","مؤقت التركيز الدائري","\uE916"),
        ("stream","Network graph","منحنى الشبكة","\uE968"),
        ("instrument","Instrument gauge","عدّاد المؤشرات","\uEC4A"),
        ("metro","Metro time","ساعة مترو","\uE823"),
        ("bento","Bento dashboard","لوحة بنتو","\uE80A"),
        ("prism","Prism progress","تقدّم بريزم","\uE9D9"),
        ("glassfocus","Glass focus","تركيز زجاجي","\uE916"),
        ("matrixclock","Dot matrix clock","ساعة المصفوفة","\uE823"),
        ("zenplayer","Zen audio","صوت زِن","\uE8D6"),
        ("terminaltrace","Terminal telemetry","لوحة المؤشرات التقنية","\uE9D9"),
        ("arabic_weekday","Arabic weekday & time","اليوم العربي والساعة","\uE823"),
        ("arabic_clock","Arabic numeral clock","ساعة الأرقام العربية","\uE823"),
        ("arabic_date","Arabic date","تاريخ عربي","\uE787"),
        ("arabic_dualdate","Arabic dual calendar","تاريخ ميلادي وهجري حسابي","\uE787"),
        ("arabic_month","Arabic month calendar","تقويم الشهر العربي","\uE8BF"),
        ("arabic_prayer","Prayer times · calculated","مواقيت الصلاة · حسابية","\uE823"),
        ..CollectionWidgetDesigns.Definitions.Select(d=>(d.id,d.en,d.ar,d.glyph))];
    static bool ArabicDesign(string id)=>id is "arabic_weekday" or "arabic_clock" or "arabic_date" or "arabic_dualdate" or "arabic_month" or "arabic_prayer";
    static bool ArabicClockDesign(string id)=>id is "arabic_weekday" or "arabic_clock";
    static bool WideLiveDesign(string id)=>CollectionWidgetDesigns.Is(id)?CollectionWidgetDesigns.Size(id).width>CollectionWidgetDesigns.Size(id).height:id is "flip" or "trace" or "player" or "solar" or "stream" or
        "metro" or "bento" or "prism" or "matrixclock" or "zenplayer" or "terminaltrace" or "arabic_weekday" or "arabic_clock" or "arabic_dualdate" or "arabic_prayer";
    static bool LiveDesign(string id)=>LiveDesigns.Any(d=>d.id==id);
    bool liveMode, arabicMode,collectionMode;
    int collectionGroup;
    string Gesture(string id)=>id switch{
        "ref_mono_date"=>L("Click to switch weekday and month view.","انقر للتبديل بين اليوم والشهر."),
        "ref_split_clock" or "ref_mono_modular" or "ref_block_dial" or "ref_bead_clock" or "ref_type_clock" or "soft_scallop_clock" or "soft_clock_card"=>L("Click to switch 12/24-hour local time.","انقر لتبديل نظام الوقت المحلي بين ١٢ و٢٤ ساعة."),
        "ref_neon_focus" or "ref_lcd_timer" or "ref_island_focus" or "ref_focus_blocks" or "ref_timer_island"=>L("Local focus countdown. Use Start/Pause and Reset; adjust minutes in Content.","عد تنازلي محلي للتركيز. أزرار البدء والإيقاف والتصفير؛ غيّر الدقائق من المحتوى."),
        "ref_dot_stopwatch"=>L("Local elapsed stopwatch. Start/Pause and Reset.","ساعة إيقاف محلية. البدء والإيقاف والتصفير."),
        "ref_breathe_square"=>L("Four 4-second breathing prompts. Start/Pause and Reset; a simple timing guide only.","أربع مراحل تنفّس مدة كل واحدة ٤ ثوانٍ. بدء وإيقاف وتصفير؛ دليل توقيت بسيط فقط."),
        "ref_water_color"=>L("Manually add/subtract 250 ml; stored locally. Set your own goal.","أضف أو اطرح ٢٥٠ مل يدويًا؛ يُحفظ محليًا. حدّد هدفك بنفسك."),
        "ref_weather_color" or "soft_weather_blob" or "soft_weather_tile" or "soft_weather_pill"=>L("Saved Open-Meteo snapshot with timestamp. Fetch explicitly in Content; no automatic weather or location.","قراءة محفوظة من Open-Meteo مع وقت الجلب. حدّثها بطلبك من المحتوى؛ لا طقس أو موقع تلقائي."),
        "ref_island_cpu"=>L("Click to switch CPU/RAM; real readings and recent measured history only.","انقر للتبديل بين المعالج والذاكرة؛ قراءات حقيقية وسجل قياس حديث فقط."),
        "ref_island_media" or "ref_audio_island" or "soft_media_tile"=>L("System audio output bars and media keys; scroll for volume. No track metadata or microphone.","أعمدة صوت النظام وأزرار الوسائط؛ مرّر لتغيير الصوت. لا بيانات للمقطع ولا ميكروفون."),
        "ref_week_ribbon"=>L("Seven local dates with today highlighted. Scroll to browse weeks; click to return.","سبعة أيام محلية مع تحديد اليوم. مرّر لاستعراض الأسابيع وانقر للعودة."),
        "ref_ram_grid" or "ref_net_grid"=>L("Actual Windows measurements. Click to open system monitoring.","قياسات ويندوز الفعلية. انقر لفتح مراقبة النظام."),
        "ref_battery_island" or "soft_battery_pill"=>L("Actual battery reading; click for remaining time when reported. A dash means unavailable.","قراءة البطارية الفعلية؛ انقر للمدة المتبقية عند توفرها. الشرطة تعني غير متاح."),
        "soft_resource_dial"=>L("Click to cycle CPU, RAM and GPU. Actual Windows readings only; dash means unavailable.","انقر للتبديل بين المعالج والذاكرة والرسوميات. قياسات ويندوز فقط؛ الشرطة تعني عدم توفر القياس."),
        "soft_shortcuts"=>L("Open Ouzen widgets, settings or files directly. Local shortcuts only.","افتح الويدجت أو إعدادات أوزن أو الملفات مباشرة. اختصارات محلية فقط."),
        "arabic_weekday" or "arabic_clock"=>L("Click to switch 12/24-hour time. Choose numerals, typography and seconds in settings.","انقر لتبديل نظام 12/24 ساعة. اختر الأرقام والخط والثواني من الإعدادات."),
        "arabic_month"=>L("Scroll to browse the Gregorian months; click center to return to today.","مرّر لتصفح الشهور الميلادية وانقر في الوسط للعودة إلى اليوم."),
        "arabic_dualdate"=>L("Gregorian date and calculated civil Hijri date; Hijri can differ from local observation.","التاريخ الميلادي والهجري الحسابي؛ قد يختلف الهجري عن الرؤية المحلية."),
        "arabic_prayer"=>L("Choose city, coordinates and local UTC offset. Calculated estimates may differ from your mosque.","اختر المدينة والإحداثيات وفارق التوقيت عن UTC. المواقيت حسابية وقد تختلف عن المسجد المحلي."),
        "ref_reactive_disc"=>L("Actual Windows output peak and history; motion stops when quiet. No track data or microphone.","مستوى صوت ويندوز وسجل القياس الفعلي؛ تتوقف الحركة عند السكون. لا بيانات مقطع ولا ميكروفون."),
        "ref_liquid_audio"=>L("Actual Windows output peak and volume; volume and mute controls. No microphone or track data.","مستوى صوت ويندوز الفعلي والتحكم بمستوى الصوت والكتم. لا ميكروفون ولا بيانات مقطع."),
        "arabic_date"=>L("Local date with Arabic typography.","التاريخ المحلي بالخط العربي."),
        "instrument"=>L("Click to cycle CPU, RAM, and GPU. A dash means a reading is unavailable.","انقر للتبديل بين المعالج والذاكرة والرسوميات. الشرطة تعني عدم توفّر القياس."),
        "metro" or "matrixclock"=>L("Click to switch local time between 12 and 24 hours.","انقر للتبديل بين عرض الوقت المحلي بنظام 12 أو 24 ساعة."),
        "bento"=>L("Click to switch between battery percentage and remaining time when reported by Windows.","انقر للتبديل بين نسبة البطارية والمدة المتبقية إذا أتاحها ويندوز."),
        "prism"=>L("Click to switch between progress through today and real battery level.","انقر للتبديل بين تقدّم اليوم ومستوى البطارية الفعلي."),
        "glassfocus"=>L("Use the Start/Pause and Reset buttons. Set minutes below.","استخدم زر البدء أو الإيقاف وزر التصفير. اضبط الدقائق أدناه."),
        "zenplayer"=>L("Controls use Windows media keys. The bars show device audio, not the current track metadata.","الأزرار تتحكم بالوسائط في ويندوز. الأعمدة تعرض صوت الجهاز لا بيانات المقطع."),
        "terminaltrace"=>L("Click to switch the live chart between CPU and RAM.","انقر للتبديل بين منحنيَي المعالج والذاكرة."),
        "player"=>L("Previous, play or pause, next. Scroll for volume. Bars follow Windows audio output.","السابق، تشغيل أو إيقاف، التالي. مرّر لتعديل الصوت. الأعمدة تتبع صوت الجهاز."),
        "waves"=>L("Click to play or pause. Scroll for volume. Waves follow the playback device.","انقر للتشغيل أو الإيقاف، ومرّر لتعديل الصوت. تتبع الموجات صوت الجهاز."),
        "focus"=>L("Click to start or pause. Right-click to reset.","انقر للبدء أو الإيقاف. انقر بزر الفأرة الأيمن للتصفير."),
        "water"=>L("Add 250 ml on the right or subtract on the left. The total stays until you edit it.","انقر يمين البطاقة لإضافة 250 مل أو يسارها للطرح. يبقى المجموع حتى تعدّله."),
        "orbit"=>L("Click for 12 or 24 hours. The rings show day and hour progress.","انقر للتبديل بين 12 و24 ساعة. الحلقتان تعرضان تقدّم اليوم والساعة."),
        "cells"=>L("Switch between battery status and remaining time when available.","انقر للتبديل بين حالة البطارية والوقت المتبقي عند توفّره."),
        "solar"=>L("Switch between elapsed percentage and time left until midnight.","انقر للتبديل بين نسبة اليوم المنقضية والوقت المتبقي حتى منتصف الليل."),
        "flip"=>L("Click for hours and minutes or minutes and seconds.","انقر للتبديل بين الساعات والدقائق أو الدقائق والثواني."),
        "rings"=>L("Click to cycle through CPU, RAM and GPU. A dash means no reading.","انقر للتبديل بين المعالج والذاكرة والرسوميات. الشرطة تعني عدم توفّر القراءة."),
        "stream"=>L("Click to switch between download and upload speed.","انقر للتبديل بين سرعة التنزيل والرفع."),
        _=>L("Click to switch between CPU and RAM.","انقر للتبديل بين المعالج والذاكرة.")};
    readonly Dictionary<(string,bool,bool),(long at,WriteableBitmap image)> thumbs=new();
    readonly SemaphoreSlim renders=new(1);
    FrameworkElement LiveArt(string id,bool dark,Obj? instance=null,Action? ready=null){
        var image=new Image{Stretch=Stretch.Uniform};
        var key=(id,dark,Ar);
        var wrapper=new Grid();
        var wide=WideLiveDesign(id);
        var configured=instance!=null;
        var dimensions=CollectionWidgetDesigns.Size(id);
        wrapper.Width=wide?268:198;
        wrapper.Height=configured?wrapper.Width*Math.Clamp(instance!.I("height",120),52,1600)/Math.Clamp(instance.I("width",260),96,1600):
            CollectionWidgetDesigns.Is(id)?wrapper.Width*dimensions.height/dimensions.width:id=="arabic_prayer"?174:wide?114:198;
        wrapper.Children.Add(image);
        if(!configured&&thumbs.TryGetValue(key,out var prior)){image.Source=prior.image;ready?.Invoke();}
        image.Loaded+=async (_,_)=>{
            await renders.WaitAsync();
            try{
                if(closed||!image.IsLoaded||vm.Page!="widgets")return;
                if(!configured&&thumbs.TryGetValue(key,out var cached)&&Environment.TickCount64-cached.at<8000){image.Source=cached.image;ready?.Invoke();return;}
                if(id is "trace" or "stream" or "rings" or "instrument" or "terminaltrace" || CollectionWidgetDesigns.Metrics(id))await Pipe.Ask(new Obj{{"cmd","metrics"}});
                var request=new Obj{{"cmd","livePreview"},{"type",id},{"night",dark}};
                if(configured){
                    var config=new Obj();
                    foreach(var name in new[]{"style","bg","fg","accent","font","text","widgetTheme","radius","size","minutes","amount","goal","code","island","clock12","seconds","controlStyle","width","height","arabicDigits","prayerConfigured","prayerCity","prayerLat","prayerLon","prayerOffset","prayerMethod","prayerAsr"})
                        if(instance![name]!=null)config[name]=instance[name]!.DeepClone();
                    request["config"]=config;
                }
                var frame=await Pipe.Ask(request);
                if(closed||!image.IsLoaded)return;
                int w=frame.I("width"),h=frame.I("height");
                byte[] data=Convert.FromBase64String(frame.S("pixels"));
                if(w<1||w>(configured?480:360)||h<1||h>(configured?480:360)||data.Length!=w*h*4)throw new InvalidDataException("Frame size");
                var bmp=new WriteableBitmap(w,h);
                using(var stream=bmp.PixelBuffer.AsStream())stream.Write(data);
                bmp.Invalidate();
                if(!configured)thumbs[key]=(Environment.TickCount64,bmp);
                image.Source=bmp;ready?.Invoke();
            }catch(Exception e){
                Program.Log("Live preview "+id+" "+e.Message);
                if(!closed&&image.IsLoaded&&image.Source==null)wrapper.Children.Add(CenterLabel(L("Preview unavailable","المعاينة غير متاحة"),16,false,dark?"#FFFFFF":"#111217"));
            }finally{renders.Release();}
        };
        return new Viewbox{Child=wrapper,Stretch=Stretch.Uniform};
    }
}
