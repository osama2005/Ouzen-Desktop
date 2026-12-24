#pragma once
#include "../Ouzen.Desktop.Core/Common.hpp"
#include "WindowsPins.hpp"
#include "DockIntelligence.hpp"
#include "DesktopDockWindows.hpp"
#include "DockFeatures.hpp"

namespace ouzen {
inline wstring localAppTarget(const wstring& file){
    const auto path=fs::path(file);
    if(!localPath(utf(file)))return L"";
    if(!_wcsicmp(path.extension().c_str(),L".exe"))return file;
    if(_wcsicmp(path.extension().c_str(),L".lnk"))return L"";
    DWORD attrs=GetFileAttributesW(file.c_str());
    if(attrs==INVALID_FILE_ATTRIBUTES||(attrs&(FILE_ATTRIBUTE_DIRECTORY|FILE_ATTRIBUTE_REPARSE_POINT)))return L"";
    ComPtr<IShellLinkW> link;ComPtr<IPersistFile> persist;
    if(FAILED(CoCreateInstance(CLSID_ShellLink,nullptr,CLSCTX_INPROC_SERVER,IID_PPV_ARGS(&link)))||
       FAILED(link.As(&persist))||FAILED(persist->Load(file.c_str(),STGM_READ)))return L"";
    wchar_t exe[MAX_PATH]{},args[2048]{};
    // Do not resolve or execute links. Only simple local executable targets
    // without arguments are matched to windows; all other pins remain intact.
    if(FAILED(link->GetPath(exe,MAX_PATH,nullptr,SLGP_RAWPATH))||
       FAILED(link->GetArguments(args,2048))||*args||!localPath(utf(exe))||
       _wcsicmp(fs::path(exe).extension().c_str(),L".exe"))return L"";
    return exe;
}
inline std::uint64_t processStart(HANDLE process){
    FILETIME created{},exited{},kernel{},user{};
    if(!GetProcessTimes(process,&created,&exited,&kernel,&user))return 0;
    return (std::uint64_t(created.dwHighDateTime)<<32)|created.dwLowDateTime;
}
inline bool sameRunningOwner(const dock_intelligence::Running& r){
    HWND h=reinterpret_cast<HWND>(r.handle);DWORD pid=0;
    if(!r.thread||!r.processStart||!IsWindow(h)||GetWindowThreadProcessId(h,&pid)!=r.thread||pid!=r.pid)return false;
    HANDLE p=OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION,FALSE,pid);
    if(!p)return false;
    wchar_t image[32768]{},title[200]{};DWORD n=32768,exitCode=0;
    bool ok=processStart(p)==r.processStart&&GetExitCodeProcess(p,&exitCode)&&exitCode==STILL_ACTIVE&&
        QueryFullProcessImageNameW(p,0,image,&n)&&!_wcsicmp(image,r.exe.c_str());
    // Fail closed if a menu outlived its observed window identity. A changed
    // title simply requires clicking the refreshed slot, never a guessed target.
    GetWindowTextW(h,title,200);DWORD after=0;
    ok=ok&&r.title==title&&GetWindowThreadProcessId(h,&after)==r.thread&&after==r.pid;
    CloseHandle(p);return ok;
}
inline bool activateRunning(const dock_intelligence::Running& r){
    if(!sameRunningOwner(r))return false;
    HWND h=reinterpret_cast<HWND>(r.handle);
    if(IsIconic(h)){ShowWindow(h,SW_RESTORE);if(!sameRunningOwner(r))return false;}
    return SetForegroundWindow(h)!=FALSE;
}
// Explicit opt-in provider, not undocumented taskbar scraping. Read at most
// 4 KiB from our own local directory; publisher identifies the actual live
// process creation time and periodically republishes (<=15 seconds old).
inline dock_features::Progress reportedDownload(const dock_intelligence::Running& running){
    if(!sameRunningOwner(running))return {};
    DWORD parent=GetFileAttributesW(local.c_str());if(parent==INVALID_FILE_ATTRIBUTES||!(parent&FILE_ATTRIBUTE_DIRECTORY)||(parent&(FILE_ATTRIBUTE_REPARSE_POINT|FILE_ATTRIBUTE_OFFLINE)))return {};
    auto directory=local/L"dock-progress";
    DWORD attrs=GetFileAttributesW(directory.c_str());
    if(attrs==INVALID_FILE_ATTRIBUTES||!(attrs&FILE_ATTRIBUTE_DIRECTORY)||(attrs&(FILE_ATTRIBUTE_REPARSE_POINT|FILE_ATTRIBUTE_OFFLINE)))return {};
    auto file=directory/(to_wstring(running.pid)+L".json");
    HANDLE h=CreateFileW(file.c_str(),GENERIC_READ,FILE_SHARE_READ|FILE_SHARE_WRITE|FILE_SHARE_DELETE,nullptr,OPEN_EXISTING,FILE_FLAG_OPEN_REPARSE_POINT,nullptr);
    if(h==INVALID_HANDLE_VALUE)return {};
    BY_HANDLE_FILE_INFORMATION info{};DWORD count=0;char buf[4097]{};
    bool ok=GetFileInformationByHandle(h,&info)&&!(info.dwFileAttributes&(FILE_ATTRIBUTE_DIRECTORY|FILE_ATTRIBUTE_REPARSE_POINT|FILE_ATTRIBUTE_OFFLINE))&&
        !info.nFileSizeHigh&&info.nFileSizeLow>0&&info.nFileSizeLow<=4096&&ReadFile(h,buf,info.nFileSizeLow,&count,nullptr)&&count==info.nFileSizeLow;
    CloseHandle(h);if(!ok)return {};
    FILETIME now{};GetSystemTimeAsFileTime(&now);
    auto stamp=[](FILETIME t){return (uint64_t(t.dwHighDateTime)<<32)|t.dwLowDateTime;};
    auto a=stamp(now),b=stamp(info.ftLastWriteTime);if(b>a)return {};
    try{return dock_features::progress(J::parse(buf,buf+count),running.pid,running.processStart,(a-b)/10000);}catch(...){return {};}
}
struct Link {
    wstring file,label,matchExe;
    int favoriteIndex=-1;
    bool imported=false,active=false;
    vector<dock_intelligence::Slot> members;string folderId;int progress=-1;string progressState;
    vector<dock_intelligence::Running> windows;
    HWND running{};
    HICON icon{};
    Link(const dock_intelligence::Slot& slot):file(slot.file){
        SHFILEINFOW info{};
        if(!slot.folderId.empty()){
            SHSTOCKICONINFO stock{sizeof(stock)};
            if(SUCCEEDED(SHGetStockIconInfo(SIID_FOLDER,SHGSI_ICON|SHGSI_LARGEICON,&stock)))icon=stock.hIcon;
        }else if(SHGetFileInfoW(file.c_str(),0,&info,sizeof(info),SHGFI_ICON|SHGFI_LARGEICON))icon=info.hIcon;
        if(!icon)icon=CopyIcon(LoadIconW(nullptr,IDI_APPLICATION));
        update(slot);
    }
    ~Link(){if(icon)DestroyIcon(icon);}
    void update(const dock_intelligence::Slot& slot){
        label=slot.label;matchExe=slot.matchExe;favoriteIndex=slot.favoriteIndex;imported=slot.imported;
        windows=slot.windows;members=slot.members;folderId=slot.folderId;progress=slot.progress;progressState=slot.progressState;
        int selected=dock_intelligence::preferredWindow(slot);
        running=selected<0?nullptr:reinterpret_cast<HWND>(windows[selected].handle);
        active=selected>=0&&windows[selected].active;
    }
    dock_intelligence::Slot snapshot()const{return {file,label,matchExe,favoriteIndex,imported,windows,members,folderId,progress,progressState};}
    bool pinnable()const{return favoriteIndex<0&&!imported&&!windows.empty()&&
        std::any_of(windows.begin(),windows.end(),sameRunningOwner)&&localPath(utf(file))&&!_wcsicmp(fs::path(file).extension().c_str(),L".exe");}
    void open(bool chooseGroup=false){
        if(!folderId.empty()){
            HMENU menu=CreatePopupMenu();if(!menu)return;
            for(size_t i=0;i<members.size();++i){auto caption=dock_intelligence::safeMenuLabel(members[i].label);
                AppendMenuW(menu,MF_STRING,UINT_PTR(i+1),caption.c_str());}
            POINT p{};GetCursorPos(&p);const HWND prior=GetForegroundWindow();const bool desktop=desktop_dock::visibleOnDesktop();SetForegroundWindow(host);
            int selected=TrackPopupMenu(menu,TPM_RETURNCMD|TPM_RIGHTBUTTON|(ar?TPM_LAYOUTRTL:0),p.x,p.y,0,host,nullptr);DestroyMenu(menu);
            if(selected>=1&&size_t(selected)<=members.size()){Link member(members[size_t(selected)-1]);member.open(chooseGroup);}
            else if(desktop&&GetForegroundWindow()==host&&IsWindow(prior))SetForegroundWindow(prior);
            return;
        }
        vector<dock_intelligence::Running> verified;
        HWND foreground=GetForegroundWindow();
        for(const auto& entry:windows)if(sameRunningOwner(entry)){
            auto current=entry;current.active=reinterpret_cast<HWND>(entry.handle)==foreground;
            verified.push_back(std::move(current));
        }
        if(verified.size()>1&&chooseGroup){
            HMENU menu=CreatePopupMenu();if(!menu)return;
            for(size_t i=0;i<verified.size();++i){
                auto label=dock_intelligence::safeMenuLabel(verified[i].title)+L"  ·  "+to_wstring(i+1);
                AppendMenuW(menu,MF_STRING|(verified[i].active?MF_CHECKED:0),UINT_PTR(i+1),label.c_str());
            }
            if((favoriteIndex>=0||imported)&&!matchExe.empty()){
                AppendMenuW(menu,MF_SEPARATOR,0,nullptr);
                AppendMenuW(menu,MF_STRING,UINT_PTR(verified.size()+1),tr(L"Open another instance",L"فتح نافذة جديدة"));
            }
            POINT p{};GetCursorPos(&p);SetForegroundWindow(host);
            int selected=TrackPopupMenu(menu,TPM_RETURNCMD|TPM_RIGHTBUTTON|(ar?TPM_LAYOUTRTL:0),p.x,p.y,0,host,nullptr);
            DestroyMenu(menu);
            if(selected>=1&&size_t(selected)<=verified.size())activateRunning(verified[selected-1]);
            else if(size_t(selected)==verified.size()+1&&(favoriteIndex>=0||imported)&&!matchExe.empty())launch(file);
            return;
        }
        if(!verified.empty()){
            auto found=std::find_if(verified.begin(),verified.end(),[](const auto& r){return r.active;});
            activateRunning(found==verified.end()?verified.front():*found);
        }else if(windows.empty()&&(favoriteIndex>=0||imported))launch(file);
        // A transient running-app slot must never relaunch after its window closed.
    }
};
using Links=vector<std::unique_ptr<Link>>;
// Keep HICONs and resolved simple shortcut metadata across discovery passes.
inline bool populate(Links& links,const J& cfg,bool dock,bool replacement=false,const vector<windowsPins::Pin>* pins=nullptr){
    using dock_intelligence::Slot;
    using dock_intelligence::Running;
    vector<Slot> old;
    std::multimap<wstring,std::unique_ptr<Link>> cache;
    for(auto& link:links){old.push_back(link->snapshot());auto file=link->file;cache.emplace(file,std::move(link));}
    links.clear();
    vector<Slot> favorites;
    int index=-1;
    for(const auto& entry:get(cfg,"items")){
        ++index;
        if(!entry.is_string())continue;
        auto file=ws(entry.get<string>()),label=fs::path(file).stem().wstring();
        if(label.empty()||file.starts_with(L"http"))label=file;
        wstring match;
        if(dock){
            auto found=cache.find(file);
            match=found!=cache.end()?found->second->matchExe:localAppTarget(file);
        }
        favorites.push_back({file,label,std::move(match),index,false,{}});
    }
    const auto& excluded=get(cfg,"excludedApps");
    auto hidden=[&](const wstring& file){return desktop_dock::hasPath(excluded,utf(file),desktop_dock::equal);};
    if(replacement&&pins)for(const auto& pin:*pins){
        if(hidden(pin.shortcut)||hidden(pin.matchExe))continue;
        const bool duplicate=std::any_of(favorites.begin(),favorites.end(),[&](const Slot& slot){
            return !_wcsicmp(slot.file.c_str(),pin.shortcut.c_str())||
                (!pin.matchExe.empty()&&!_wcsicmp(slot.matchExe.c_str(),pin.matchExe.c_str()));
        });
        if(!duplicate&&favorites.size()<80)favorites.push_back({pin.shortcut,pin.label,pin.matchExe,-1,true,{}});
    }
    vector<Running> windows;
    bool running=flag(cfg,"running",replacement),indicator=flag(cfg,"indicator",true);
    if(dock&&(running||indicator||flag(cfg,"windowPreview")||flag(cfg,"showProgress"))){
        struct Args {vector<Running>* windows;HWND foreground;} args{&windows,GetForegroundWindow()};
        EnumWindows([](HWND h,LPARAM data)->BOOL {
            auto& a=*reinterpret_cast<Args*>(data);
            if(a.windows->size()>=256)return FALSE;
            if(!IsWindowVisible(h)||GetWindow(h,GW_OWNER)||(GetWindowLongW(h,GWL_EXSTYLE)&WS_EX_TOOLWINDOW)||
               !GetWindowTextLengthW(h)||h==GetShellWindow())return TRUE;
            DWORD cloaked=0;DwmGetWindowAttribute(h,DWMWA_CLOAKED,&cloaked,sizeof(cloaked));
            if(cloaked)return TRUE;
            DWORD pid=0,thread=GetWindowThreadProcessId(h,&pid);
            if(!thread||!pid||pid==GetCurrentProcessId())return TRUE;
            HANDLE p=OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION,FALSE,pid);if(!p)return TRUE;
            wchar_t exe[32768]{},title[200]{};DWORD n=32768;
            bool ok=QueryFullProcessImageNameW(p,0,exe,&n);auto start=processStart(p);
            GetWindowTextW(h,title,200);DWORD after=0;
            ok=ok&&start&&GetWindowThreadProcessId(h,&after)==thread&&after==pid;
            CloseHandle(p);
            if(!ok||!localPath(utf(exe))||!*title)return TRUE;
            a.windows->push_back({reinterpret_cast<std::uintptr_t>(h),pid,exe,title,fs::path(exe).stem().wstring(),h==a.foreground,thread,start});
            return TRUE;
        },reinterpret_cast<LPARAM>(&args));
    }
    if(dock)windows.erase(std::remove_if(windows.begin(),windows.end(),[&](const auto& w){
        if(!hidden(w.exe))return false;
        // An independently saved favorite for this exact app stays usable.
        return std::none_of(favorites.begin(),favorites.end(),[&](const auto& f){return dock_intelligence::same(f.matchExe,w.exe);});
    }),windows.end());
    auto slots=dock_intelligence::makeSlots(std::move(favorites),std::move(windows),dock&&running,flag(cfg,"groupRunning",true));
    if(dock){
        if(flag(cfg,"showProgress"))for(auto& slot:slots){
            for(auto& win:slot.windows){auto p=reportedDownload(win);if(p.percent>=0){slot.progress=p.percent;slot.progressState=p.state;break;}}
        }
        auto folders=dock_features::folders(cfg,desktop_dock::equal);
        vector<Slot> collapsed;std::set<string> emitted;
        for(const auto& slot:slots){
            auto folder=slot.favoriteIndex<0?folders.end():std::find_if(folders.begin(),folders.end(),[&](const auto& f){
                return std::any_of(f.paths.begin(),f.paths.end(),[&](const auto& path){return desktop_dock::equal(path,utf(slot.file));});});
            if(folder==folders.end()){collapsed.push_back(slot);continue;}
            if(!emitted.insert(folder->id).second)continue;
            Slot grouped;grouped.file=L"ouzen-folder:"+ws(folder->id);grouped.label=ws(folder->name);grouped.folderId=folder->id;
            for(const auto& member:slots)if(member.favoriteIndex>=0&&std::any_of(folder->paths.begin(),folder->paths.end(),[&](const auto& path){return desktop_dock::equal(path,utf(member.file));})){
                grouped.members.push_back(member);grouped.windows.insert(grouped.windows.end(),member.windows.begin(),member.windows.end());}
            if(grouped.members.size()>=2)collapsed.push_back(std::move(grouped));
            else collapsed.push_back(slot);
        }
        slots=std::move(collapsed);
    }
    for(const auto& slot:slots){
        auto found=cache.find(slot.file);
        if(found==cache.end())links.push_back(std::make_unique<Link>(slot));
        else{
            auto link=std::move(found->second);cache.erase(found);
            link->update(slot);links.push_back(std::move(link));
        }
    }
    return old!=slots;
}
} // namespace ouzen
