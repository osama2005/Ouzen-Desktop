#include "../Ouzen.Desktop.Profiles/ReferenceFaces.hpp"
#include <cassert>
#include <set>
#include <string_view>
using namespace ouzen::reference_faces;
int main(){
    std::set<std::string_view> seen;
    for(auto d:designs){
        assert(seen.insert(d.id).second && kind(d.id)==d.kind && wide(d.id)==d.wide);
    }
    assert(seen.size()==8 && kind("rings")==Kind::none && kind("unsupported")==Kind::none);
    assert(!wide("glassfocus") && wide("zenplayer") && audio("zenplayer") && !audio("terminaltrace"));
    assert(metrics("instrument") && metrics("bento") && metrics("prism") && metrics("terminaltrace") && !metrics("metro"));
    assert(ratio(-1)<0 && ratio(101)<0 && ratio(0)==0 && ratio(50)==.5f && ratio(100)==1);
    assert(hour12(0)==12 && hour12(12)==12 && hour12(23)==11 && hour12(1)==1);
    assert(nextMetric(0)==1 && nextMetric(1)==2 && nextMetric(2)==0);
    assert(focusAction(.2f,.81f)==0 && focusAction(.7f,.81f)==1);
    assert(focusAction(.5f,.81f)==-1 && focusAction(.2f,.5f)==-1 && focusAction(.7f,.94f)==-1);
    assert(mediaAction(0,300)==0 && mediaAction(100,300)==1 && mediaAction(299,300)==2);
    assert(mediaAction(-1,300)==-1 && mediaAction(300,300)==-1 && mediaAction(0,0)==-1);
    assert(dot(0,2,0) && !dot(0,2,1) && dot(8,2,1) && !dot(-1,0,0) && !dot(0,5,0) && !dot(0,0,3));
}
