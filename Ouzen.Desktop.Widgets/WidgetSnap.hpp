#pragma once
#include <algorithm>
#include <vector>
#include <optional>
#include <cstdint>
#include <cstdlib>

namespace ouzen::widget_snap {
struct Rect { int left,top,right,bottom; };
struct Result { int x,y;std::optional<int> vertical,horizontal; };
constexpr int proximity(int dpi) { return std::clamp((std::max(96,dpi)*10+95)/96,6,32); }
constexpr int clampOrigin(int raw,int lo,int hi,int extent) {return std::clamp(raw,lo,std::max(lo,hi-extent));}
inline int64_t overlap(Rect a,Rect b) {
    return int64_t(std::max(0,std::min(a.right,b.right)-std::max(a.left,b.left)))*
           std::max(0,std::min(a.bottom,b.bottom)-std::max(a.top,b.top));
}
inline int64_t collisions(Rect r,const std::vector<Rect>& neighbors) {
    int64_t n=0;for(auto b:neighbors)n+=overlap(r,b);return n;
}
struct Candidate {int pos;std::optional<int> guide;int distance;};
inline std::vector<Candidate> candidates(int raw,int baseline,int extent,int low,int high,int threshold,int gap,
                                         const std::vector<Rect>& others,bool horizontal) {
    std::vector<Candidate> out{{baseline,std::nullopt,std::abs(baseline-raw)}};
    auto add=[&](int target,int anchor){
        int pos=target-anchor;
        if(pos<low || pos+extent>high || std::abs(pos-raw)>threshold)return;
        if(std::none_of(out.begin()+1,out.end(),[&](const Candidate& c){return c.pos==pos;}))
            out.push_back({pos,target,std::abs(pos-raw)});
    };
    add(low,0);add(high,extent);add(low+(high-low)/2,extent/2);
    for(auto r:others){
        int a=horizontal?r.left:r.top,b=horizontal?r.right:r.bottom;
        add(a,0);add(b,extent);add(a+(b-a)/2,extent/2);
        add(a-gap,extent);add(b+gap,0);
    }
    std::stable_sort(out.begin()+1,out.end(),[](const Candidate& a,const Candidate& b){return a.distance<b.distance;});
    if(out.size()>7)out.resize(7); // bounded pair search during each drag message
    return out;
}
inline Result align(int rawX,int rawY,int gridX,int gridY,int w,int h,Rect work,
                    const std::vector<Rect>& others,int threshold,int gap) {
    int x=clampOrigin(rawX,work.left,work.right,w),y=clampOrigin(rawY,work.top,work.bottom,h);
    int gx=clampOrigin(gridX,work.left,work.right,w),gy=clampOrigin(gridY,work.top,work.bottom,h);
    auto collision=[&](int vx,int vy){return collisions({vx,vy,vx+w,vy+h},others);};
    auto rawCost=collision(x,y),gridCost=collision(gx,gy);
    if(gridCost>rawCost){gx=x;gy=y;gridCost=rawCost;}
    auto xs=candidates(x,gx,w,work.left,work.right,threshold,gap,others,true);
    auto ys=candidates(y,gy,h,work.top,work.bottom,threshold,gap,others,false);
    Result best{gx,gy,{},{}};int64_t bestCost=gridCost;int bestCount=0,bestDistance=0;
    for(auto a:xs)for(auto b:ys){
        auto cost=collision(a.pos,b.pos);int count=int(bool(a.guide))+int(bool(b.guide));
        if(cost>gridCost)continue; // never introduce an additional overlap
        int distance=a.distance+b.distance;
        if(cost<bestCost || (cost==bestCost && (count>bestCount || (count==bestCount && distance<bestDistance)))){
            best={a.pos,b.pos,a.guide,b.guide};bestCost=cost;bestCount=count;bestDistance=distance;
        }
    }
    return best;
}
} // namespace ouzen::widget_snap
