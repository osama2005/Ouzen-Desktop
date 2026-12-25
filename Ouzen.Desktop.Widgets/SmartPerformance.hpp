#pragma once
#include <algorithm>
#include <cstdint>
#include <string_view>

namespace ouzen::smart_performance {
// Only skip work with positive evidence: a non-visible/cloaked window,
// or a window whose verified rectangle intersects no attached display.
// Unknown monitor/rectangle state remains eligible. A partially visible
// window remains eligible; the mere presence of another app proves nothing.
inline bool eligible(bool enabled,bool visible,bool cloaked,bool geometryKnown,bool onDisplay,bool interactive){
    return !enabled||interactive||(visible&&!cloaked&&(!geometryKnown||onDisplay));
}
inline int intervalSeconds(bool enabled,bool gaming,int normal){
    return enabled&&gaming?std::max(5,normal):normal;
}
// Opt-in economy only changes defaults for slow-changing day/minute faces.
// Explicit refresh values, animation, timers and metric sampling stay untouched.
inline int defaultWidgetInterval(bool enabled,std::string_view face,bool seconds){
    if(!enabled)return 1;
    if(face=="date"||face=="calendar"||face=="week"||face=="planner"||
       face=="arabic_weekday"||face=="arabic_date"||face=="arabic_dualdate"||face=="arabic_month"||
       face=="ref_mono_date"||face=="ref_week_ribbon")return 10;
    if(!seconds&&(face=="clock"||face=="world"||face=="arabic_clock"))return 2;
    return 1;
}
inline bool metricsDue(bool enabled,bool gaming,std::uint64_t now,std::uint64_t last){
    return !enabled||!gaming||!last||now<last||now-last>=5000;
}
inline void count(std::uint64_t& value){
    if(value<UINT64_MAX)++value;
}
} // namespace ouzen::smart_performance
