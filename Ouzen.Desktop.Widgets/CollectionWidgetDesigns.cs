namespace Ouzen;
// Kept in lockstep with CollectionFaces.hpp (registry parity test).
internal static class CollectionWidgetDesigns
{
    internal static readonly (string id,string en,string ar,string glyph,int collection,int category,int width,int height)[] Definitions=[
        ("ref_mono_date","Mono date","التاريخ الأحادي","\uE787",1,1,208,208),
        ("ref_split_clock","Split digits","الساعة المقسّمة","\uE823",1,1,208,208),
        ("ref_mono_modular","Modular clock","الساعة المعيارية","\uE823",1,1,320,136),
        ("ref_block_dial","Block dial","ساعة المؤشرات الهندسية","\uE916",2,1,208,208),
        ("ref_bead_clock","Bead clock","ساعة الخرز","\uE823",2,1,208,208),
        ("ref_type_clock","Type clock","ساعة الخطوط","\uE823",2,1,208,208),
        ("ref_neon_focus","Neon focus","التركيز النّيوني","\uE916",3,4,208,208),
        ("ref_dot_stopwatch","Dot stopwatch","ساعة الإيقاف المنقّطة","\uE916",3,4,208,208),
        ("ref_lcd_timer","LCD countdown","مؤقت الشاشة الرقمية","\uE916",3,4,208,208),
        ("ref_water_color","Water · manual color","الماء الملوّن · يدوي","\uE9C4",4,5,208,208),
        ("ref_weather_color","Color weather · saved","الطقس الملوّن · محفوظ","\uE706",4,5,208,208),
        ("ref_breathe_square","Breathing square","مربع التنفّس","\uE916",4,4,208,208),
        ("ref_island_cpu","CPU island","جزيرة أداء المعالج","\uE950",5,2,320,106),
        ("ref_island_media","Media island","جزيرة الوسائط","\uE8D6",5,3,320,106),
        ("ref_island_focus","Focus island","جزيرة التركيز","\uE916",5,4,320,106),
        ("ref_week_ribbon","Week ribbon","شريط الأسبوع","\uE8BF",6,1,320,84),
        ("ref_ram_grid","Memory grid","شبكة الذاكرة","\uE964",7,2,208,208),
        ("ref_net_grid","Network grid","شبكة اتصال حيّة","\uE968",7,2,320,136),
        ("ref_focus_blocks","Focus blocks","مربعات التركيز","\uE916",7,4,320,136),
        ("ref_audio_island","Audio bars island","جزيرة أعمدة الصوت","\uE8D6",8,3,320,106),
        ("ref_timer_island","Timer island","جزيرة المؤقت","\uE916",8,4,320,106),
        ("ref_battery_island","Battery island","جزيرة البطارية","\uE850",8,2,320,106)];
    internal static readonly string[] English=["All collections","Mono · modular","Geometric clocks","Neon timers","Color cards","Compact islands","Week ribbon","Resource grids","Animated islands"];
    internal static readonly string[] Arabic=["كل المجموعات","أحادي ومعياري","ساعات هندسية","مؤقتات نيونية","بطاقات ملوّنة","جزر مدمجة","شريط الأسبوع","شبكات الأداء","جزر متحرّكة"];
    internal static int Group(string id)=>Definitions.FirstOrDefault(d=>d.id==id).collection;
    internal static int Category(string id)=>Definitions.FirstOrDefault(d=>d.id==id).category;
    internal static bool Is(string id)=>Group(id)>0;
    internal static (int width,int height) Size(string id){var d=Definitions.FirstOrDefault(d=>d.id==id);return(d.width,d.height);}
    internal static bool Clock(string id)=>id is "ref_split_clock" or "ref_mono_modular" or "ref_block_dial" or "ref_bead_clock" or "ref_type_clock";
    internal static bool Timer(string id)=>id is "ref_neon_focus" or "ref_lcd_timer" or "ref_island_focus" or "ref_focus_blocks" or "ref_timer_island";
    internal static bool Buttons(string id)=>Timer(id)||id is "ref_dot_stopwatch" or "ref_breathe_square" or "ref_water_color" or "ref_island_media" or "ref_audio_island";
    internal static bool Island(string id)=>id is "ref_island_cpu" or "ref_island_media" or "ref_island_focus" or "ref_audio_island" or "ref_timer_island" or "ref_battery_island";
    internal static bool Metrics(string id)=>id is "ref_island_cpu" or "ref_ram_grid" or "ref_net_grid" or "ref_battery_island";
    internal static int Minutes(string id)=>id=="ref_timer_island"?5:id=="ref_lcd_timer"?3:25;
}
