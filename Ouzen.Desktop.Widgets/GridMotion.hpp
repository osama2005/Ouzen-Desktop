#pragma once
#include "Arrangement.hpp"
#include "NativeMotion.hpp"
#include <cmath>
#include <cstdint>

namespace ouzen::grid_motion {
using widget_grid::Area;
using widget_grid::Point;
constexpr bool equal(Area a,Area b){return a.left==b.left&&a.top==b.top&&a.right==b.right&&a.bottom==b.bottom;}
constexpr bool valid(Area a){return a.left<a.right&&a.top<a.bottom;}
constexpr bool inside(Area a,Area b){return valid(a)&&valid(b)&&a.left>=b.left&&a.top>=b.top&&a.right<=b.right&&a.bottom<=b.bottom;}
constexpr bool contains(Area a,Point p){return p.x>=a.left&&p.x<a.right&&p.y>=a.top&&p.y<a.bottom;}
constexpr Area sweep(Area a,Area b){return {std::min(a.left,b.left),std::min(a.top,b.top),std::max(a.right,b.right),std::max(a.bottom,b.bottom)};}
struct Slide{
    Area from{},to{};
    std::uint64_t started=0;
    static constexpr std::uint64_t duration=180;
    constexpr bool ended(std::uint64_t now)const{return now>=started&&now-started>=duration;}
    Point at(std::uint64_t now)const{
        float f=native_motion::eased(now>=started?now-started:0,duration);
        return {from.left+int(std::lround((to.left-from.left)*f)),from.top+int(std::lround((to.top-from.top)*f))};
    }
    constexpr Area path()const{return sweep(from,to);}
};
// All coordinates are physical pixels. This deliberately rejects even a
// diagonal near-miss inside its bounding rectangle: collision-free movement
// is preferable to trying speculative paths around other desktop controls.
inline std::optional<Slide> plan(Area from,Area to,Area work,Point cursor,
                                 const std::vector<Area>& obstacles,bool allowed,std::uint64_t now){
    if(!allowed||equal(from,to)||!inside(from,work)||!inside(to,work)||
       from.right-from.left!=to.right-to.left||from.bottom-from.top!=to.bottom-to.top)return {};
    const auto path=sweep(from,to);
    if(contains(path,cursor))return {};
    for(auto ob:obstacles)if(!valid(ob)||widget_grid::overlaps(path,ob))return {};
    return Slide{from,to,now};
}
}
