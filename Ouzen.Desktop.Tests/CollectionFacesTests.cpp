#include "../Ouzen.Desktop.Profiles/CollectionFaces.hpp"
#include "../Ouzen.Desktop.Widgets/WidgetPreset.hpp"
#include <cassert>
#include <set>
#include <iostream>
using namespace ouzen::collection_faces;
using ouzen::arabic_faces::Date;
int main(){
 std::set<std::string_view> ids;int families[11]{};
 for(auto d:designs){
  assert(ids.insert(d.id).second && d.kind!=Kind::none && find(d.id).kind==d.kind);
  assert(d.collection>=1&&d.collection<=10&&d.category>=1&&d.category<=5);
  assert(d.width>=96&&d.width<=360&&d.height>=52&&d.height<=360);
  ++families[d.collection];
 }
 assert(ids.size()==33 && kind("unknown")==Kind::none);
 for(int i=1;i<=10;i++)assert(families[i]>0);
 assert(families[9]==9&&families[10]==2);
 assert(timerAction(.2f,.8f)==0&&timerAction(.7f,.8f)==1&&timerAction(.5f,.8f)==-1&&timerAction(.2f,.2f)==-1);
 assert(wideAction(.70f,.7f)==0&&wideAction(.85f,.7f)==1&&wideAction(.32f,.7f)==-1);
 assert(mediaAction(.15f,.7f)==0&&mediaAction(.5f,.7f)==1&&mediaAction(.8f,.7f)==2&&mediaAction(.5f,.4f)==-1);
 assert(action(Kind::waterColor,.2f,.8f)==0&&action(Kind::islandMedia,.5f,.8f)==1);
 assert(weather(Kind::softWeatherBlob)&&weather(Kind::softWeatherTile)&&weather(Kind::softWeatherPill));
 assert(fixed(Kind::softWeatherBlob)&&fixed(Kind::softMediaTile)&&fixed(Kind::softShortcuts));
 assert(clock(Kind::softScallopClock)&&clock(Kind::softClockCard));
 assert(metrics("soft_battery_pill")&&metrics("soft_resource_dial")&&!metrics("soft_weather_blob"));
 assert(audio("soft_media_tile")&&!audio("soft_shortcuts"));
 assert(island(Kind::softWeatherPill)&&island(Kind::softBatteryPill)&&!island(Kind::softScallopClock));
 assert(action(Kind::softMediaTile,.15f,.7f)==0&&action(Kind::softMediaTile,.5f,.7f)==1&&action(Kind::softMediaTile,.8f,.7f)==2&&action(Kind::softMediaTile,.5f,.4f)==-1);
 assert(action(Kind::softShortcuts,.15f,.5f)==0&&action(Kind::softShortcuts,.5f,.5f)==1&&action(Kind::softShortcuts,.8f,.5f)==2&&action(Kind::softShortcuts,.32f,.5f)==-1&&action(Kind::softShortcuts,.5f,.05f)==-1);
 assert(action(Kind::softWeatherBlob,.5f,.5f)==-1&&action(Kind::softResourceDial,.5f,.5f)==-1);
 auto t=timerView(61000,2);assert(t.elapsed==61&&t.remaining==59&&!t.complete);
 t=timerView(UINT64_MAX,2);assert(t.complete&&t.remaining==0&&t.part==1);
 assert(timerView(0,0).total==60&&timerView(0,500).total==10800);
 assert(breath(0).phase==0&&breath(4000).phase==1&&breath(15000).remaining==1&&breath(16000).phase==0);
 assert(cellFill(-1,100,50)==-1&&cellFill(50,100,50)==25&&cellFill(127,100,50)==50);
 assert((shiftDays({2024,2,28},1)==Date{2024,2,29}));
 assert((shiftDays({2023,2,28},1)==Date{2023,3,1}));
 assert((shiftDays({2026,1,1},-1)==Date{2025,12,31}));
 assert((shiftDays({1,1,1},-9)==Date{1,1,1}));
 assert((shiftDays({9999,12,31},9)==Date{9999,12,31}));
 auto w=week({2026,1,1},0);assert((w[0]==Date{2025,12,29})&&(w[3]==Date{2026,1,1})&&(w[6]==Date{2026,1,4}));
 assert((week({2026,1,1},1)[3]==Date{2026,1,8}));
 using ouzen::widget_preset::place;
 for(auto d:designs){bool fits=false;for(int slots=1;slots<=3;++slots)if(auto p=place(d.id,slots,12,1920,1080,d.width,d.height,1900,1070,false,false)){
    fits=true;assert(p->x>=0&&p->y>=0&&p->x+p->width<=1920&&p->y+p->height<=1080);
    assert(std::min(p->width,p->height)>=ouzen::widget_preset::minimumShort(d.id));
 }assert(fits);}
 assert(place("soft_scallop_clock",1,12,1920,1080,208,208,0,0,false,false)->width==112);
 assert(place("soft_scallop_clock",2,12,1920,1080,208,208,0,0,false,false)->width==236);
 assert(place("soft_scallop_clock",3,12,1920,1080,208,208,0,0,false,false)->width==360);
 assert(!place("arabic_prayer",1,12,1920,1080,320,208,0,0,false,false));
 assert(place("arabic_prayer",2,12,1920,1080,320,208,0,0,false,false));
 assert(!place("soft_scallop_clock",3,12,350,500,208,208,0,0,false,false));
 assert(!place("soft_scallop_clock",2,12,1920,1080,208,208,1900,0,false,true));
 assert(place("soft_scallop_clock",2,12,1920,1080,208,208,1900,0,true,true)->x==1900);
 std::cout<<"33 unique collection faces across ten families (22 retained + 9 soft shapes + 2 audio); bounded sizes, action hit zones, timer/measurement/date models passed.\n";
}
