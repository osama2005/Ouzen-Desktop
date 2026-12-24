#include "../Ouzen.Desktop.Widgets/AdvancedWidgetRules.hpp"
#include "../Ouzen.Desktop.Profiles/Rules.hpp"
#include <cassert>
#include <iostream>
using namespace ouzen;
using namespace advanced_widget;
int main(){
    assert(appearancePhase("off",0,0)==0);
    assert(appearancePhase("time",419,1)==2&&appearancePhase("time",420,0)==1);
    assert(appearancePhase("time",1139,0)==1&&appearancePhase("time",1140,1)==2);
    assert(!appearancePhase("time",-1,0)&&!appearancePhase("time",1440,1));
    assert(appearancePhase("ac",0,0)==2&&appearancePhase("ac",0,1)==1&&!appearancePhase("ac",0,-1));
    assert(eligibleRate(true,true,false,12500)&&eligibleRate(true,false,true,-1000));
    assert(!eligibleRate(false,true,false,1000)&&!eligibleRate(true,true,false,-1000));
    assert(!eligibleRate(true,false,true,1000)&&!eligibleRate(true,true,true,1000));
    assert(!eligibleRate(true,false,false,0)&&!eligibleRate(true,true,false,INT32_MIN));
    assert(!eligibleRate(true,true,false,1000001)&&!eligibleRate(true,false,true,-1000001));
    assert(rowIndex(22,22,105,3)==0);
    assert(rowIndex(48,22,105,3)==0&&rowIndex(49,22,105,3)==1);
    assert(rowIndex(76,22,105,3)==1&&rowIndex(77,22,105,3)==2);
    assert(rowIndex(104,22,105,3)==2&&rowIndex(105,22,105,3)==-1);
    assert(rowIndex(21,22,105,3)==-1&&rowIndex(50,22,105,0)==-1&&rowIndex(50,22,105,9)==-1);
    assert(periodicPanel(J{{"type","powerdetail"}}));
    assert(periodicPanel(J{{"type","appointments"}}));
    assert(periodicPanel(J{{"type","worldcities"}}));
    assert(!periodicPanel(J{{"type","weeklyweather"}}));
    assert(!periodicPanel(J{{"type","launchergroup"}}));
    assert(periodicPanel(J{{"type","weeklyweather"},{"adaptiveWidget","time"}}));
    assert(periodicPanel(J{{"type","ref_water_color"},{"adaptiveWidget","ac"}}));
    assert(!periodicPanel(J{{"type","ref_water_color"},{"adaptiveWidget","off"}}));
    std::cout<<"PASS advanced widget scheduling, battery rate validity and exact launcher row mapping\n";
}
