#pragma once
#include <algorithm>
#include <cstdint>
#include <string_view>
#include <vector>
#include <string>

namespace ouzen::native_motion {
constexpr float eased(std::uint64_t elapsed,std::uint64_t duration){
    float remaining=1.f-std::clamp(float(elapsed)/float(std::max<std::uint64_t>(1,duration)),0.f,1.f);
    return 1.f-remaining*remaining*remaining;
}
struct Tween {
    float from=0,to=0;
    std::uint64_t started=0,duration=160;
    bool pending=false,initialized=false;
    float value(std::uint64_t now) const{
        if(!pending)return to;
        return from+(to-from)*eased(now>=started?now-started:0,duration);
    }
    void set(float target,std::uint64_t now,bool animate,std::uint64_t ms=160){
        if(!initialized||!animate||target<0||to<0){from=to=target;pending=false;initialized=true;return;}
        if(target==to)return;
        from=value(now);to=target;started=now;duration=ms;pending=from!=to;
    }
    void settle(std::uint64_t now,bool enabled){
        if(!enabled||(pending&&now>=started+duration)){from=to;pending=false;}
    }
};
struct Hover {
    std::vector<Tween> values;
    void set(size_t count,int selected,std::uint64_t now,bool enabled){
        if(values.size()!=count){values.assign(count,{});for(auto& item:values)item.set(0,now,false);}
        for(size_t i=0;i<count;++i)values[i].set(int(i)==selected&&enabled?1.f:0.f,now,enabled,140);
    }
    float value(size_t i,std::uint64_t now) const{return i<values.size()?values[i].value(now):0.f;}
    bool pending()const{return std::any_of(values.begin(),values.end(),[](const Tween& t){return t.pending;});}
    void settle(std::uint64_t now,bool allowed){for(auto& t:values)t.settle(now,allowed);}
    void clear(){values.clear();}
};
inline std::vector<int> reorderOffsets(const std::vector<std::wstring>& old,const std::vector<std::wstring>& next){
    if(old.size()!=next.size()||old.empty())return {};
    std::vector<int> offsets;
    for(size_t i=0;i<next.size();++i){
        auto found=std::find(old.begin(),old.end(),next[i]);
        if(found==old.end()||std::count(old.begin(),old.end(),next[i])!=1||std::count(next.begin(),next.end(),next[i])!=1)return {};
        offsets.push_back(int(found-old.begin())-int(i));
    }
    if(std::all_of(offsets.begin(),offsets.end(),[](int n){return n==0;}))return {};
    return offsets;
}
constexpr bool widgetButtons(std::string_view type){
    return type=="media"||type=="actions"||type=="agenda"||type=="pomodoro"||type=="stopwatch"||
           type=="focus"||type=="glassfocus"||type=="zenplayer"||type=="ref_neon_focus"||type=="ref_lcd_timer"||
           type=="ref_island_focus"||type=="ref_focus_blocks"||type=="ref_timer_island"||type=="ref_dot_stopwatch"||
           type=="ref_breathe_square"||type=="ref_water_color"||type=="ref_island_media"||type=="ref_audio_island"||type=="soft_media_tile"||type=="soft_shortcuts"||type=="ref_liquid_audio";
}
constexpr bool allowed(bool reduced,bool low,bool battery,bool full,bool locked,bool game,bool busy,bool osMotion){
    return !reduced&&!low&&!battery&&!full&&!locked&&!game&&!busy&&osMotion;
}
constexpr unsigned frameInterval(int limit,bool busy){return busy?83:limit>=30?33:limit>=24?42:67;}
} // namespace ouzen::native_motion
