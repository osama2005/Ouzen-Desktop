#pragma once
#include "Version.hpp"
#include <winhttp.h>
namespace ouzen::updates {
// The short-lived child makes one HTTPS request. It can only return a numeric
// version as its exit code. No repository text, commands or URLs are executed.
inline constexpr DWORD marker=0x40000000;
inline DWORD query() {
    using Web=std::unique_ptr<void,decltype(&WinHttpCloseHandle)>;
    Web session(WinHttpOpen(L"Ouzen-Desktop",WINHTTP_ACCESS_TYPE_AUTOMATIC_PROXY,
                WINHTTP_NO_PROXY_NAME,WINHTTP_NO_PROXY_BYPASS,0),WinHttpCloseHandle);
    if(!session || !WinHttpSetTimeouts(session.get(),3000,3500,3500,4500)) return 1;
    Web conn(WinHttpConnect(session.get(),L"api.github.com",INTERNET_DEFAULT_HTTPS_PORT,0),WinHttpCloseHandle);
    if(!conn)return 1;
    Web req(WinHttpOpenRequest(conn.get(),L"GET",L"/repos/osama2005/Ouzen-Desktop/releases/latest",
        nullptr,WINHTTP_NO_REFERER,WINHTTP_DEFAULT_ACCEPT_TYPES,WINHTTP_FLAG_SECURE),WinHttpCloseHandle);
    DWORD disable=WINHTTP_DISABLE_REDIRECTS|WINHTTP_DISABLE_COOKIES|WINHTTP_DISABLE_AUTHENTICATION;
    if(!req || !WinHttpSetOption(req.get(),WINHTTP_OPTION_DISABLE_FEATURE,&disable,sizeof(disable)) ||
       !WinHttpSendRequest(req.get(),L"Accept: application/vnd.github+json\r\n",DWORD(-1),nullptr,0,0,0) ||
       !WinHttpReceiveResponse(req.get(),nullptr))return 1;
    DWORD code=0,size=sizeof(code);
    if(!WinHttpQueryHeaders(req.get(),WINHTTP_QUERY_STATUS_CODE|WINHTTP_QUERY_FLAG_NUMBER,
        nullptr,&code,&size,nullptr)||code!=200)return 1;
    string body;
    for(;;) {
        char block[8192]; DWORD got=0;
        if(!WinHttpReadData(req.get(),block,sizeof(block),&got) || body.size()+got>524288)return 1;
        if(!got)break;
        body.append(block,got);
    }
    const auto n=stable(J::parse(body,nullptr,false));
    return n?marker+n:1;
}
inline HANDLE child=nullptr;
inline uint64_t until=0;
inline bool failed=false, manual=false;
inline unsigned newest=0,notified=0;
inline int64_t last=0;
inline bool enabled(){return !safe && flag(state,"githubUpdates",true);}
inline void cache(){
    try { writeJson(local/L"release-cache.json",J{{"last",last},{"latest",version(newest)},{"notified",version(notified)}}); }
    catch(...){} // Read-only storage must not block startup.
}
inline void schedule(){
    KillTimer(host,71);
    if(!enabled())return;
    auto seconds=std::clamp<int64_t>(86400+std::clamp<int64_t>(last,0,time(nullptr))-time(nullptr),8,86400);
    SetTimer(host,71,UINT(seconds*1000),nullptr);
}
inline void init(){
    auto data=readJson(local/L"release-cache.json");
    newest=number(str(data,"latest"));notified=number(str(data,"notified"));
    if(get(data,"last").is_number_integer())last=get(data,"last").get<int64_t>();
    if(last>time(nullptr))last=0;
    schedule();
}
inline void stop(){
    KillTimer(host,72);
    if(child){
        if(WaitForSingleObject(child,0)==WAIT_TIMEOUT)TerminateProcess(child,1);
        CloseHandle(child);child=nullptr;
    }
}
inline void start(bool requested){
    if(child){manual=manual||requested;return;}
    if(!requested && !enabled())return;
    manual=requested;
    if(!manual && (ctx.locked || policy.base=="gaming" || policy.base=="battery")){
        SetTimer(host,71,900000,nullptr);return;
    }
    last=time(nullptr);cache();schedule();
    auto file=(folder/L"Ouzen.Desktop.Core.exe").wstring();
    auto cmd=L"\""+file+L"\" --release-check";
    STARTUPINFOW si{sizeof(si)};PROCESS_INFORMATION pi{};
    failed=!CreateProcessW(file.c_str(),cmd.data(),nullptr,nullptr,FALSE,CREATE_NO_WINDOW,
                           nullptr,folder.c_str(),&si,&pi);
    if(failed)return;
    CloseHandle(pi.hThread);
    child=pi.hProcess;until=ticks()+15000;
    SetTimer(host,72,350,nullptr);
}
inline J status(){
    return J{{"checking",child!=nullptr},{"failed",failed},{"latest",version(newest)},{"available",newest>installed}};
}
inline void finish(const NOTIFYICONDATAW& tray){
    if(!child || (WaitForSingleObject(child,0)==WAIT_TIMEOUT && ticks()<until))return;
    DWORD code=0;GetExitCodeProcess(child,&code);stop();
    failed=code<=marker||code>=marker+1000000000;
    if(failed)return;
    newest=code-marker;
    if(enabled() && !manual && newest>installed && newest!=notified) {
        auto note=tray;note.uFlags=NIF_INFO;note.dwInfoFlags=NIIF_INFO;
        wcscpy_s(note.szInfoTitle,tr(L"Ouzen Desktop update",L"تحديث Ouzen Desktop"));
        auto label=ws(version(newest))+tr(L" is available. Click to view the release on GitHub.",L" متوفر الآن. اضغط لعرض الإصدار على GitHub.");
        wcscpy_s(note.szInfo,label.c_str());
        if(!ctx.locked && policy.base!="gaming" && Shell_NotifyIconW(NIM_MODIFY,&note))notified=newest;
    }
    cache();
    if(auto w=FindWindowW(nullptr,L"Ouzen Desktop")) {
        DWORD pid=0;GetWindowThreadProcessId(w,&pid);
        if(ipc::peer(pid,L"Ouzen.Desktop.UI.exe")) PostMessageW(w,RegisterWindowMessageW(L"Ouzen.Desktop.ReleaseChanged.1"),0,0);
    }
}
}
