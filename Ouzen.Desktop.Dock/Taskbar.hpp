#pragma once
#include "../Ouzen.Desktop.Core/Common.hpp"
#include "ReplacementOptions.hpp"

namespace ouzen::taskbar {
// Use the existing Explorer work-area reservation. No shell settings are written.
inline HWND original=nullptr,replacementWindow=nullptr;
inline HANDLE guard=nullptr,stop=nullptr;
inline uint64_t lastRestore=0, retryAfter=0;
inline bool owns(HWND h){
    DWORD a=0,b=0;
    GetWindowThreadProcessId(h,&a);
    GetWindowThreadProcessId(GetShellWindow(),&b);
    return a && a==b && h==FindWindowW(L"Shell_TrayWnd",nullptr);
}
inline bool ownsReplacement(HWND h,DWORD pid){
    if(!h||!pid)return false;
    DWORD owner=0; wchar_t klass[32]{};
    return GetWindowThreadProcessId(h,&owner)!=0 && owner==pid &&
           GetClassNameW(h,klass,32)>0 && wcscmp(klass,L"OuzenPanel")==0;
}
inline bool guardAlive(){return guard&&WaitForSingleObject(guard,0)==WAIT_TIMEOUT;}
inline void reveal(HWND h,bool raised=false){
    if(!owns(h))return;
    ShowWindowAsync(h,SW_SHOWNOACTIVATE);
    // The engine may be frozen with its topmost dock still mapped. Queue a raise
    // on responsive Explorer itself; never wait on or terminate the frozen engine.
    if(raised)SetWindowPos(h,HWND_TOP,0,0,0,0,SWP_SHOWWINDOW|SWP_NOMOVE|SWP_NOSIZE|
                                            SWP_NOACTIVATE|SWP_ASYNCWINDOWPOS);
}
inline void uncover(HWND bar,HWND panel,DWORD pid){
    // Hide only the identified Ouzen panel. Explorer must remain accessible
    // even if the engine's own message loop is frozen.
    if(ownsReplacement(panel,pid)){
        if(GetWindowThreadProcessId(panel,nullptr)==GetCurrentThreadId()) ShowWindow(panel,SW_HIDE);
        else ShowWindowAsync(panel,SW_HIDE);
    }
    reveal(bar,true);
}
// A second, sleeping process can restore the original bar even after a core crash.
inline int watch(const wchar_t* args){
    DWORD pid=0;unsigned long long hwnd=0,hostId=0,panelId=0,n=0;
    if(swscanf(args,L"--watch-bar %lu %llu %llu %llu %llu",&pid,&hwnd,&hostId,&panelId,&n)!=5)return 2;
    auto bar=(HWND)(uintptr_t)hwnd;
    auto key=L"Local\\Ouzen.Taskbar."+to_wstring(pid)+L"."+to_wstring(n);
    HANDLE done=OpenEventW(SYNCHRONIZE,FALSE,key.c_str());
    HANDLE ready=OpenEventW(EVENT_MODIFY_STATE,FALSE,(key+L".ready").c_str());
    HANDLE engine=OpenProcess(SYNCHRONIZE,FALSE,pid);
    if(!engine||!ready||!done||!owns(bar)||!ownsReplacement((HWND)(uintptr_t)panelId,pid))return 3;
    HANDLE waitFor[]={done,engine};
    HWND watched=(HWND)(uintptr_t)hostId;
    DWORD owner=0;GetWindowThreadProcessId(watched,&owner);
    if(owner!=pid)return 4;
    SetEvent(ready);
    unsigned missed=0;
    for(;;) {
        const auto result=WaitForMultipleObjects(2,waitFor,FALSE,1250);
        if(result==WAIT_OBJECT_0)break;
        if(result!=WAIT_TIMEOUT) {uncover(bar,(HWND)(uintptr_t)panelId,pid);break;}
        DWORD_PTR response=0;
        owner=0;GetWindowThreadProcessId(watched,&owner);
        missed=watchdogMiss(missed,owner==pid && SendMessageTimeoutW(watched,WM_NULL,0,0,
                                  SMTO_ABORTIFHUNG|SMTO_BLOCK|SMTO_ERRORONEXIT,750,&response)!=0);
        if(missed==3){uncover(bar,(HWND)(uintptr_t)panelId,pid);break;}
    }
    CloseHandle(done);CloseHandle(ready);CloseHandle(engine);
    return 0;
}
inline void restore(){
    if(stop)SetEvent(stop);
    // A prior guard may be mid responsiveness check; let it retire before
    // another guard can hide a newly restored taskbar.
    if(guard && WaitForSingleObject(guard,1000)!=WAIT_OBJECT_0) retryAfter=ticks()+2500;
    if(original){uncover(original,replacementWindow,GetCurrentProcessId());lastRestore=ticks();}
    original=nullptr;replacementWindow=nullptr;
    if(stop){CloseHandle(stop);stop=nullptr;}
    if(guard){CloseHandle(guard);guard=nullptr;}
}
inline bool begin(HWND replacement){
    HWND bar=FindWindowW(L"Shell_TrayWnd",nullptr);
    // Every actual replacement window has its own guard; never reuse a guard
    // for a destroyed HWND after a settings change.
    restore();
    if(ticks()<retryAfter||!owns(bar)||!ownsReplacement(replacement,GetCurrentProcessId()))return false;
    // Only wait for our own recent queued Explorer restore, never for an
    // unrelated hidden/autohide taskbar.
    if(lastRestore&&ticks()-lastRestore<1000)
        for(int i=0;i<15 && owns(bar) && !IsWindowVisible(bar);++i)Sleep(20);
    APPBARDATA abb{sizeof(abb)};
    RECT target{};
    MONITORINFO mon{sizeof(mon)};
    if(!SHAppBarMessage(ABM_GETTASKBARPOS,&abb) || !GetWindowRect(replacement,&target) ||
       !GetMonitorInfoW(MonitorFromWindow(bar,MONITOR_DEFAULTTONEAREST),&mon))return false;
    const auto dpi=GetDpiForWindow(replacement);
    if(!canReplace((mon.dwFlags&MONITORINFOF_PRIMARY)!=0,abb.uEdge==ABE_BOTTOM,
       (SHAppBarMessage(ABM_GETSTATE,&abb)&ABS_AUTOHIDE)!=0,IsWindowVisible(bar)!=FALSE,
       mon.rcMonitor.bottom-mon.rcWork.bottom,target.bottom-target.top,target.right-target.left, MulDiv(378,dpi?dpi:96,96)) ||
       target.left!=mon.rcMonitor.left || target.right!=mon.rcMonitor.right ||
       target.bottom!=mon.rcMonitor.bottom)return false;
    auto pid=GetCurrentProcessId();auto n=ticks();
    auto key=L"Local\\Ouzen.Taskbar."+to_wstring(pid)+L"."+to_wstring(n);
    stop=CreateEventW(nullptr,TRUE,FALSE,key.c_str());
    HANDLE ready=CreateEventW(nullptr,TRUE,FALSE,(key+L".ready").c_str());
    auto exe=(folder/L"Ouzen.Desktop.Core.exe").wstring();
    auto cmd=L"\""+exe+L"\" --watch-bar "+to_wstring(pid)+L" "+to_wstring((uintptr_t)bar)+L" "+to_wstring((uintptr_t)host)+L" "+to_wstring((uintptr_t)replacement)+L" "+to_wstring(n);
    STARTUPINFOW si{sizeof(si)};PROCESS_INFORMATION pi{};
    if(stop&&ready&&CreateProcessW(exe.c_str(),cmd.data(),nullptr,nullptr,FALSE,CREATE_NO_WINDOW,nullptr,folder.c_str(),&si,&pi)){
        CloseHandle(pi.hThread);guard=pi.hProcess;
        HANDLE waitFor[]={guard,ready};
        if(WaitForMultipleObjects(2,waitFor,FALSE,2500)==WAIT_OBJECT_0+1 && owns(bar)){
            CloseHandle(ready);original=bar;replacementWindow=replacement;
            if(ShowWindowAsync(bar,SW_HIDE))return true;
            ready=nullptr;
        }
    }
    if(ready)CloseHandle(ready);
    restore();return false;
}
}
