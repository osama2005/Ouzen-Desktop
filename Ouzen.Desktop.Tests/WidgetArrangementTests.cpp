#include "../Ouzen.Desktop.Widgets/Arrangement.hpp"
#include "../Ouzen.Desktop.Widgets/WidgetAppearance.hpp"
#include <cassert>
#include <iostream>
#include <random>

using namespace ouzen;
using namespace widget_grid;
static std::optional<Point> brute(Area a, int w, int h, int gap, bool rtl, const std::vector<Taken>& taken) {
    for (int y = a.top + gap; y + h <= a.bottom - gap; ++y) {
        for (int i = a.left + gap; i + w <= a.right - gap; ++i) {
            const int x = rtl ? a.right - gap - w - i + a.left + gap : i;
            Area card{x,y,x+w,y+h};
            if (std::none_of(taken.begin(), taken.end(), [&](auto ob) {return overlaps(card,ob.area,std::max(gap,ob.gap));}))
                return Point{x,y};
        }
    }
    return {};
}
static void at(std::optional<Point> p, int x, int y) {assert(p && p->x==x && p->y==y);}
int main() {
    assert(gapPx(12,96)==12 && gapPx(12,144)==18 && gapPx(12,192)==24);
    assert(gapPx(200,96)==64 && gapPx(-1,144)==0);
    Area wide{0,0,640,360};
    std::vector<Taken> spots;
    at(locate(wide,180,120,12,false,spots),12,12);
    at(locate(wide,180,120,12,true,spots),448,12);
    spots.push_back({{12,12,192,132},12});
    spots.push_back({{240,12,430,132},0});
    at(locate(wide,180,120,12,false,spots),442,12);
    at(locate(wide,200,120,12,false,spots),12,144);
    assert(!locate(wide,640,120,12,false,spots));
    assert(!locate({0,0,140,100},100,80,12,true,{}));
    assert(!locate(wide,-10,120,0,false,{}));
    assert(!locate(wide,100,100,1,false,{{{0,0,640,360},0}}));
    at(locate({-1280,-100,0,620},270,180,18,true,spots),-288,-82);
    at(locate({0,-100,1280,620},270,180,18,false,{{{-1000,0,-50,180},18}}),18,-82);
    at(locate(wide,100,60,0,false,{{{-100,-100,-1,200},0}}),0,0);

    std::mt19937 gen(140);
    int scenarios=0;
    for (int n=0; n<4000; ++n) {
        Area a{-6,-5,25,23};
        std::vector<Taken> obs;
        const int k = gen()%9;
        for (int i=0; i<k; ++i) {
            const int x=int(gen()%47)-13,y=int(gen()%39)-12;
            obs.push_back({{x,y,x+int(gen()%16)+1,y+int(gen()%12)+1},int(gen()%6)});
        }
        const int w=int(gen()%29)+1,h=int(gen()%25)+1,gap=gen()%7;
        for(bool rtl : {false,true}) {
            const auto expected=brute(a,w,h,gap,rtl,obs);
            const auto result=locate(a,w,h,gap,rtl,obs);
            assert(expected.has_value()==result.has_value());
            if(expected) at(result,expected->x,expected->y);
            ++scenarios;
        }
    }
    using namespace widget_appearance;
    assert(dark("system",false,true) && !dark("system",true,false));
    assert(dark("dark",false,false) && !dark("light",true,true));
    assert(dark("",true,false) && !dark("invalid",false,true));
    assert(arrivalAlpha(0)<.2f && arrivalAlpha(90)>arrivalAlpha(0) && arrivalAlpha(180)==1 && arrivalAlpha(900)==1);
    assert(corner(2,300,100,true)==49 && corner(13,200,200,false)==13);
    assert(background("transparent") < background("glass") && background("glass") < background("solid"));
    std::cout << scenarios << " grid positions compared with a pixel-by-pixel reference; focused DPI, appearance and overflow checks passed\n";
}
