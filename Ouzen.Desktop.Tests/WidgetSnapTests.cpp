#include "../Ouzen.Desktop.Widgets/WidgetSnap.hpp"
#include <cassert>
#include <iostream>
#include <random>
using namespace ouzen::widget_snap;
int main(){
    Rect work{0,0,1000,700};
    auto left=align(6,162,8,160,100,100,work,{},proximity(96),12);
    assert(left.x==0 && left.vertical==0 && !left.horizontal);
    auto center=align(448,300,448,304,100,100,work,{},proximity(96),12);
    assert(center.x==450&&center.vertical==500);
    Rect neighbor{100,100,200,200};
    auto gap=align(216,105,216,104,100,100,work,{neighbor},proximity(96),12);
    assert(gap.x==212&&gap.vertical==212&&gap.y==100&&gap.horizontal==100);
    auto avoid=align(205,110,208,112,100,100,work,{neighbor},proximity(96),12);
    assert(avoid.x>=200 && overlap({avoid.x,avoid.y,avoid.x+100,avoid.y+100},neighbor)==0);
    Rect negative{-1600,-500,0,400};
    auto far=align(-1700,-800,-1700,-800,200,100,negative,{},proximity(144),12);
    assert(far.x==-1600&&far.y==-500);
    assert(proximity(96)==10&&proximity(144)==15);
    assert(clampOrigin(200,0,100,300)==0);
    std::mt19937 rng(42);
    for(int i=0;i<2500;++i){
        int x=int(rng()%1300)-150,y=int(rng()%1000)-150,w=20+int(rng()%280),h=20+int(rng()%180);
        auto p=align(x,y,x,y,w,h,work,{neighbor},proximity(96),12);
        assert(p.x>=work.left && p.x+w<=work.right && p.y>=work.top && p.y+h<=work.bottom);
        int bx=clampOrigin(x,work.left,work.right,w),by=clampOrigin(y,work.top,work.bottom,h);
        assert(overlap({p.x,p.y,p.x+w,p.y+h},neighbor)<=overlap({bx,by,bx+w,by+h},neighbor));
    }
    std::cout<<"Smart widget alignment: edges, center, adjacent gap, DPI, negative monitors, collisions and bounds passed.\n";
}
