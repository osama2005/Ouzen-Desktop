#include "../Ouzen.Desktop.Launcher/Routes.hpp"
#include <cassert>
#include <iostream>
using namespace ouzen::launcher_routes;
int main(){
    for(unsigned i=0;i<Count;++i)assert(parse(name(int(i)))==int(i));
    for(int i=0;i<6;++i)assert(toQuick(fromQuick(i))==i);
    assert(parse(L"files")==11&&parse(L"themes")==5&&parse(L"monitor")==8&&parse(L"groups")==4);
    assert(toQuick(4)==3&&toQuick(11)==0&&toQuick(-1)==0&&name(-1)==L"home");
    int pending=pendingRoute(parse(L"walls"),parse(L"files"),true,true);
    assert(pending==11&&pendingRoute(pending,-1,true,true)==11&&pendingRoute(pending,parse(L"widgets"),true,false)==11);
    assert(pendingRoute(pending,parse(L"monitor"),true,true)==8&&pendingRoute(pending,-1,false,true)==-1);
    assert(parse(L"--quick")==-1&&parse(L"--full")==-1&&parse(L"unknown")==-1);
    std::cout<<"PASS all 12 exact Full routes and unchanged six Quick panes\n";
}
