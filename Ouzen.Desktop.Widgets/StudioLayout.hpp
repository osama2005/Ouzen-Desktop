#pragma once
#include <algorithm>
#include <array>
#include <cmath>
#include <optional>
#include <string>
#include <vector>
#include <nlohmann/json.hpp>

// Pure, bounded layout and hit-testing. Persist a scalar list rather than new
// nested state so existing settings/backup formats continue to round-trip.
namespace ouzen::studio_layout {
using std::string;
using std::vector;
using J=nlohmann::json;
inline bool known(const string& part) {
    return part=="clock" || part=="weather" || part=="battery" || part=="media";
}
inline vector<string> parts(const J& item) {
    vector<string> result;
    auto found=item.find("studioParts");
    if(found==item.end() || !found->is_string())return result;
    const auto& text=found->get_ref<const string&>();
    if(text.size()>64)return result;
    for(size_t from=0;from<text.size();){
        auto end=text.find(',',from);
        auto part=text.substr(from,end-from);
        if(known(part)&&std::find(result.begin(),result.end(),part)==result.end())result.push_back(part);
        if(end==string::npos)break;
        from=end+1;
    }
    return result;
}
inline bool dynamic(const J& item) {
    const auto list=parts(item);
    return std::find(list.begin(),list.end(),"clock")!=list.end()||
           std::find(list.begin(),list.end(),"battery")!=list.end();
}
inline bool grid(const J& item) {
    auto value=item.find("studioLayout");
    return value!=item.end()&&value->is_string()&&*value=="grid";
}
struct Cell { string part; float x,y,w,h; };
inline vector<Cell> cells(const J& item,int width,int height,int top,int padding,float scale,bool rtl){
    const auto list=parts(item);
    if(list.empty()||width<=0||height<=0||top<0||top>=height||!std::isfinite(scale)||scale<=0)return {};
    // Reserve the bottom/right resize handle and make malformed small cards safe.
    const float spaceX=std::min(float(std::max(0,padding)),width*.12f);
    const float spaceY=std::min(float(std::max(0,padding)),(height-top)*.1f);
    const float left=spaceX,right=width-spaceX,up=top+spaceY,down=height-spaceY;
    const int cols=grid(item)&&list.size()>1?2:1;
    const int rows=(int(list.size())+cols-1)/cols;
    const float gap=std::min({8.f*scale,(right-left)/(cols*5.f),(down-up)/(rows*5.f)});
    const float dy=(down-up-gap*(rows-1))/rows;
    if(dy<=0)return {};
    vector<Cell> result;
    for(size_t i=0;i<list.size();++i){
        const int row=int(i)/cols, remaining=int(list.size())-row*cols;
        const int columns=std::min(cols,remaining);
        int column=int(i)%cols;
        if(rtl)column=columns-column-1;
        const float dx=(right-left-gap*(columns-1))/columns;
        if(dx<=0)return {};
        result.push_back({list[i],left+column*(dx+gap),up+row*(dy+gap),dx,dy});
    }
    return result;
}
inline bool largeMedia(const Cell& c,float scale) {return c.w>=100.f*scale&&c.h>=45.f*scale;}
// Media is always left-to-right (previous, play/pause, next), even when the
// arrangement itself follows RTL. Only the drawn controls accept actions.
inline std::optional<int> mediaHit(const Cell& c,int x,int y,float scale) {
    if(c.part!="media"||!largeMedia(c,scale))return {};
    const float r=std::min({18.f*scale,c.w/9.f,c.h*.27f}), cy=c.y+c.h*.67f;
    for(int i=0;i<3;++i){
        const float cx=c.x+c.w*(i+.5f)/3.f;
        if(std::abs(x-cx)<=r&&std::abs(y-cy)<=r)return i;
    }
    return {};
}
} // namespace ouzen::studio_layout
