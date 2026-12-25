#pragma once
#include "../Ouzen.Desktop.Widgets/NativeMotion.hpp"
namespace ouzen::dock_motion {
// A settled visual selection survives reduced-motion mode. Only the
// interpolation is disabled. Re-target from the currently displayed value.
struct Selection {
    std::vector<native_motion::Tween> values;
    void set(size_t count,int selected,std::uint64_t now,bool animate,unsigned duration=180){
        if(values.size()!=count){
            values.assign(count,{});
            for(auto& v:values)v.set(0,now,false);
        }
        for(size_t i=0;i<count;++i)
            values[i].set(static_cast<int>(i)==selected?1.f:0.f,now,animate,duration);
    }
    float value(size_t i,std::uint64_t now)const{return i<values.size()?values[i].value(now):0.f;}
    bool pending()const{return std::any_of(values.begin(),values.end(),[](const auto& t){return t.pending;});}
    void settle(std::uint64_t now,bool animate){for(auto& t:values)t.settle(now,animate);}
    void clear(){values.clear();}
};
// Nominal icon size and hover geometry never exceed its allocated slot,
// content height, or the adjacent caption. Use a cushion on compact bars.
constexpr int reserveIcon(int requested,int room,int growth,bool zoom) {
    return std::clamp(requested,1,std::max(1,room-(zoom?std::max(0,growth):0)));
}
constexpr int zoomExtra(int icon,int unit,int room,int wanted) {
    // Keep small icons from jumping disproportionately while retaining fixed hit slots.
    const int proportional=std::max(1,(icon*22+50)/100);
    return std::max(0,std::min({wanted,proportional,unit-icon-2,room-icon}));
}
constexpr int foregroundPollMs=220;
}
