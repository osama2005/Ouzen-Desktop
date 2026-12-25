#include "../Ouzen.Desktop.Dock/AdaptiveDock.hpp"
#include "../Ouzen.Desktop.Widgets/SmartPerformance.hpp"
#include <cassert>
#include <iostream>

using namespace ouzen;
using namespace ouzen::adaptive_dock;
int main(){
    J item={{"side","bottom"},{"icon",44},{"opacity",92},{"adaptiveRules",J::array({
        {{"app","C:\\App\\Editor.exe"},{"side","top"},{"icon",24},{"opacity",28}},
        {{"app","D:\\Alt\\Editor.exe"},{"side","left"},{"icon",82},{"opacity",100}},
        {{"app","C:\\App\\Disabled.exe"},{"enabled",false},{"side","right"},{"icon",60}},
        {{"app","C:\\App\\Bad.exe"},{"side","unsupported"},{"icon",900},{"opacity",-1}},
        {{"app","\\\\Server\\App.exe"},{"side","right"}}
    })}};
    auto equal=[](const string& a,const string& b){return lower(a)==lower(b);};
    const auto defaults=baseLook(item);
    assert((defaults==Look{"bottom",44,92}));
    assert(lookFor(item,"C:\\App\\Editor.exe",equal)==defaults); // explicit opt-in
    item["adaptiveDock"]=true;
    const auto snapshot=item;
    assert((lookFor(item,"c:\\app\\EDITOR.EXE",equal)==Look{"top",24,28}));
    assert((lookFor(item,"D:\\Alt\\Editor.exe",equal)==Look{"left",82,100}));
    assert(lookFor(item,"C:\\Other\\Editor.exe",equal)==defaults);
    assert(lookFor(item,"C:\\App\\Disabled.exe",equal)==defaults);
    assert(lookFor(item,"",equal)==defaults);
    assert(lookFor(item,"\\\\Server\\App.exe",equal)==defaults);
    assert((lookFor(item,"C:\\App\\Bad.exe",equal)==Look{"bottom",128,12}));
    assert(item==snapshot);
    item["replaceBar"]=true;
    assert(lookFor(item,"C:\\App\\Editor.exe",equal)==defaults);
    item["replaceBar"]=false;
    item["adaptiveRules"]=J::array();
    assert(lookFor(item,"C:\\App\\Editor.exe",equal)==defaults);
    item["adaptiveRules"]=J::array();
    for(int i=0;i<13;++i)item["adaptiveRules"].push_back(snapshot["adaptiveRules"][0]);
    assert(!configured(item));
    Foreground tracker;
    assert(!tracker.observe("A",100));
    assert(!tracker.observe("A",339));
    assert(tracker.observe("A",340)&&tracker.current=="A");
    assert(!tracker.observe("B",500));
    assert(!tracker.observe("A",550)&&tracker.current=="A");
    assert(!tracker.observe("",600));
    assert(tracker.observe("",850)&&tracker.current.empty());
    using namespace ouzen::smart_performance;
    assert(eligible(false,false,true,true,false,false)); // default/opt-out
    assert(!eligible(true,false,false,true,true,false)); // hidden window
    assert(!eligible(true,true,true,true,true,false));   // positive cloak evidence
    assert(!eligible(true,true,false,true,false,false)); // wholly beyond all screens
    assert(eligible(true,true,false,true,true,false));   // includes partial intersection
    assert(eligible(true,true,false,false,false,false)); // uncertainty is not proof
    assert(eligible(true,false,true,true,false,true));   // interaction never suspended
    assert(intervalSeconds(true,true,1)==5 && intervalSeconds(true,true,60)==60);
    assert(intervalSeconds(true,false,1)==1 && intervalSeconds(false,true,1)==1);
    assert(defaultWidgetInterval(false,"date",false)==1);
    assert(defaultWidgetInterval(true,"date",false)==10&&defaultWidgetInterval(true,"ref_week_ribbon",false)==10);
    assert(defaultWidgetInterval(true,"clock",false)==2&&defaultWidgetInterval(true,"clock",true)==1);
    assert(defaultWidgetInterval(true,"cpu",false)==1&&defaultWidgetInterval(true,"ref_neon_focus",false)==1);
    assert(metricsDue(true,true,5000,0));
    assert(!metricsDue(true,true,5999,1000));
    assert(metricsDue(true,true,6000,1000));
    assert(metricsDue(true,false,1001,1000));
    assert(metricsDue(false,true,1001,1000));
    std::uint64_t c=UINT64_MAX-1;count(c);count(c);assert(c==UINT64_MAX);
    std::cout<<"PASS adaptive dock opt-in, exact path, stable observation, restore, bounds, immutable settings, and replacement safety; smart visibility, gameplay floor, immediate opt-out, metric throttling, saturating counters.\n";
}
