#include "../Ouzen.Desktop.Profiles/Rules.hpp"
#include <iostream>
#include <cstdlib>
using namespace ouzen;
int main(){
    int passed=0;
    auto check=[&](bool okay,const char*label){
        if(!okay){std::cerr<<"FAIL "<<label<<'\n';std::exit(1);}
        ++passed;std::cout<<"PASS "<<label<<'\n';
    };
    J s={{"schema",1},{"profile","desktop"},{"walls",{{"*",{{"path","C:\\original.png"}}}}}};
    check(timeAppearancePhase(s,123)==0,"absent schedule off");
    s["timeAppearance"]={{"enabled",true},{"start",1140},{"end",420},
      {"day",{{"wallpaper","C:\\day.jpg"}}},{"night",{{"wallpaper","C:\\night.png"}}}};
    const auto original=s;
    check(timeAppearancePhase(s,1139)==1,"day before night");
    check(timeAppearancePhase(s,1140)==2,"night inclusive start");
    check(timeAppearancePhase(s,0)==2,"overnight crosses midnight");
    check(timeAppearancePhase(s,419)==2,"night before end");
    check(timeAppearancePhase(s,420)==1,"night exclusive end");
    check(timeAppearanceWallpaper(s,1199)=="C:\\night.png","night image");
    check(timeAppearanceWallpaper(s,730)=="C:\\day.jpg","day image");
    check(s==original,"phase selection does not persist wallpaper changes");
    check(timeAppearancePhase(s,1199,true)==0&&timeAppearanceWallpaper(s,1199,true).empty(),"safe disables schedule");
    s["automatic"]=false;
    check(timeAppearancePhase(s,1199)==0,"manual profile mode pauses schedule");
    s["automatic"]=true;
    s["timeAppearance"]["night"]["wallpaper"]="\\\\server\\photo.png";
    check(timeAppearanceWallpaper(s,1199).empty(),"UNC rejected");
    s["timeAppearance"]["night"]["wallpaper"]="C:\\movie.mp4";
    check(timeAppearanceWallpaper(s,1199).empty(),"video rejected");
    s["timeAppearance"]["start"]=420;
    check(!timeAppearancePhase(s,420),"equal times rejected");
    s["timeAppearance"]["start"]=100;
    check(timeAppearancePhase(s,100)==2&&timeAppearancePhase(s,420)==1,"same-day interval");
    auto policy=compute(s,Context{},false);
    check(cadence(s,policy,false,false,false,false)==15000,"idle schedule cadence");
    check(cadence(s,policy,true,false,false,false)==0,"locked cadence sleeps");
    s["timeAppearance"]["start"]="100";
    check(timeAppearancePhase(s,200)==0,"malformed string times rejected");
    check(cadence(s,policy,false,false,false,false)==0,"malformed schedule no timer");
    std::cout<<"PASS scheduled appearance native pure fixtures "<<passed<<"\n";
}
