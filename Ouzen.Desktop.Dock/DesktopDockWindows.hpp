#pragma once
#include "../Ouzen.Desktop.Core/Common.hpp"
#include "DesktopDockPolicy.hpp"
#include <iterator>
namespace ouzen::desktop_dock {
inline wstring wmClass(HWND window){
    wchar_t name[128]{};if(window)GetClassNameW(window,name,128);return name;
}
inline DWORD pid(HWND window){DWORD process=0;if(window)GetWindowThreadProcessId(window,&process);return process;}
inline HWND desktopHost(){
    auto shell=GetShellWindow();auto owner=pid(shell);
    if(!owner)return nullptr;
    struct Search {DWORD owner;HWND found=nullptr;} search{owner};
    EnumWindows([](HWND w,LPARAM value)->BOOL{
        auto& s=*reinterpret_cast<Search*>(value);
        if(pid(w)!=s.owner||!isShellDesktopClass(wmClass(w))||
           !FindWindowExW(w,nullptr,L"SHELLDLL_DefView",nullptr))return TRUE;
        s.found=w;return FALSE;
    },reinterpret_cast<LPARAM>(&search));
    // Explorer may restart while enumerating. Never accept a stale host from
    // a previous shell process, even if the HWND is reused.
    if(GetShellWindow()!=shell||!IsWindow(shell)||pid(shell)!=owner||
       !search.found||!IsWindow(search.found)||pid(search.found)!=owner)return nullptr;
    return search.found;
}
inline Foreground foreground(){
    auto shell=GetShellWindow();auto owner=pid(shell);
    auto fg=GetForegroundWindow();if(!fg||!owner)return Foreground::unavailable;
    auto root=GetAncestor(fg,GA_ROOT);if(!root)root=fg;
    auto klass=wmClass(root);
    if(pid(root)!=owner)return pid(root)==GetCurrentProcessId()?Foreground::ownEditor:Foreground::ordinary;
    if(isTaskbarClass(klass))return Foreground::taskbar;
    auto desktop=desktopHost();
    if(GetForegroundWindow()!=fg||GetShellWindow()!=shell||pid(shell)!=owner)
        return Foreground::unavailable;
    if(desktop&&IsWindowVisible(desktop)&&
       ((root==desktop)||(root==shell&&isShellDesktopClass(klass))))return Foreground::desktop;
    // A drag may temporarily give capture to an actual child of the desktop
    // icon view. Never accept an ordinary Explorer folder or taskbar.
    GUITHREADINFO info{sizeof(info)};
    if(desktop&&IsWindowVisible(desktop)&&(GetAsyncKeyState(VK_LBUTTON)&0x8000)&&GetGUIThreadInfo(0,&info)&&info.hwndCapture&&
        (info.hwndCapture==desktop||IsChild(desktop,info.hwndCapture)))return Foreground::desktopDrag;
    return Foreground::ordinary;
}
inline bool visibleOnDesktop(){auto fg=foreground();return shouldShow(true,fg,ctx.locked,fg==Foreground::desktop||fg==Foreground::desktopDrag);}
inline HWND insertAboveDesktop(HWND dock){
    auto shell=desktopHost();if(!shell)return nullptr;
    HWND prev=GetWindow(shell,GW_HWNDPREV);
    // If the previous HWND belongs to the topmost band, there is no regular
    // application between desktop and that band. Keep the dock non-topmost.
    if(!prev||(GetWindowLongPtrW(prev,GWL_EXSTYLE)&WS_EX_TOPMOST))return HWND_TOP;
    return prev==dock?dock:prev;
}
inline bool equal(const string& a,const string& b){
    auto x=ws(a),y=ws(b);
    return !x.empty()&&!y.empty()&&CompareStringOrdinal(x.c_str(),int(x.size()),y.c_str(),int(y.size()),TRUE)==CSTR_EQUAL;
}
// Check actual path components, no network root, no reparse/cloud placeholder
// or device path, before reading a link. No shortcut is resolved or launched.
inline bool normalFile(const wstring& file){
    if(!pathCandidate(utf(file)))return false;
    wchar_t full[32768]{};
    auto n=GetFullPathNameW(file.c_str(),DWORD(std::size(full)),full,nullptr);
    if(!n||n>=std::size(full)||!equal(utf(file),utf(full)))return false;
    auto root=fs::path(file).root_path().wstring();auto drive=GetDriveTypeW(root.c_str());
    if(drive!=DRIVE_FIXED&&drive!=DRIVE_REMOVABLE)return false;
    auto p=fs::path(file);vector<fs::path> components;
    while(p.has_relative_path()&&components.size()<64){components.push_back(p);p=p.parent_path();}
    if(components.empty()||p.has_relative_path())return false;
    // Examine ancestors before descending to a possibly redirected leaf.
    for(size_t n=components.size();n>0;--n){
        auto a=GetFileAttributesW(components[n-1].c_str());
        if(a==INVALID_FILE_ATTRIBUTES||a&(FILE_ATTRIBUTE_REPARSE_POINT|FILE_ATTRIBUTE_OFFLINE)||
            (n==1?bool(a&FILE_ATTRIBUTE_DIRECTORY):!(a&FILE_ATTRIBUTE_DIRECTORY)))return false;
    }
    return true;
}
} // namespace
