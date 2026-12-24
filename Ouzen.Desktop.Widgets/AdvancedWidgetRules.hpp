#pragma once
#include <algorithm>
#include <cstdint>
#include <string_view>

namespace ouzen::advanced_widget {
constexpr int appearancePhase(std::string_view mode,int minute,int ac) {
    if(mode=="time"&&minute>=0&&minute<1440)return (minute<420||minute>=1140)?2:1;
    if(mode=="ac"&&(ac==0||ac==1))return ac?1:2;
    return 0; // unknown/off: retain saved design
}
constexpr bool eligibleRate(bool batteryPresent,bool charging,bool discharging,std::int32_t milliwatts) {
    // The Windows ULONG is semantically signed LONG; ignore reserved and
    // implausible/contradictory readings rather than invent a wattage.
    return batteryPresent && milliwatts!=INT32_MIN && milliwatts!=0 &&
        milliwatts>=-1000000 && milliwatts<=1000000 &&
        ((charging&&!discharging&&milliwatts>0)||(!charging&&discharging&&milliwatts<0));
}
constexpr int rowIndex(int y,int top,int height,int count) {
    if(count<1||count>8||top<0||height<=top||y<top||y>=height)return -1;
    for(int i=0;i<count;i++)if(y<top+(height-top)*(i+1)/count)return i;
    return -1;
}
}
