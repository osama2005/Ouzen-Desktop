#include "../Ouzen.Desktop.Widgets/StudioLayout.hpp"
#include "../Ouzen.Desktop.Profiles/Rules.hpp"
#include <iostream>
#include <stdexcept>
using namespace ouzen;
using namespace ouzen::studio_layout;
int main(){
    int n=0;auto expect=[&](bool b,const char* why){if(!b)throw std::runtime_error(why);++n;std::cout<<"PASS "<<why<<"\n";};
    J item={{"type","composition"},{"studioParts","clock,weather,battery,media"},{"studioLayout","grid"}};
    expect(parts(item)==vector<string>({"clock","weather","battery","media"}),"ordered allowlist");
    expect(parts(J{{"studioParts","media,unknown,clock,media"}})==vector<string>({"media","clock"}),"dedup and reject unknown");
    expect(parts(J{{"studioParts",J::array({"media"})}}).empty(),"non-scalar list rejected");
    expect(parts(J{{"studioParts",string(128,'a')}}).empty(),"bounded damaged list");
    expect(dynamic(item)&&periodicPanel(item),"real time and battery periodic");
    expect(!periodicPanel(J{{"type","composition"},{"studioParts","weather,media"}}),"saved readings and media do not require polling");
    auto ltr=cells(item,340,250,0,12,1,false),rtl=cells(item,340,250,0,12,1,true);
    expect(ltr.size()==4&&rtl.size()==4,"four grid cells");
    expect(ltr[0].x<ltr[1].x&&rtl[0].x>rtl[1].x&&ltr[0].y==rtl[0].y,"RTL mirror geometry");
    expect(ltr[0].y==ltr[1].y&&ltr[1].y<ltr[3].y,"grid row ordering");
    expect(ltr[0].x+ltr[0].w<ltr[1].x&&ltr[0].y+ltr[0].h<ltr[2].y,"grid gap and no overlap");
    auto media=ltr[3];
    for(int i=0;i<3;i++){
        auto x=int(media.x+media.w*(i+.5f)/3.f),y=int(media.y+media.h*.67f);
        expect(mediaHit(media,x,y,1)==i,"media hit matches painted control");
    }
    expect(!mediaHit(media,int(media.x+media.w/2),int(media.y+2),1),"media heading cannot activate");
    expect(!mediaHit(ltr[0],30,30,1),"clock never media");
    expect(!mediaHit(media,int(media.x),int(media.y+media.h*.67f),1),"media gutter cannot activate");
    auto tiny=cells(item,96,52,28,12,1,false);
    expect(tiny.size()==4&&!largeMedia(tiny.back(),1),"tiny widget fails closed");
    expect(cells(item,96,52,52,12,1,false).empty(),"invalid height no layout");
    item["studioParts"]="clock,battery,media";auto odd=cells(item,340,250,0,12,1,false);
    expect(odd.size()==3&&odd[2].w>odd[0].w,"last odd cell uses full row");
    item["studioLayout"]="stack";auto stack=cells(item,340,360,0,12,1,false);
    expect(stack[0].x==stack[1].x&&stack[0].y<stack[1].y&&stack[1].y<stack[2].y,"stack order");
    std::cout<<n<<" studio geometry and safety checks\n";
}
