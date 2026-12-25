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
        ("ref_battery_island","Battery island","جزيرة البطارية","\uE850",8,2,320,106),
        ("soft_weather_blob","Soft weather · blob","طقس ناعم · سحابة","\uE706",9,5,208,208),
        ("soft_weather_tile","Soft weather · tile","طقس ناعم · بطاقة","\uE706",9,5,208,208),
        ("soft_weather_pill","Soft weather · capsule","طقس ناعم · كبسولة","\uE706",9,5,320,120),
        ("soft_scallop_clock","Scalloped analog clock","ساعة تناظرية متموّجة","\uE916",9,1,208,208),
        ("soft_clock_card","Soft clock & date","ساعة وتاريخ ناعمان","\uE823",9,1,208,208),
        ("soft_battery_pill","Soft battery capsule","كبسولة البطارية الناعمة","\uE850",9,2,320,120),
        ("soft_media_tile","Soft system media","وسائط النظام الناعمة","\uE8D6",9,3,320,164),
        ("soft_resource_dial","Soft resource dial","عداد موارد ناعم","\uE950",9,2,208,208),
        ("soft_shortcuts","Soft Ouzen shortcuts","اختصارات أوزن الناعمة","\uE713",9,5,320,106),
        ("ref_reactive_disc","Reactive disc","قرص تفاعلي للصوت","\uE8D6",10,3,360,300),
        ("ref_liquid_audio","Liquid audio","كرة الصوت","\uE767",10,3,260,360)];
    internal static readonly string[] English=["All collections","Mono · modular","Geometric clocks","Neon timers","Color cards","Compact islands","Week ribbon","Resource grids","Animated islands","Soft shapes","Reactive audio"];
    internal static readonly string[] Arabic=["كل المجموعات","أحادي ومعياري","ساعات هندسية","مؤقتات نيونية","بطاقات ملوّنة","جزر مدمجة","شريط الأسبوع","شبكات الأداء","جزر متحرّكة","أشكال ناعمة","صوت تفاعلي"];
    internal static int Group(string id)=>Definitions.FirstOrDefault(d=>d.id==id).collection;
    internal static int Category(string id)=>Definitions.FirstOrDefault(d=>d.id==id).category;
    internal static bool Is(string id)=>Group(id)>0;
    internal static (int width,int height) Size(string id){var d=Definitions.FirstOrDefault(d=>d.id==id);return(d.width,d.height);}
    internal static bool Clock(string id)=>id is "ref_split_clock" or "ref_mono_modular" or "ref_block_dial" or "ref_bead_clock" or "ref_type_clock" or "soft_scallop_clock" or "soft_clock_card";
    internal static bool Timer(string id)=>id is "ref_neon_focus" or "ref_lcd_timer" or "ref_island_focus" or "ref_focus_blocks" or "ref_timer_island";
    internal static bool Buttons(string id)=>Timer(id)||id is "ref_dot_stopwatch" or "ref_breathe_square" or "ref_water_color" or "ref_island_media" or "ref_audio_island" or "soft_media_tile" or "soft_shortcuts" or "ref_liquid_audio";
    internal static bool Island(string id)=>id is "ref_island_cpu" or "ref_island_media" or "ref_island_focus" or "ref_audio_island" or "ref_timer_island" or "ref_battery_island" or "soft_weather_pill" or "soft_battery_pill" or "soft_shortcuts";
    internal static bool Metrics(string id)=>id is "ref_island_cpu" or "ref_ram_grid" or "ref_net_grid" or "ref_battery_island" or "soft_battery_pill" or "soft_resource_dial";
    internal static bool Weather(string id)=>id is "ref_weather_color" or "soft_weather_blob" or "soft_weather_tile" or "soft_weather_pill";
    internal static int Minutes(string id)=>id=="ref_timer_island"?5:id=="ref_lcd_timer"?3:25;
}
