#include "../Ouzen.Desktop.Widgets/WidgetRenderStats.hpp"
#include <cassert>
#include <iostream>
using namespace ouzen::widget_render_stats;
int main(){
    Sample s;s.record("a",5000);assert(!s.active()&&s.ranked().empty());
    s.start({{"a","Static","clock",0,0},{"b","Audio","waves",30,50},{"c","Graph","trace",99,99}});
    assert(s.active()&&s.watching("b")&&!s.watching("unseen"));
    s.record("b",1000);s.record("b",6000);s.record("c",4000);s.record("unseen",99999);
    auto r=s.ranked();assert(r.size()==3&&r[0].target.id=="b"&&r[0].frames==2&&r[0].totalUs==7000&&r[0].maxUs==6000&&r.back().frames==0);
    s.stop();s.record("b",1000000);assert(!s.watching("b")&&s.ranked()[0].totalUs==7000);
    s.start({{"b","Same","waves"},{"b","duplicate","notes"}});
    for(uint32_t i=0;i<Sample::maxFrames+10;++i)s.record("b",999999999999ULL);
    r=s.ranked();assert(r.size()==1&&r[0].frames==Sample::maxFrames&&r[0].maxUs==60000000ULL);
    assert(r[0].totalUs==uint64_t(Sample::maxFrames)*60000000ULL);
    std::vector<Target> targets;for(size_t i=0;i<200;++i)targets.push_back({std::to_string(i),"name","clock"});
    s.start(targets);assert(s.ranked().size()==Sample::maxWidgets);
    std::cout<<"Render diagnostic model: opt-in, identifiers, ranking, zero-frame, bounds, and stop passed.\n";
}
