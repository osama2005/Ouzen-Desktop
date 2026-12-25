#include "../Ouzen.Desktop.Dock/DesktopDockPolicy.hpp"
#include <cassert>
#include <iostream>
using namespace ouzen;
using namespace ouzen::desktop_dock;
int main(){
    J absent=J::object();assert(onlyDesktop(absent)&&!replacementRequested(absent));
    J dock={{"id","one"},{"type","dock"},{"items",J::array({"C:\\apps\\First.exe","C:\\apps\\Second.lnk"})},{"replaceBar",true}};
    assert(onlyDesktop(dock)&&!replacementRequested(dock));
    dock["desktopOnly"]=false;assert(replacementRequested(dock));
    for(auto fg:{Foreground::ordinary,Foreground::taskbar,Foreground::ownEditor,Foreground::unavailable})
        assert(!shouldShow(true,fg,false,true));
    assert(shouldShow(true,Foreground::desktop,false,true));assert(shouldShow(true,Foreground::desktopDrag,false,true));
    assert(!shouldShow(true,Foreground::desktop,true,true));assert(!shouldShow(true,Foreground::desktop,false,false));
    assert(shouldShow(false,Foreground::ordinary,false,true));
    assert(isShellDesktopClass(L"Progman")&&isShellDesktopClass(L"WorkerW")&&!isShellDesktopClass(L"CabinetWClass"));
    assert(isTaskbarClass(L"Shell_TrayWnd")&&!isShellDesktopClass(L"Shell_TrayWnd"));
    assert(clockText(0,4,true,false)==L"12:04 AM");assert(clockText(12,5,true,true)==L"12:05 م");
    assert(clockText(23,59,false,false)==L"23:59");
    J state={{"docks",J::array({dock, J{{"id","two"},{"type","dock"},{"items",J::array({"C:\\other.exe"})}}})}};
    J before=state;assert(merge(state,"one",J{{"desktopOnly",true},{"icon",56},{"spacing",20},{"opacity",78},{"clock12",true},{"showClock",true}}));
    assert(!flag(state["docks"][0],"replaceBar")&&state["docks"][0]["items"]==before["docks"][0]["items"]&&state["docks"][1]==before["docks"][1]);
    auto prior=state;assert(!merge(state,"one",J{{"replaceBar",true}})&&state==prior);
    assert(!merge(state,"one",J{{"opacity",101}})&&state==prior);
    assert(!merge(state,"one",J{{"items",J::array()}})&&state==prior);
    assert(!merge(state,"one",J{{"style","unknown"}})&&state==prior);
    assert(!merge(state,"one",J{{"controlStrip","unknown"}})&&state==prior);
    assert(merge(state,"one",J{{"style","prism"},{"controlStrip","colorful"}}));
    assert(str(state["docks"][0],"bg")=="#ECA2B8"&&str(state["docks"][0],"fg")=="#22243A");
    assert(str(state["docks"][0],"controlStrip")=="colorful"&&state["docks"][0]["items"]==before["docks"][0]["items"]);
    assert(merge(state,"one",J{{"style","ember"},{"bg","#123456"}})&&str(state["docks"][0],"bg")=="#123456");
    assert(merge(state,"one",J{{"style","keycaps"},{"controlStrip","media"}})&&str(state["docks"][0],"bg")=="#25272D");

    assert(pathCandidate("C:\\Apps\\One.exe")&&pathCandidate("D:\\Desktop\\One.LNK"));
    assert(!pathCandidate("\\\\server\\share\\One.exe")&&!pathCandidate("https://example.com/app.exe")&&!pathCandidate("C:\\Apps\\..\\One.exe"));
    assert(!pathCandidate("C:\\App.exe:alternate")&&!pathCandidate("C:\\App.url")&&!pathCandidate("C:\\Apps.\\One.exe"));
    auto equal=[](string a,string b){return lower(std::move(a))==lower(std::move(b));};
    auto resolve=[](string path){return lower(path)=="c:\\apps\\second.lnk"?string("C:\\Apps\\Second.exe"):path;};
    auto& live=state["docks"][0];
    assert(!addShortcut(live,"C:\\Apps\\second.exe","C:\\Apps\\second.exe",equal,resolve));
    assert(addShortcut(live,"C:\\Desktop\\Third.lnk","C:\\Apps\\Third.exe",equal,resolve));
    assert(live["items"].size()==3);
    assert(removeShortcut(live,0,"c:\\APPS\\FIRST.EXE","C:\\apps\\First.exe",equal));
    assert(live["items"].size()==2&&hasPath(live["excludedApps"],"C:\\APPS\\First.exe",equal));
    assert(hasPath(live["items"],"C:\\apps\\Second.lnk",equal));
    assert(addShortcut(live,"C:\\Desktop\\First.lnk","C:\\apps\\First.exe",equal,resolve));
    assert(!hasPath(live["excludedApps"],"C:\\Apps\\First.exe",equal));
    auto count=live["items"].size();assert(!removeShortcut(live,0,"C:\\Wrong.exe","C:\\Wrong.exe",equal)&&live["items"].size()==count);
    std::cout<<"Desktop-only dock default/explicit replacement, foreground policy, clock, isolated appearance, safe shortcut validation/dedupe/removal passed.\n";
}
