#pragma once
#include "../Ouzen.Desktop.Core/Common.hpp"
#include "WorkspacePolicy.hpp"
namespace ouzen::workspace {
inline bool clean=false;
inline bool registered=false;
inline string attempted;
inline constexpr int PrevHotkey=0x4f21, NextHotkey=0x4f22;
inline void unregisterKeys(){
    if(registered){
        UnregisterHotKey(host,PrevHotkey);
        UnregisterHotKey(host,NextHotkey);
    }
    registered=false;
}
inline void syncKeys(bool retry=false) {
    const auto scheme=safe?"off":hotkeyScheme(state);
    if(!retry && attempted==scheme)return;
    unregisterKeys();
    attempted=scheme;
    if(scheme=="off")return;
    // No Windows key and no hooks. Windows refuses occupied combinations;
    // roll back the first registration if either one is unavailable.
    constexpr UINT mods=MOD_CONTROL|MOD_ALT|MOD_SHIFT|MOD_NOREPEAT;
    const UINT prev=scheme=="function"?VK_F9:VK_LEFT;
    const UINT next=scheme=="function"?VK_F10:VK_RIGHT;
    if(!RegisterHotKey(host,PrevHotkey,mods,prev))return;
    if(!RegisterHotKey(host,NextHotkey,mods,next)){
        UnregisterHotKey(host,PrevHotkey);
        return;
    }
    registered=true;
}
inline J status(){
    return J{{"clean",clean},{"scheme",hotkeyScheme(state)},
             {"registered",registered},{"profile",policy.profile}};
}
inline Policy policyFor(){return visiblePolicy(compute(state,ctx,safe),clean);}
}
