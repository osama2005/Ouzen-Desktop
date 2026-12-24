#pragma once
#include "Version.hpp"
#include "ReleaseCheckSchedule.hpp"
#include <winhttp.h>
namespace ouzen::updates {
// The short-lived child makes one HTTPS request. It can return a numeric
// version or bounded retry delay as its exit code, never executable text.
inline constexpr DWORD marker=0x40000000,rateMarker=0x20000000;
inline DWORD limited(HINTERNET req) {
    auto numeric=[&](const wchar_t* name)->int64_t {
        wchar_t value[64]{};
        DWORD bytes=sizeof(value);
        if(!WinHttpQueryHeaders(req,WINHTTP_QUERY_CUSTOM,name,value,&bytes,nullptr))return 0;
        size_t length=0;
        while(length<64&&value[length])++length;
        if(!length||length>12)return 0;
        int64_t result=0;
        for(size_t i=0;i<length;i++){
            if(value[i]<L'0'||value[i]>L'9')return 0;
            result=result*10+(value[i]-L'0');
        }
        return result;
    };
    const auto reset=numeric(L"X-RateLimit-Reset");
    const auto delay=std::max<int64_t>({3600,numeric(L"Retry-After"),reset-int64_t(time(nullptr))});
    return rateMarker+DWORD(std::clamp<int64_t>(delay,3600,ReleaseCheckSchedule::maxBackoff));
}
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
       !WinHttpSendRequest(req.get(),L"Accept: application/vnd.github+json\r\nX-GitHub-Api-Version: 2022-11-28\r\n",DWORD(-1),nullptr,0,0,0) ||
       !WinHttpReceiveResponse(req.get(),nullptr))return 1;
    DWORD code=0,size=sizeof(code);
    if(!WinHttpQueryHeaders(req.get(),WINHTTP_QUERY_STATUS_CODE|WINHTTP_QUERY_FLAG_NUMBER,
        nullptr,&code,&size,nullptr))return 1;
    if(code==403||code==429)return limited(req.get());
    if(code!=200)return 1;
    string body;
    for(;;) {
        char block[8192]; DWORD got=0;
        if(!WinHttpReadData(req.get(),block,sizeof(block),&got) || body.size()+got>524288)return 1;
        if(!got)break;
        body.append(block,got);
    }
    const auto document=J::parse(body,nullptr,false);
    const auto n=stable(document);
    if(!n || (n>installed && !installerReady(document,n)))return 1;
    return marker+n;
}
inline HANDLE child=nullptr;
inline uint64_t until=0;
inline bool failed=false,manual=false,initialized=false,pendingNotice=false,wasEnabled=false;
inline unsigned newest=0,notified=0;
inline ReleaseCheckSchedule plan;
inline int64_t armedDue=0;
inline bool armedSuppressed=false;
inline uint64_t noticeAttempt=0;
inline bool enabled(){return !safe && flag(state,"githubUpdates",true);}
inline bool suppressed(){return ctx.locked||policy.base=="gaming"||policy.base=="battery";}
inline int64_t now(){return int64_t(time(nullptr));}
inline bool available(){return plan.fresh(now())&&newest>installed;}
inline void cache(){
    try { writeJson(local/L"release-cache.json",J{{"last",plan.lastAttempt},{"checked",plan.lastSuccess},{"next",plan.next},
        {"throttleUntil",plan.throttleUntil},{"failures",plan.failures},{"latest",version(newest)},{"notified",version(notified)}}); }
    catch(...){} // Read-only storage must not block startup.
}
inline void disarm(){
    KillTimer(host,71);
    armedDue=0;armedSuppressed=false;
}
inline void schedule(){
    if(!initialized)return;
    const bool on=enabled();
    if(!on) {
        disarm();wasEnabled=false;pendingNotice=false;
        return;
    }
    const auto at=now();
    plan.sanitize(at);
    if(!wasEnabled || !plan.next) {
        plan.opened(at);
        wasEnabled=true;
        cache();
    }
    if(child){disarm();return;}
    const bool defer=suppressed();
    // A mode or deadline change re-arms the timer, but ordinary UI refreshes
    // must not continuously postpone an already armed deadline.
    if(armedDue==plan.next&&armedSuppressed==defer)return;
    disarm();
    const auto wait=std::clamp<int64_t>(std::max<int64_t>(defer?300:1,plan.next-at),1,ReleaseCheckSchedule::maxBackoff);
    if(SetTimer(host,71,UINT(wait*1000),nullptr)) {
        armedDue=plan.next;armedSuppressed=defer;
    }
}
inline void requestStartup(){
    if(!initialized||!enabled()||child)return;
    plan.opened(now());
    cache();schedule();
}
inline void init(){
    auto data=readJson(local/L"release-cache.json");
    newest=number(str(data,"latest"));notified=number(str(data,"notified"));
    auto integer=[&](const char* key)->int64_t {
        const auto& value=get(data,key);
        return value.is_number_integer()?value.get<int64_t>():0;
    };
    plan.lastAttempt=integer("last");
    // Old caches recorded attempts but not successful validation time; do not
    // present stale information as fresh after an upgrade.
    plan.lastSuccess=integer("checked");
    plan.next=integer("next");plan.throttleUntil=integer("throttleUntil");
    plan.failures=int(std::clamp<int64_t>(integer("failures"),0,6));
    plan.sanitize(now());
    initialized=true;
    schedule();
}
inline void stopChild(){
    KillTimer(host,72);
    if(child){
        if(WaitForSingleObject(child,0)==WAIT_TIMEOUT)TerminateProcess(child,1);
        CloseHandle(child);child=nullptr;
    }
}
inline void stop(){
    disarm();stopChild();manual=false;
}
inline void changed(){
    auto message=RegisterWindowMessageW(L"Ouzen.Desktop.ReleaseChanged.1");
    if(auto w=FindWindowW(nullptr,L"Ouzen Desktop")) {
        DWORD pid=0;GetWindowThreadProcessId(w,&pid);
        if(message && ipc::peer(pid,L"Ouzen.Desktop.UI.exe"))
            PostMessageW(w,message,0,0);
    }
}
inline void notify(const NOTIFYICONDATAW& tray,bool trayReady){
    if(!pendingNotice||!enabled()||suppressed()||!trayReady||!available()||
        !ReleaseCheckSchedule::shouldNotify(installed,newest,notified))return;
    const auto at=ticks();
    if(noticeAttempt && at-noticeAttempt<60000)return;
    noticeAttempt=at;
    auto note=tray;note.uFlags=NIF_INFO;note.dwInfoFlags=NIIF_INFO;
    wcscpy_s(note.szInfoTitle,tr(L"Ouzen Desktop update",L"تحديث Ouzen Desktop"));
    auto label=ws(version(newest))+tr(L" is available. Click to open Ouzen.",L" متوفر الآن. اضغط لفتح أوزن.");
    wcscpy_s(note.szInfo,label.c_str());
    if(Shell_NotifyIconW(NIM_MODIFY,&note)){
        notified=std::max(notified,newest);
        pendingNotice=false;
        cache();
    }
}
inline void start(bool requested){
    if(child){manual=manual||requested;return;}
    if(!requested && !enabled())return;
    const auto at=now();
    plan.sanitize(at);
    if(!requested && (suppressed()||!plan.due(at))){
        schedule();return;
    }
    if(requested&&!plan.manualAllowed(at)){
        // Explicit repeated checks reuse a very recent verified result.
        // Rate limits are never bypassed even from the manual button.
        failed=plan.throttleUntil>at||plan.failures>0||!plan.fresh(at);
        return;
    }
    manual=requested;
    pendingNotice=false;
    failed=false;
    plan.begin(at);cache();disarm();
    auto file=(folder/L"Ouzen.Desktop.Core.exe").wstring();
    auto cmd=L"\""+file+L"\" --release-check";
    STARTUPINFOW si{sizeof(si)};PROCESS_INFORMATION pi{};
    if(!CreateProcessW(file.c_str(),cmd.data(),nullptr,nullptr,FALSE,CREATE_NO_WINDOW,
                           nullptr,folder.c_str(),&si,&pi)) {
        failed=true;manual=false;plan.completed(now(),false);cache();schedule();changed();return;
    }
    CloseHandle(pi.hThread);
    child=pi.hProcess;until=ticks()+15000;
    if(!SetTimer(host,72,350,nullptr)){
        stopChild();failed=true;manual=false;plan.completed(now(),false);cache();schedule();changed();
    }
}
inline J status(){
    return J{{"checking",child!=nullptr},{"failed",failed},{"latest",version(newest)},{"available",available()},
        {"confirmed",plan.fresh(now())&&plan.failures==0},{"checked",plan.lastSuccess},{"next",plan.next}};
}
inline void timer(){
    disarm();start(false);
}
inline void finish(const NOTIFYICONDATAW& tray,bool trayReady){
    if(!child || (WaitForSingleObject(child,0)==WAIT_TIMEOUT && ticks()<until))return;
    DWORD code=0;GetExitCodeProcess(child,&code);stopChild();
    const bool success=code>marker&&code<marker+1000000000;
    const int64_t retry=code>=rateMarker+3600&&code<=rateMarker+ReleaseCheckSchedule::maxBackoff?code-rateMarker:0;
    const bool requested=manual;
    manual=false;failed=!success;
    plan.completed(now(),success,retry);
    if(success){
        newest=code-marker;
        pendingNotice=enabled()&&!requested&&ReleaseCheckSchedule::shouldNotify(installed,newest,notified);
        // A successful lower/equal release also clears any previous stale alert.
        if(pendingNotice)notify(tray,trayReady);
    } else pendingNotice=false;
    cache();schedule();changed();
}
}
