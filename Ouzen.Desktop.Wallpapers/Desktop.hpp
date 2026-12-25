#pragma once
#include "Live.hpp"
#include "../Ouzen.Desktop.Storage/Settings.hpp"
#include <shellscalingapi.h>
namespace ouzen::walls {
inline ComPtr<IDesktopWallpaper> desktop;
inline J previous, applied;
inline constexpr UINT_PTR RetryTimer=88;
inline J retrySignature;
inline int retryAttempts=0;
inline bool retryPending=false;
inline string applyWarning;
inline void cancelRetry(){
    KillTimer(host,RetryTimer);
    retrySignature=J();retryAttempts=0;retryPending=false;
}
// Explicit re-selection of the same image retries only the wallpaper. Do not
// clear other panels or force a global refresh of Explorer.
inline void invalidate(){
    cancelRetry();previous=J();applied=J();
}
inline J monitorList() {
    J result = J::array();
    for (auto &d : displays) {
        LPWSTR wp = nullptr;
        string path;
        if (desktop && good(desktop->GetWallpaper(ws(d.id).c_str(), &wp)) && wp)
            path = utf(wp);
        CoTaskMemFree(wp);
        result.push_back({{"id", d.id},
                          {"primary", d.primary},
                          {"width", d.bounds.right - d.bounds.left},
                          {"height", d.bounds.bottom - d.bounds.top},
                          {"workWidth", d.work.right - d.work.left},
                          {"workHeight", d.work.bottom - d.work.top},
                          {"dpi", d.dpi},
                          {"current", path}});
    }
    return result;
}
inline void monitors() {
    desktop.Reset();
    displays.clear();
    CoCreateInstance(CLSID_DesktopWallpaper, nullptr, CLSCTX_ALL, IID_PPV_ARGS(&desktop));
    EnumDisplayMonitors(
        nullptr, nullptr,
        [](HMONITOR m, HDC, LPRECT, LPARAM) -> BOOL {
            MONITORINFOEXW mi{};
            mi.cbSize = sizeof(mi);
            if (!GetMonitorInfoW(m, &mi))
                return TRUE;
            UINT x = 96, y = 96;
            GetDpiForMonitor(m, MDT_EFFECTIVE_DPI, &x, &y);
            string id = utf(mi.szDevice);
            UINT count = 0;
            if (desktop && good(desktop->GetMonitorDevicePathCount(&count))) {
                for (UINT i = 0; i < count; i++) {
                    LPWSTR dev = nullptr;
                    RECT r{};
                    if (good(desktop->GetMonitorDevicePathAt(i, &dev)) && dev &&
                        good(desktop->GetMonitorRECT(dev, &r)) && EqualRect(&r, &mi.rcMonitor))
                        id = utf(dev);
                    CoTaskMemFree(dev);
                }
            }
            displays.push_back({id, mi.rcMonitor, mi.rcWork, (int)x, bool(mi.dwFlags & MONITORINFOF_PRIMARY)});
            return TRUE;
        },
        0);
}
inline void snapshot() {
    if (!desktop)
        throw std::runtime_error("Desktop wallpaper API unavailable");
    auto file = local / L"original-wallpaper.json";
    if (existsFile(file.wstring())) {
        if (!readJson(file).contains("screens"))
            throw std::runtime_error("Original wallpaper backup is invalid");
        return;
    }
    DESKTOP_WALLPAPER_POSITION pos;
    check(desktop->GetPosition(&pos), "Wallpaper position");
    // Persist only confirmed native monitor IDs and readbacks. A fallback
    // EnumDisplayMonitors name is not necessarily an IDesktopWallpaper ID.
    UINT count=0;
    check(desktop->GetMonitorDevicePathCount(&count),"Wallpaper displays");
    J screens=J::array();
    for(UINT i=0;i<count;i++){
        LPWSTR id=nullptr,path=nullptr;
        auto result=desktop->GetMonitorDevicePathAt(i,&id);
        if(SUCCEEDED(result)&&id)result=desktop->GetWallpaper(id,&path);
        string monitor=id?utf(id):"",current=path?utf(path):"";
        CoTaskMemFree(id);CoTaskMemFree(path);
        check(result,"Original wallpaper for display");
        if(monitor.empty())throw std::runtime_error("Wallpaper display unavailable");
        screens.push_back({{"id",monitor},{"current",current}});
    }
    if(screens.empty())throw std::runtime_error("No monitors");
    COLORREF bg = 0;
    desktop->GetBackgroundColor(&bg);
    J backup = {{"screens", screens}, {"position", int(pos)}, {"color", bg}};
    ComPtr<IShellItemArray> slide;
    if (good(desktop->GetSlideshow(&slide)) && slide) {
        DWORD n = 0;
        slide->GetCount(&n);
        J sources = J::array();
        for (DWORD i = 0; i < n; i++) {
            ComPtr<IShellItem> item;
            LPWSTR p = nullptr;
            if (good(slide->GetItemAt(i, &item)) && good(item->GetDisplayName(SIGDN_FILESYSPATH, &p)) && p)
                sources.push_back(utf(p));
            CoTaskMemFree(p);
        }
        DESKTOP_SLIDESHOW_OPTIONS opt{};
        UINT interval = 60000;
        desktop->GetSlideshowOptions(&opt, &interval);
        backup["slides"] = sources;
        backup["shuffle"] = int(opt);
        backup["interval"] = interval;
    }
    writeJson(file, backup);
}
inline void restore() {
    clear();
    invalidate();
    if(lastError==applyWarning)lastError.clear();
    applyWarning.clear();
    auto file = local / L"original-wallpaper.json";
    J b = readJson(file);
    if (!desktop || !b.contains("screens"))
        return;
    bool ok = good(desktop->SetPosition((DESKTOP_WALLPAPER_POSITION)num(b, "position", 4, 0, 5)));
    for (auto &s : b["screens"]) {
        auto original = wide(s, "current");
        if (!original.empty() && !existsFile(original)) {
            ok = false;
            continue;
        }
        if (FAILED(desktop->SetWallpaper(wide(s, "id").c_str(), original.empty() ? nullptr : original.c_str())))
            ok = false;
    }
    if (b.contains("color"))
        desktop->SetBackgroundColor(b["color"].get<DWORD>());
    if (!get(b, "slides").empty()) {
        vector<PIDLIST_ABSOLUTE> ids;
        for (auto &p : b["slides"]) {
            auto id = ILCreateFromPathW(ws(p.get<string>()).c_str());
            if (id)
                ids.push_back(id);
        }
        ComPtr<IShellItemArray> slides;
        if (!ids.empty() &&
            good(SHCreateShellItemArrayFromIDLists((UINT)ids.size(), (PCIDLIST_ABSOLUTE *)ids.data(), &slides))) {
            if (FAILED(desktop->SetSlideshow(slides.Get())))
                ok = false;
            desktop->SetSlideshowOptions((DESKTOP_SLIDESHOW_OPTIONS)num(b, "shuffle", 0),
                                         num(b, "interval", 60000, 1000, INT_MAX));
        } else
            ok = false;
        for (auto p : ids)
            ILFree(p);
    }
    if (ok)
        DeleteFileW(file.c_str());
    else
        logError("Restore incomplete. Original wallpaper backup retained.");
}
// A scheduled still image is a temporary policy override, never a saved
// wallpaper assignment. Recheck each path component from a fixed local drive
// and reject offline/reparse targets before any wallpaper API is called.
inline string schedulePicture(int minute) {
    auto candidate=timeAppearanceWallpaper(state,minute,safe);
    if(candidate.empty())return {};
    try{
        fs::path target(ws(candidate));
        if(!target.is_absolute()||target.lexically_normal()!=target||
           GetDriveTypeW(target.root_path().c_str())!=DRIVE_FIXED)return {};
        fs::path current=target.root_path();
        for(const auto &part:target.relative_path()){
            if(part==L"."||part==L"..")return {};
            current/=part;
            DWORD attr=GetFileAttributesW(current.c_str());
            if(attr==INVALID_FILE_ATTRIBUTES||(attr&(FILE_ATTRIBUTE_REPARSE_POINT|FILE_ATTRIBUTE_OFFLINE)))return {};
            if(current!=target&&!(attr&FILE_ATTRIBUTE_DIRECTORY))return {};
            if(current==target&&(attr&FILE_ATTRIBUTE_DIRECTORY))return {};
        }
        return candidate;
    }catch(...){return {};}
}
inline J effectiveConfig() {
    J config = get(state, "walls");
    if (!config.is_object())
        config = J::object();
    if(auto scheduled=schedulePicture(ctx.minute);!scheduled.empty())
        config=J{{"*", {{"path",scheduled}}}};
    // Existing profile-bound wallpaper keeps precedence over the clock.
    for (auto &p : get(state, "custom"))
        if (str(p, "name") == policy.profile && media(str(p, "wall")))
            config = J{{"*", {{"path", str(p, "wall")}}}};
    return config;
}
inline bool nativePictureReadback(const wchar_t* monitor,const wstring& file){
    LPWSTR actual=nullptr;
    const HRESULT result=desktop->GetWallpaper(monitor,&actual);
    bool same=false;
    if(result==S_OK&&actual){
        try{same=_wcsicmp(fs::path(actual).lexically_normal().c_str(),fs::path(file).lexically_normal().c_str())==0;}
        catch(...){}
    }
    CoTaskMemFree(actual);
    return same;
}
inline bool nativePictureMatches(const wchar_t* monitor,const wstring& file){
    if(nativePictureReadback(monitor,file))return true;
    if(monitor)return false;
    // GetWallpaper(nullptr) can return S_FALSE even when attached displays
    // match (for example remembered detached displays). Verify each attached
    // native monitor; no fake confirmation on an empty monitor set.
    UINT count=0;
    if(FAILED(desktop->GetMonitorDevicePathCount(&count)))return false;
    bool found=false;
    for(UINT i=0;i<count;i++){
        LPWSTR id=nullptr;RECT bounds{};
        const HRESULT result=desktop->GetMonitorDevicePathAt(i,&id);
        if(FAILED(result)||!id){CoTaskMemFree(id);return false;}
        const bool attached=desktop->GetMonitorRECT(id,&bounds)==S_OK;
        bool match=!attached||nativePictureReadback(id,file);
        CoTaskMemFree(id);
        if(!match)return false;
        found|=attached;
    }
    return found;
}
inline void apply(bool force,bool timedRetry=false) {
    J config=effectiveConfig();
    if (config.empty()) {
        if (!previous.is_null() || (!safe && existsFile((local / L"original-wallpaper.json").wstring())))
            restore();
        else cancelRetry();
        return;
    }
    J signature=J::array({config, policy.pause, policy.frameLimit, flag(state,"hardware",true)});
    if(!force && applied==signature)return;
    // One bounded retry after a failed native assignment, not a busy loop.
    // A new requested signature (or explicit re-selection) starts fresh.
    if((force&&!timedRetry)||retrySignature!=signature){
        cancelRetry();retrySignature=signature;
    }else if(!timedRetry&&(retryPending||retryAttempts>=2))return;
    if(timedRetry)retryPending=false;
    ++retryAttempts;
    const bool changed=force||previous!=config;
    clear();
    HWND parent=nullptr;
    int speed=15;
    bool warned=false,allPictureDone=false,targeted=false;
    string failure;
    auto fail=[&](const string& reason){if(failure.empty())failure=reason;};
    if(displays.empty())fail("No wallpaper displays available");

    for (auto &d : displays) {
        auto id = config.contains(d.id) ? d.id : "*";
        if (!config.contains(id))
            continue;
        targeted=true;
        auto &props = config[id];
        auto path = str(props, "path"), mode = str(props, "mode", "fill");
        bool span = mode == "span" && id == "*";
        // Native all-monitor assignment avoids a stale per-monitor fallback
        // device name for the ordinary "All displays" image selection.
        bool globalStill=still(path)&&id=="*"&&config.size()==1;
        if(globalStill){if(allPictureDone)continue;allPictureDone=true;}
        else if(span&&!d.primary)continue;
        if (!existsFile(ws(path))) {
            fail(ar ? "ملف الخلفية غير موجود" : "Wallpaper file missing");
            continue;
        }
        try {
            if (still(path)) {
                if (!changed)
                    continue;
                snapshot();
                auto pos = mode == "stretch"  ? DWPOS_STRETCH
                           : mode == "center" ? DWPOS_CENTER
                           : mode == "tile"   ? DWPOS_TILE
                           : mode == "fit"    ? DWPOS_FIT
                           : span             ? DWPOS_SPAN
                                              : DWPOS_FILL;
                check(desktop->SetPosition(pos), "Wallpaper layout");
                const auto monitor=ws(d.id),file=ws(path);
                const wchar_t* target=(span||globalStill)?nullptr:monitor.c_str();
                check(desktop->SetWallpaper(target,file.c_str()),"Cannot apply image. Check the format.");
                if(!nativePictureMatches(target,file))
                    throw std::runtime_error("Windows wallpaper readback has not confirmed the selected file");
            } else if (!policy.pause) {
                if (!parent && !warned) {
                    parent = surface();
                    warned = true;
                }
                if (!parent)
                    throw std::runtime_error("Explorer does not expose a live background surface on this build.");
                auto movie = std::make_unique<Movie>();
                auto rect = d.bounds;
                if (span)
                    for (auto &mon : displays)
                        UnionRect(&rect, &rect, &mon.bounds);
                movie->start(parent, rect, props, !d.primary && id == "*" && !span);
                speed = std::max(speed, num(props, "fps", 30, 15, 60));
                movies.push_back(std::move(movie));
            }
        } catch (const std::exception &error) {
            fail(error.what());
        }
    }
    if(!targeted)fail(ar?"الشاشة المختارة غير متاحة":"Selected wallpaper display is unavailable");
    if(!movies.empty())SetTimer(host,2,1000/std::min(speed,policy.frameLimit),nullptr);
    if(failure.empty()){
        previous=config;applied=signature;cancelRetry();
        if(lastError==applyWarning)lastError.clear();
        applyWarning.clear();
    }else{
        // Do not poison the successful-application cache after a failed
        // SetWallpaper, missing COM interface, or live surface creation.
        applied=J();
        if(retryAttempts<2)retryPending=SetTimer(host,RetryTimer,650,nullptr)!=0;
        if(!retryPending)retryAttempts=2;
        applyWarning=(retryPending?
            (ar?"حُفظت الخلفية، ونعيد محاولة تطبيقها تلقائيًا: ":"Wallpaper saved; retrying application automatically: "):
            (ar?"حُفظت الخلفية، لكن ويندوز لم يؤكد تطبيقها: ":"Wallpaper saved, but Windows did not confirm application: "))+failure;
        logError(applyWarning);
    }
}
inline void retry(){
    KillTimer(host,RetryTimer);
    if(closing){cancelRetry();return;}
    if(!retryPending)return;
    // Reacquire only the wallpaper interface and monitor mapping. No global
    // desktop reload, no Explorer restart, no re-creation of widget/dock HWNDs.
    monitors();
    apply(false,true);
}
inline uint64_t deadline = 0;
inline void advance() {
    auto &list = get(state, "playlist");
    if (list.empty())
        return;
    auto current = str(get(get(state, "walls"), "*"), "path");
    size_t i = 0;
    while (i < list.size() && list[i] != current)
        ++i;
    for (size_t k = 0; k < list.size(); k++) {
        i = i >= list.size() ? 0 : (i + 1) % list.size();
        if (existsFile(ws(list[i].get<string>()))) {
            J opts = get(get(state, "walls"), "*");
            if (!opts.is_object())
                opts = J::object();
            opts["path"] = list[i];
            opts["source"] = list[i];
            if (state.contains("mute"))
                opts["mute"] = flag(state, "mute", true);
            state["walls"] = J{{"*", opts}};
            saveState();
            deadline = 0;
            requestRefresh();
            break;
        }
    }
}
} // namespace ouzen::walls
