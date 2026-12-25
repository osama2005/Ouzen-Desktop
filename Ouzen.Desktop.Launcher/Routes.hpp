#pragma once
#include <array>
#include <string_view>
namespace ouzen::launcher_routes {
// Managed route order must match Ouzen.Desktop.UI/Program.cs Pages.
// Quick's six panes remain exactly as before.
inline constexpr std::array<std::wstring_view,12> Pages{
    L"home",L"walls",L"widgets",L"dock",L"groups",L"themes",L"personal",L"profiles",L"monitor",L"settings",L"about",L"files"};
inline constexpr std::array<int,6> Quick{0,1,2,3,7,9};
inline constexpr unsigned Count=Pages.size();
constexpr bool valid(int route){return route>=0&&unsigned(route)<Count;}
constexpr int parse(std::wstring_view value){
    for(unsigned i=0;i<Count;++i)if(Pages[i]==value)return int(i);
    return -1;
}
constexpr std::wstring_view name(int route){return valid(route)?Pages[route]:Pages[0];}
constexpr int fromQuick(int page){return page>=0&&unsigned(page)<Quick.size()?Quick[page]:0;}
// Only an explicit full request can replace an in-flight full route.
constexpr int pendingRoute(int current,int requested,bool waiting,bool full){
    if(waiting&&!full)return current;
    if(valid(requested))return requested;
    return waiting?current:-1;
}
constexpr int toQuick(int route){
    for(unsigned i=0;i<Quick.size();++i)if(Quick[i]==route)return int(i);
    if(route==4)return 3; // existing groups fallback in Quick
    return 0;
}
}
