#pragma once
#include "../Ouzen.Desktop.Core/Common.hpp"

namespace ouzen::organizer {
// The embedded engine owns its real fence windows, file operations and restoration.
// Ouzen owns the process lifetime and suppresses only its own legacy groups while active.
inline HANDLE process = nullptr;
inline DWORD pid = 0;
inline bool stopping = false;
inline bool closeSent = false;
inline constexpr wchar_t ClassName[] = L"OuzenDesktop.OrganizerEngine.Control";
inline constexpr UINT_PTR PollTimer = 89;
inline bool active() { return process != nullptr; }
inline bool alive() { return process && WaitForSingleObject(process, 0) == WAIT_TIMEOUT; }
inline fs::path executable() { return folder / L"OrganizerEngine" / L"pecofence.exe"; }
inline bool available() {
    auto dir=executable().parent_path();
    return existsFile(executable().wstring()) &&
        existsFile((dir/L"pecofence-cli.exe").wstring()) &&
        existsFile((dir/L"pecofence-watchdog.exe").wstring()) &&
        existsFile((dir/L"pecofence-shell.exe").wstring()) &&
        existsFile((dir/L"WebView2Loader.dll").wstring());
}
inline bool conflict() {
    if (active()) return false;
    for (const wchar_t *name : {L"Local\\PecoFence.SingleInstance", L"Local\\openFence.SingleInstance"}) {
        HANDLE marker=OpenMutexW(SYNCHRONIZE,FALSE,name);
        if(marker){CloseHandle(marker);return true;}
        if(GetLastError()==ERROR_ACCESS_DENIED)return true;
    }
    return false;
}
inline HWND control() {
    if(!alive())return nullptr;
    HWND w=FindWindowW(ClassName,nullptr);
    DWORD other=0;
    if(w)GetWindowThreadProcessId(w,&other);
    return other==pid?w:nullptr;
}
inline J status() {
    return J{{"available",available()},{"active",active()},{"ready",control()!=nullptr&&!stopping},
        {"stopping",stopping},{"conflict",conflict()},{"pid",alive()?pid:0}};
}
inline void clear() {
    if(process)CloseHandle(process);
    process=nullptr;pid=0;stopping=false;closeSent=false;
    KillTimer(host,PollTimer);
}
inline void sendClose() {
    if(!closeSent)if(HWND w=control())closeSent=PostMessageW(w,WM_CLOSE,0,0)!=FALSE;
}
inline void requestStop() {
    if(!active())return;
    stopping=true;
    sendClose();
}
inline void ensureStartable() {
    if(active())throw std::runtime_error("Organizer already active");
    if(!available())throw std::runtime_error(ar?"ملفات محرك تنظيم سطح المكتب غير مكتملة.":"Organizer engine package is incomplete.");
    if(conflict())throw std::runtime_error(ar?"أغلق PecoFence المستقل قبل تشغيل منظم أوزن.":"Exit standalone PecoFence before opening Ouzen organization.");
}
inline void start(bool /*reveal*/=true) {
    ensureStartable();
    auto exe=executable();
    std::wstring command=L"\""+exe.wstring()+L"\" --ouzen-owner "+std::to_wstring(GetCurrentProcessId())
        +L" --ouzen-language "+(ar?L"ar":L"en"); // Settings are attached only to the visible Ouzen Organizer page.
    PROCESS_INFORMATION pi{};
    STARTUPINFOW si{};si.cb=sizeof(si);
    if(!CreateProcessW(exe.c_str(),command.data(),nullptr,nullptr,FALSE,0,nullptr,exe.parent_path().c_str(),&si,&pi))
        throw std::runtime_error(ar?"تعذر تشغيل محرك التنظيم.":"Organizer engine failed to start.");
    CloseHandle(pi.hThread);
    process=pi.hProcess;pid=pi.dwProcessId;stopping=false;closeSent=false;
    SetTimer(host,PollTimer,250,nullptr);
}
// A graceful shutdown is always used; no TerminateProcess. If the engine is not yet
// ready, its owner watcher observes the core exit and closes it through the same path.
inline void stopForExit() {
    requestStop();
    if(!active())return;
    auto deadline=GetTickCount64()+6000;
    while(alive()&&GetTickCount64()<deadline){
        sendClose();
        if(WaitForSingleObject(process,200)!=WAIT_TIMEOUT)break;
    }
    if(!alive())clear();
}
inline bool poll() {
    if(!active())return false;
    if(!alive()){clear();return true;}
    if(stopping)sendClose();
    return false;
}
} // namespace ouzen::organizer
