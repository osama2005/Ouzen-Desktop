#include "../Ouzen.Desktop.Profiles/WorkspacePolicy.hpp"
#include <cassert>
#include <iostream>
using namespace ouzen;
int main(){
    J s{{"schema",1},{"profile","work"},{"automatic",true},{"hideIcons",true},
        {"custom",J::array({J{{"name","Project"},{"base","work"}},J{{"name","desktop"}},J{{"name",""}}})}};
    const J original=s;
    Context ctx{};
    auto steady=compute(s,ctx,false), clean=workspace::visiblePolicy(steady,true);
    assert(clean.hideDock&&clean.hideWidgets&&clean.profile==steady.profile&&clean.base==steady.base&&clean.pause==steady.pause&&clean.hideIcons==steady.hideIcons);
    auto restored=workspace::visiblePolicy(steady,false);
    assert(restored.hideDock==steady.hideDock&&restored.hideWidgets==steady.hideWidgets&&restored.hideIcons==steady.hideIcons);
    assert(s==original);
    assert(workspace::profiles(s).size()==8);
    assert(workspace::adjacentProfile(s,"desktop",false)=="Project");
    assert(workspace::adjacentProfile(s,"Project",true)=="desktop");
    assert(workspace::adjacentProfile(s,"work",true)=="night");
    assert(workspace::adjacentProfile(s,"unknown",true)=="desktop");
    assert(workspace::hotkeyScheme(s)=="off");
    s["workspaceHotkeys"]="arrows";assert(workspace::hotkeyScheme(s)=="arrows");
    s["workspaceHotkeys"]="function";assert(workspace::hotkeyScheme(s)=="function");
    s["workspaceHotkeys"]="unsafe";assert(workspace::hotkeyScheme(s)=="off");
    std::cout<<"PASS clean mask preserves policy and preferences; profile traversal and opt-in shortcuts\n";
}
