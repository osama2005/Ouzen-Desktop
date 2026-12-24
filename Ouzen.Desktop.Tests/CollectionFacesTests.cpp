#include "../Ouzen.Desktop.Profiles/CollectionFaces.hpp"
#include <cassert>
#include <set>
#include <iostream>
using namespace ouzen::collection_faces;
using ouzen::arabic_faces::Date;
int main(){
 std::set<std::string_view> ids;int families[9]{};
 for(auto d:designs){
  assert(ids.insert(d.id).second && d.kind!=Kind::none && find(d.id).kind==d.kind);
  assert(d.collection>=1&&d.collection<=8&&d.category>=1&&d.category<=5);
  assert(d.width>=96&&d.width<=320&&d.height>=52&&d.height<=208);
  ++families[d.collection];
 }
 assert(ids.size()==22 && kind("unknown")==Kind::none);
 for(int i=1;i<=8;i++)assert(families[i]>0);
 assert(timerAction(.2f,.8f)==0&&timerAction(.7f,.8f)==1&&timerAction(.5f,.8f)==-1&&timerAction(.2f,.2f)==-1);
 assert(wideAction(.70f,.7f)==0&&wideAction(.85f,.7f)==1&&wideAction(.32f,.7f)==-1);
 assert(mediaAction(.15f,.7f)==0&&mediaAction(.5f,.7f)==1&&mediaAction(.8f,.7f)==2&&mediaAction(.5f,.4f)==-1);
 assert(action(Kind::waterColor,.2f,.8f)==0&&action(Kind::islandMedia,.5f,.8f)==1);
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
 std::cout<<"22 unique collection faces across eight families; bounded sizes, action hit zones, timer/measurement/date models passed.\n";
}
