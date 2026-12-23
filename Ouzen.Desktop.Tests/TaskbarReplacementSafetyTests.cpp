#include "../Ouzen.Desktop.Dock/ReplacementOptions.hpp"
#include <cassert>
#include <iostream>
using namespace ouzen::taskbar;
int main() {
    assert(canReplace(true,true,false,true,48,48,1920,378));
    assert(!canReplace(false,true,false,true,48,48,1920,378));
    assert(!canReplace(true,false,false,true,48,48,1920,378));
    assert(!canReplace(true,true,true,true,48,48,1920,378));
    assert(!canReplace(true,true,false,false,48,48,1920,378));
    assert(!canReplace(true,true,false,true,0,48,1920,378));
    assert(!canReplace(true,true,false,true,47,48,1920,378));
    assert(!canReplace(true,true,false,true,48,48,377,378));
    assert(watchdogMiss(0,true)==0);
    assert(watchdogMiss(1,true)==0);
    assert(watchdogMiss(2,true)==0);
    assert(watchdogMiss(0,false)==1);
    assert(watchdogMiss(1,false)==2);
    assert(watchdogMiss(2,false)==3);
    assert(watchdogMiss(3,false)==3);
    assert(replacementHit(20,15,1920,48,53,116,112)==BarHit::Start);
    assert(replacementHit(1900,15,1920,48,53,116,112)==BarHit::Restore);
    assert(replacementHit(100,15,1920,48,53,116,112)==BarHit::Ouzen);
    assert(replacementHit(119,15,1920,48,53,116,112)==BarHit::Links);
    std::cout << "19 taskbar replacement geometry/watchdog checks passed\n";
}
