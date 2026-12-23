#pragma once
#include "../Ouzen.Desktop.Core/Common.hpp"

namespace ouzen::taskbar {
// Use the existing Explorer work-area reservation. No shell settings are written.
inline HWND original=nullptr;
inline HANDLE guard=nullptr,stop=nullptr;
inline bool owns(HWND h){
    DWORD a=0,b=0;
    GetWindowThreadProcessId(h,&a);
    GetWindowThreadProcessId(GetShellWindow(),&b);
    return a && a==b && h==FindWindowW(L"Shell_TrayWnd",nullptr);
}
inline void reveal(HWND h){
    if(owns(h))ShowWindowAsync(h,SW_SHOWNOACTIVATE);
}
// A second, sleeping process can restore the original bar even after a core crash.
inline int watch(const wchar_t* args){
    DWORD pid=0;unsigned long long hwnd=0,n=0;
    if(swscanf(args,L"--watch-bar %lu %llu %llu",&pid,&hwnd,&n)!=3)return 2;
    auto bar=(HWND)(uintptr_t)hwnd;
    auto key=L"Local\\Ouzen.Taskbar."+to_wstring(pid)+L"."+to_wstring(n);
    HANDLE done=OpenEventW(SYNCHRONIZE,FALSE,key.c_str());
    HANDLE ready=OpenEventW(EVENT_MODIFY_STATE,FALSE,(key+L".ready").c_str());
    HANDLE engine=OpenProcess(SYNCHRONIZE,FALSE,pid);
    if(!engine||!ready||!done||!owns(bar))return 3;
    HANDLE waitFor[]={done,engine};
    SetEvent(ready);
    if(WaitForMultipleObjects(2,waitFor,FALSE,INFINITE)==WAIT_OBJECT_0+1)reveal(bar);
    return 0;
}
inline void restore(){
    if(original)reveal(original);
    original=nullptr;
    if(stop){SetEvent(stop);CloseHandle(stop);stop=nullptr;}
    if(guard){CloseHandle(guard);guard=nullptr;}
}
inline bool begin(){
    HWND bar=FindWindowW(L"Shell_TrayWnd",nullptr);
    if(original && original==bar && owns(bar) && guard && WaitForSingleObject(guard,0)==WAIT_TIMEOUT)return true;
    restore();
    if(!owns(bar)||!IsWindowVisible(bar))return false;
    auto pid=GetCurrentProcessId();auto n=ticks();
    auto key=L"Local\\Ouzen.Taskbar."+to_wstring(pid)+L"."+to_wstring(n);
    stop=CreateEventW(nullptr,TRUE,FALSE,key.c_str());
    HANDLE ready=CreateEventW(nullptr,TRUE,FALSE,(key+L".ready").c_str());
    auto exe=(folder/L"Ouzen.Desktop.Core.exe").wstring();
    auto cmd=L"\""+exe+L"\" --watch-bar "+to_wstring(pid)+L" "+to_wstring((uintptr_t)bar)+L" "+to_wstring(n);
    STARTUPINFOW si{sizeof(si)};PROCESS_INFORMATION pi{};
    if(stop&&ready&&CreateProcessW(exe.c_str(),cmd.data(),nullptr,nullptr,FALSE,CREATE_NO_WINDOW,nullptr,folder.c_str(),&si,&pi)){
        CloseHandle(pi.hThread);guard=pi.hProcess;
        HANDLE waitFor[]={guard,ready};
        if(WaitForMultipleObjects(2,waitFor,FALSE,2500)==WAIT_OBJECT_0+1 && owns(bar)){
            CloseHandle(ready);original=bar;
            if(ShowWindowAsync(bar,SW_HIDE))return true;
            ready=nullptr;
        }
    }
    if(ready)CloseHandle(ready);
    restore();return false;
}
inline bool startMenu(){
    if(GetAsyncKeyState(VK_LWIN)&0x8000)return false;
    INPUT keys[2]{};
    for(auto &k:keys){k.type=INPUT_KEYBOARD;k.ki.wVk=VK_LWIN;}
    keys[1].ki.dwFlags=KEYEVENTF_KEYUP;
    const auto sent=SendInput(2,keys,sizeof(INPUT));
    if(sent==1)SendInput(1,&keys[1],sizeof(INPUT));
    return sent==2;
}
}
