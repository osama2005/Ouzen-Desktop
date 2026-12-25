#pragma once
#include "ArabicFaces.hpp"
#include "../Ouzen.Desktop.Widgets/ReactiveDiscMotion.hpp"
#include <array>
#include <algorithm>
#include <string_view>
#include <cstdint>
namespace ouzen::collection_faces {
enum class Kind {
    none, monoDate, splitClock, monoModular, blockDial, beadClock, typeClock,
    neonFocus, dotStopwatch, lcdTimer, waterColor, weatherColor, breatheSquare,
    islandCpu, islandMedia, islandFocus, weekRibbon, ramGrid, netGrid, focusBlocks,
    audioIsland, timerIsland, batteryIsland, softWeatherBlob, softWeatherTile, softWeatherPill,
    softScallopClock, softClockCard, softBatteryPill, softMediaTile, softResourceDial, softShortcuts, reactiveDisc, liquidAudio
};
struct Design { std::string_view id; Kind kind; int collection,category,width,height; };
constexpr std::array<Design,33> designs{{
    {"ref_mono_date",Kind::monoDate,1,1,208,208},
    {"ref_split_clock",Kind::splitClock,1,1,208,208},
    {"ref_mono_modular",Kind::monoModular,1,1,320,136},
    {"ref_block_dial",Kind::blockDial,2,1,208,208},
    {"ref_bead_clock",Kind::beadClock,2,1,208,208},
    {"ref_type_clock",Kind::typeClock,2,1,208,208},
    {"ref_neon_focus",Kind::neonFocus,3,4,208,208},
    {"ref_dot_stopwatch",Kind::dotStopwatch,3,4,208,208},
    {"ref_lcd_timer",Kind::lcdTimer,3,4,208,208},
    {"ref_water_color",Kind::waterColor,4,5,208,208},
    {"ref_weather_color",Kind::weatherColor,4,5,208,208},
    {"ref_breathe_square",Kind::breatheSquare,4,4,208,208},
    {"ref_island_cpu",Kind::islandCpu,5,2,320,106},
    {"ref_island_media",Kind::islandMedia,5,3,320,106},
    {"ref_island_focus",Kind::islandFocus,5,4,320,106},
    {"ref_week_ribbon",Kind::weekRibbon,6,1,320,84},
    {"ref_ram_grid",Kind::ramGrid,7,2,208,208},
    {"ref_net_grid",Kind::netGrid,7,2,320,136},
    {"ref_focus_blocks",Kind::focusBlocks,7,4,320,136},
    {"ref_audio_island",Kind::audioIsland,8,3,320,106},
    {"ref_timer_island",Kind::timerIsland,8,4,320,106},
    {"ref_battery_island",Kind::batteryIsland,8,2,320,106},
    {"soft_weather_blob",Kind::softWeatherBlob,9,5,208,208},
    {"soft_weather_tile",Kind::softWeatherTile,9,5,208,208},
    {"soft_weather_pill",Kind::softWeatherPill,9,5,320,120},
    {"soft_scallop_clock",Kind::softScallopClock,9,1,208,208},
    {"soft_clock_card",Kind::softClockCard,9,1,208,208},
    {"soft_battery_pill",Kind::softBatteryPill,9,2,320,120},
    {"soft_media_tile",Kind::softMediaTile,9,3,320,164},
    {"soft_resource_dial",Kind::softResourceDial,9,2,208,208},
    {"soft_shortcuts",Kind::softShortcuts,9,5,320,106},
    {"ref_reactive_disc",Kind::reactiveDisc,10,3,360,300},
    {"ref_liquid_audio",Kind::liquidAudio,10,3,260,360}
}};
constexpr Design find(std::string_view id){
    for(auto d:designs)if(d.id==id)return d;
    return {"",Kind::none,0,0,0,0};
}
constexpr Kind kind(std::string_view id){return find(id).kind;}
constexpr bool clock(Kind k){return k==Kind::splitClock||k==Kind::monoModular||k==Kind::blockDial||k==Kind::beadClock||k==Kind::typeClock||k==Kind::softScallopClock||k==Kind::softClockCard;}
constexpr bool timer(Kind k){return k==Kind::neonFocus||k==Kind::lcdTimer||k==Kind::islandFocus||k==Kind::focusBlocks||k==Kind::timerIsland;}
constexpr bool stopwatch(Kind k){return k==Kind::dotStopwatch||k==Kind::breatheSquare;}
constexpr bool audio(std::string_view id){auto k=kind(id);return k==Kind::islandMedia||k==Kind::audioIsland||k==Kind::softMediaTile||k==Kind::reactiveDisc||k==Kind::liquidAudio;}
constexpr bool metrics(std::string_view id){auto k=kind(id);return k==Kind::islandCpu||k==Kind::ramGrid||k==Kind::netGrid||k==Kind::batteryIsland||k==Kind::softBatteryPill||k==Kind::softResourceDial;}
constexpr bool weather(Kind k){return k==Kind::weatherColor||k==Kind::softWeatherBlob||k==Kind::softWeatherTile||k==Kind::softWeatherPill;}
constexpr bool fixed(Kind k){return k==Kind::waterColor||weather(k)||k==Kind::islandMedia||k==Kind::audioIsland||k==Kind::softMediaTile||k==Kind::softShortcuts||k==Kind::reactiveDisc||k==Kind::liquidAudio;}
constexpr bool island(Kind k){return k==Kind::islandCpu||k==Kind::islandMedia||k==Kind::islandFocus||k==Kind::audioIsland||k==Kind::timerIsland||k==Kind::batteryIsland||k==Kind::softWeatherPill||k==Kind::softBatteryPill||k==Kind::softShortcuts;}
constexpr int defaultMinutes(Kind k){return k==Kind::timerIsland?5:k==Kind::lcdTimer?3:25;}
constexpr int timerAction(float x,float y){
    if(y<.70f||y>.94f)return -1;
    return x>=.08f&&x<=.47f?0:x>=.53f&&x<=.92f?1:-1;
}
constexpr int wideAction(float x,float y){
    if(y<.52f||y>.91f)return -1;
    return x>=.65f&&x<=.78f?0:x>=.80f&&x<=.93f?1:-1;
}
constexpr int waterAction(float x,float y){return timerAction(x,y);}
constexpr int mediaAction(float x,float y){
    if(y<.55f||y>.92f)return -1;
    return x>=.06f&&x<=.29f?0:x>=.385f&&x<=.615f?1:x>=.71f&&x<=.94f?2:-1;
}
constexpr int action(Kind k,float x,float y){
    if(timer(k)||stopwatch(k))return island(k)?wideAction(x,y):timerAction(x,y);
    if(k==Kind::waterColor)return waterAction(x,y);
    if(k==Kind::islandMedia||k==Kind::audioIsland||k==Kind::softMediaTile)return mediaAction(x,y);
    if(k==Kind::liquidAudio)return reactive_disc::liquidAction(x,y);
    if(k==Kind::softShortcuts){
        if(y<.12f||y>.88f)return -1;
        return x>=.06f&&x<=.29f?0:x>=.385f&&x<=.615f?1:x>=.71f&&x<=.94f?2:-1;
    }
    return -1;
}
constexpr unsigned elapsedSeconds(std::uint64_t milliseconds){return unsigned(std::min<uint64_t>(milliseconds/1000,359999));}
struct TimerView {unsigned elapsed,remaining,total;float part;bool complete;};
constexpr TimerView timerView(std::uint64_t ms,int minutes){
    unsigned total=unsigned(std::clamp(minutes,1,180))*60,elapsed=std::min(elapsedSeconds(ms),total);
    return {elapsed,total-elapsed,total,float(elapsed)/float(total),elapsed>=total};
}
struct BreathView{unsigned phase,remaining,step;};
constexpr BreathView breath(std::uint64_t ms){
    unsigned seconds=unsigned((ms/1000)%16);
    return {seconds/4,4-seconds%4,seconds%4};
}
constexpr int cellFill(int amount,int maximum,int cells){
    if(maximum<=0||amount<0||cells<1)return -1;
    return int(std::clamp<int64_t>(int64_t(amount)*cells/maximum,0,cells));
}
constexpr arabic_faces::Date fromJdn(int64_t j){
    // Invert the Gregorian conversion within the same valid civil range.
    int64_t a=j+32044,b=(4*a+3)/146097,c=a-(146097*b)/4;
    int64_t d=(4*c+3)/1461,e=c-(1461*d)/4,m=(5*e+2)/153;
    return {int(100*b+d-4800+m/10),int(m+3-12*(m/10)),int(e-(153*m+2)/5+1)};
}
constexpr arabic_faces::Date shiftDays(arabic_faces::Date d,int delta){
    return fromJdn(std::clamp<int64_t>(arabic_faces::jdn(d)+delta,arabic_faces::jdn({1,1,1}),arabic_faces::jdn({9999,12,31})));
}
constexpr std::array<arabic_faces::Date,7> week(arabic_faces::Date today,int shift){
    std::array<arabic_faces::Date,7> result{};
    for(int i=0;i<7;++i)result[i]=shiftDays(today,i-3+7*std::clamp(shift,-520,520));
    return result;
}
}
