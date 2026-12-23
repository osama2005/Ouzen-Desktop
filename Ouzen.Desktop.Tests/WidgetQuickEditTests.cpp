#include "../Ouzen.Desktop.Widgets/WidgetEditModel.hpp"
#include <cassert>
#include <iostream>
using namespace ouzen;
using namespace ouzen::widget_edit;
int main() {
    J orig={{"id","one"},{"type","notes"},{"text","one"},{"width",280},{"bg","#111222"},{"fg","#FFFFFF"},{"night",true}};
    J other={{"id","two"},{"type","notes"},{"text","two"},{"width",300}};
    J latest=orig;latest["x"]=42;latest["bg"]="#334455";
    J s={{"widgets",J::array({other,latest})},{"unrelated",true}};
    assert(find(s,"one","notes")==1);
    assert(merge(s,"one","notes",J{{"widgetTheme","light"},{"text","ملاحظة\nجديدة"},{"width",320}},orig));
    const auto& w=s["widgets"][1];
    assert(w["text"]=="ملاحظة\nجديدة" && w["width"]==320 && w["x"]==42);
    assert(w["bg"]=="#334455" && !w.contains("fg") && w["night"]==false);
    assert(s["widgets"][0]==other && s["unrelated"]==true);
    J prior=s;
    assert(!merge(s,"one","notes",J{{"id","two"}},orig)&&s==prior);
    assert(!merge(s,"one","notes",J{{"width",2}},orig)&&s==prior);
    assert(!merge(s,"one","notes",J{{"opacity",101}},orig)&&s==prior);
    assert(!merge(s,"one","notes",J{{"widgetTheme","unknown"}},orig)&&s==prior);
    assert(!merge(s,"one","notes",J{{"fg","oops"}},orig)&&s==prior);
    assert(!merge(s,"one","wrong-type",J{{"width",420}},orig)&&s==prior);
    assert(!merge(s,"missing","notes",J{{"width",420}},orig)&&s==prior);
    assert(merge(s,"one","notes",J{{"style","glass"},{"opacity",45},{"island",true}},orig));
    assert(s["widgets"][1]["style"]=="glass" && s["widgets"][1]["opacity"]==45 && s["widgets"][1]["island"]==true);
    assert(s["widgets"][1]["bg"]=="#334455" && s["widgets"][0]==other);
    s["widgets"].push_back(orig);prior=s;
    assert(!find(s,"one","notes") && !merge(s,"one","notes",J{{"width",420}},orig)&&s==prior);
    assert(integer(L" ١٦٠٠ ",96,1600)==1600);
    assert(integer(L"−۷۲۰",-720,840)==-720);
    assert(integer(L"+42",0,100)==42);
    assert(!integer(L"9999999999999999999",0,1600));
    assert(!integer(L"12.4",0,100));
    assert(!integer(L"",0,100));
    assert(!integer(L"12foo",0,100));
    assert(!integer(L"-",0,100));
    assert(!integer(L"95",96,1600));
    assert(color("") && color("#AB12ef") && !color("AB12ef") && !color("#112xyz"));
    std::cout << "Widget editor identity, concurrent merge, validation, and Arabic numeric input passed.\n";
}
