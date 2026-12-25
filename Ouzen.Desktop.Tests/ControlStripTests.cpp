#include "../Ouzen.Desktop.Dock/ControlStrip.hpp"
#include <cassert>
#include <iostream>
using namespace ouzen::control_strip;
int main(){
    assert(face("unknown")==Face::original&&face("glass")==Face::original);
    assert(face("keycaps")==Face::keycaps&&face("ember")==Face::ember&&face("prism")==Face::prism);
    assert(palette(Face::keycaps).tile!=palette(Face::ember).tile&&palette(Face::prism).background!=palette(Face::prism).end);
    assert(!valid("unknown")&&valid("off")&&valid("system")&&valid("media")&&valid("colorful"));
    assert(effective("media",false,false)==Mode::off&&effective("system",true,true)==Mode::off);
    assert(effective("colorful",true,false)==Mode::colorful);
    for(auto m:{Mode::system,Mode::media,Mode::colorful})for(bool vertical:{false,true})for(float scale:{.75f,1.f,1.25f,1.5f,2.f,3.f}){
        auto cells=layout(m,vertical,scale,4096);assert(cells.size()==actions(m).size());
        assert(extent(cells)>0&&!hit(cells,-1)&&!hit(cells,extent(cells)));
        for(auto c:cells){assert(hit(cells,c.begin)->action==c.action&&hit(cells,c.end-1)->action==c.action);}
        assert(layout(m,vertical,scale,extent(cells)-1).empty());
        assert(extent(layout(m,vertical,scale,extent(cells)))==extent(cells));
    }
    assert(!actionable(Action::volume,false)&&!actionable(Action::mute,false)&&actionable(Action::mute,true));
    assert(!actionable(Action::previous,true)&&!actionable(Action::playPause,true)&&!actionable(Action::next,true));
    assert(actionable(Action::files,false)&&actionable(Action::explorer,false));
    assert(steppedVolume(.99f,Action::volumeUp)==1.f&&steppedVolume(.01f,Action::volumeDown)==0.f);
    std::cout<<"PASS control-strip mode safety, 36 DPI/orientation layouts, fixed hit regions, real endpoint capability and unavailable transport guards\n";
}
