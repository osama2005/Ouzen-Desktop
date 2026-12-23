#include "../Ouzen.Desktop.Widgets/NativeMotion.hpp"
#include <cassert>
#include <cmath>
#include <iostream>
using namespace ouzen::native_motion;
int main(){
    assert(eased(0,180)==0&&eased(180,180)==1&&eased(190,180)==1);
    float previous=0;for(unsigned i=0;i<=180;++i){auto v=eased(i,180);assert(v>=previous&&v<=1);previous=v;}
    Tween value;value.set(.2f,100,false);value.set(.8f,200,true,220);assert(value.pending&&value.value(200)==.2f&&value.value(310)>.2f&&value.value(310)<.8f);
    value.set(-1,310,true);assert(!value.pending&&value.value(310)==-1);
    value.set(.4f,320,true);assert(!value.pending&&value.value(320)==.4f);
    Hover h;h.set(3,0,10,true);assert(h.pending());h.settle(150,true);assert(!h.pending()&&h.value(0,150)==1);
    h.set(3,1,170,true);float v=h.value(0,205);assert(v>0&&v<1);assert(h.value(1,205)>0&&h.value(1,205)<1);
    h.set(3,2,205,true);assert(std::abs(h.value(0,205)-v)<.0001);
    h.set(3,-1,220,false);assert(!h.pending()&&h.value(0,220)==0&&h.value(1,220)==0);
    auto off=reorderOffsets({L"a",L"b",L"c"},{L"b",L"a",L"c"});assert(off==std::vector<int>({1,-1,0}));
    assert(reorderOffsets({L"a",L"a"},{L"a",L"a"}).empty());
    assert(reorderOffsets({L"a",L"b"},{L"b",L"c"}).empty());
    assert(allowed(false,false,false,false,false,false,false,true));assert(!allowed(true,false,false,false,false,false,false,true));assert(!allowed(false,false,true,false,false,false,false,true));assert(!allowed(false,false,false,false,false,false,false,false));
    assert(frameInterval(30,false)==33&&frameInterval(15,false)==67&&frameInterval(60,true)==83);
    assert(widgetButtons("media")&&!widgetButtons("clock"));
    std::cout<<"Native motion: eased/retargeted hover, honest unknown transition, safe reorder and frame/reduced-motion policy OK.\n";
}
