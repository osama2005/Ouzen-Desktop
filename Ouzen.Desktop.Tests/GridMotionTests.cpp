#include "../Ouzen.Desktop.Widgets/GridMotion.hpp"
#include <cassert>
#include <iostream>
using namespace ouzen::grid_motion;
int main(){
    Area work{0,0,900,600},old{10,10,110,110},next{50,30,150,130};
    auto m=plan(old,next,work,{400,400},{},true,1000);
    assert(m&&m->at(1000).x==10&&m->at(1000).y==10);
    auto halfway=m->at(1090);assert(halfway.x>10&&halfway.x<50&&halfway.y>10&&halfway.y<30);
    assert(m->ended(1180)&&m->at(1180).x==50&&m->at(1500).y==30);
    assert(!plan(old,next,work,{45,45},{},true,1000)); // pointer
    assert(!plan(old,next,work,{400,400},{Area{111,10,120,20}},true,1000)); // swept overlap
    assert(!plan(old,next,work,{400,400},{Area{20,20,20,30}},true,1000)); // uncertain obstacle
    assert(!plan(old,{50,30,160,130},work,{400,400},{},true,1000)); // resized
    assert(!plan(old,{-1,20,99,120},work,{400,400},{},true,1000)); // outside monitor
    assert(!plan(old,old,work,{400,400},{},true,1000)); // unchanged
    assert(!plan(old,next,work,{400,400},{},false,1000)); // reduced / capture / display change
    assert(plan(old,next,work,{400,400},{Area{150,30,200,130}},true,1000)); // exactly touching boundary
    assert(plan({-200,20,-100,120},{-180,40,-80,140},{-900,0,0,600},{50,10},{},true,1000));
    std::cout<<"Grid motion: same size/monitor, cursor and swept collision guards, exact bounded endpoint and no-motion fallbacks OK.\n";
}
