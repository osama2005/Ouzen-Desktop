#pragma once
#include <algorithm>
namespace ouzen::taskbar {
enum class BarHit { Outside, Start, Ouzen, Restore, Links };
inline constexpr BarHit replacementHit(int x,int y,int width,int height,int startEnd,int ouzenEnd,int restoreSize) {
    if(x<0||x>=width||y<0||y>=height) return BarHit::Outside;
    if(x<startEnd) return BarHit::Start;
    if(x<ouzenEnd) return BarHit::Ouzen;
    if(x>=width-restoreSize) return BarHit::Restore;
    return BarHit::Links;
}
inline constexpr int replacementIconSize(int height,int requested,int plainInset,int captionInset,bool labels){
    return std::clamp(requested,1,std::max(1,height-(labels?captionInset:plainInset)));
}
}
