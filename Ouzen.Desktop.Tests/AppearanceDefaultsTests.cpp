#include "../Ouzen.Desktop.Storage/AppearanceDefaults.hpp"
#include <cassert>
#include <iostream>

using namespace ouzen;
int main() {
    int count=0;
    J old{{"schema",1},{"theme","Ouzen Blue"},{"accent","#287EFF"},{"widgets",J::array({J{{"id","clock"},{"accent","#112233"}}})},
          {"docks",J::array({J{{"id","dock"},{"bg","#111111"}}})},{"walls",J{{"*",J{{"path","C:\\example.jpg"}}}}},{"startup",true}};
    auto implicit=old;
    assert(appearance_defaults::upgradeImplicit(implicit));
    assert(implicit["appearance"]=="dark"&&implicit["accent"]=="#5CC8FF"&&implicit["theme"]=="Ouzen Glass"&&implicit["workspacePalette"]=="glass");
    ++count;
    assert(implicit["widgets"]==old["widgets"]&&implicit["docks"]==old["docks"]&&implicit["walls"]==old["walls"]&&implicit["startup"]==true);
    assert(!appearance_defaults::upgradeImplicit(implicit));
    ++count;
    for(const char *mode:{"light","dark","system"}){
        auto saved=old;saved["appearance"]=mode;auto copy=saved;
        assert(!appearance_defaults::upgradeImplicit(saved)&&saved==copy);
        ++count;
    }
    for(auto [key,value]:std::initializer_list<std::pair<const char*,J>>{
        {"workspacePalette","graphite"},{"theme","Forest"},{"accent","#112233"},
        {"workspaceThemeBackground","#FFFFFF"},{"workspaceThemeForeground","#000000"},{"workspaceAppearanceUndo",J::object()}}){
        auto saved=old;saved[key]=value;auto copy=saved;
        assert(!appearance_defaults::upgradeImplicit(saved)&&saved==copy);
        ++count;
    }
    J partial{{"schema",1},{"lang","ar"}};
    assert(appearance_defaults::upgradeImplicit(partial)&&partial["lang"]=="ar"&&partial["appearance"]=="dark");
    ++count;
    std::cout<<"PASS appearance defaults and explicit preference protection "<<count<<" checks\n";
}
