#pragma once
#include "../Ouzen.Desktop.Profiles/CollectionFaces.hpp"
#include <algorithm>
#include <optional>
#include <string_view>
namespace ouzen::widget_preset {
// Only intrinsically square designs get square slot presets; wide faces and
// hand-sized rectangular layouts retain their ordinary width/height editor.
constexpr bool square(std::string_view type){
    if(auto d=collection_faces::find(type);d.kind!=collection_faces::Kind::none)return d.width==d.height;
    return type=="analog"||type=="compass"||type=="yearprogress"||type=="rings"||type=="waves"||
           type=="dial"||type=="cells"||type=="orbit"||type=="water"||type=="focus"||
           type=="instrument"||type=="glassfocus"||type=="arabic_date"||type=="arabic_month";
}
constexpr int minimumShort(std::string_view type){
    if(collection_faces::weather(collection_faces::kind(type))||type=="weather"||type=="forecast"||
       type=="weeklyweather"||type=="soft_media_tile"||type=="soft_shortcuts"||type=="ref_week_ribbon")return 88;
    if(type=="calendar"||type=="planner"||type=="notes"||type=="todo"||type=="agenda"||type=="appointments"||
       type=="worldcities"||type=="launchergroup"||type=="composition"||type=="arabic_month"||type=="arabic_prayer"||type=="ref_reactive_disc"||type=="ref_liquid_audio"||
       type=="ref_water_color"||type=="ref_ram_grid"||type=="yearprogress"||type=="soft_resource_dial")return 144;
    return 70;
}
struct Result {int width,height,x,y;};
constexpr std::optional<Result> place(std::string_view type,int slots,int gap,int workWidth,int workHeight,int oldWidth,int oldHeight,int x,int y,bool automatic,bool locked){
    if(slots<1||slots>3||workWidth<=0||workHeight<=0||oldWidth<96||oldHeight<52)return {};
    const int size=112*slots+std::clamp(gap,0,64)*(slots-1);
    int width=size,height=size;
    if(!square(type)){
        if(oldWidth>=oldHeight)height=(size*oldHeight+oldWidth/2)/oldWidth;
        else width=(size*oldWidth+oldHeight/2)/oldHeight;
    }
    // Disable unsuitable small or clipped sizes. Never stretch a rectangular
    // face or silently reduce a claimed square grid preset.
    if(width<96||height<52||std::min(width,height)<minimumShort(type)||width>workWidth||height>workHeight)return {};
    if(automatic)return Result{width,height,x,y};
    const int nx=std::clamp(x,0,workWidth-width),ny=std::clamp(y,0,workHeight-height);
    if(locked&&(nx!=x||ny!=y))return {};
    return Result{width,height,nx,ny};
}
}
