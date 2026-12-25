#include "../Ouzen.Desktop.Dock/DockMotion.hpp"
#include <cassert>
#include <cmath>
#include <iostream>
using namespace ouzen::dock_motion;
int main(){
    Selection selection;
    selection.set(3,0,100,false);
    assert(selection.value(0,100)==1 && !selection.pending());
    selection.set(3,1,200,true);
    assert(selection.value(0,200)==1 && selection.value(1,200)==0 && selection.pending());
    const float a=selection.value(0,250), b=selection.value(1,250);
    assert(a>0 && a<1 && b>0 && b<1);
    selection.set(3,2,250,true);
    assert(std::abs(selection.value(0,250)-a)<.001 && std::abs(selection.value(1,250)-b)<.001);
    selection.settle(430,true);assert(selection.value(2,430)==1 && !selection.pending());
    selection.set(3,1,450,true);selection.settle(451,false);
    assert(selection.value(1,451)==1 && !selection.pending());
    selection.set(3,-1,500,false);assert(selection.value(1,500)==0&&!selection.pending());
    selection.set(1,0,510,false);assert(selection.value(0,510)==1&&selection.value(3,510)==0);
    for(int room=1;room<160;room++)for(int wanted=16;wanted<128;wanted++){
        auto base=reserveIcon(wanted,room,10,true);
        assert(base>=1 && base<=room);
        auto extra=zoomExtra(base,base+14,room,10);
        assert(extra>=0 && base+extra<=room && base+extra<=base+12);
        assert(extra<=std::max(1,(base*22+50)/100));
    }
    assert(reserveIcon(44,38,10,true)==28 && reserveIcon(44,38,10,false)==38);
    assert(zoomExtra(28,42,38,10)==6);
    assert(zoomExtra(44,66,66,10)==10);
    assert(zoomExtra(16,40,40,10)==4);
    assert(zoomExtra(28,30,38,10)==0);
    assert(foregroundPollMs>=200 && foregroundPollMs<=300);
    std::cout<<"Dock motion: retarget, immediate reduced mode, no overflow in 17,808 icon layouts, and bounded foreground observation passed.\n";
}
