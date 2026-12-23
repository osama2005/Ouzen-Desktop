#pragma once
#include "Live.hpp"
#include "../Ouzen.Desktop.Storage/Settings.hpp"
#include <shellscalingapi.h>
namespace ouzen::walls {
inline ComPtr<IDesktopWallpaper> desktop;
inline J previous, applied;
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
    J screens = monitorList();
    if (screens.empty())
        throw std::runtime_error("No monitors");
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
    previous = J();
    applied = J();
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
inline void apply(bool force) {
    J config = get(state, "walls");
    if (!config.is_object())
        config = J::object();
    if(auto scheduled=schedulePicture(ctx.minute);!scheduled.empty())
        config=J{{"*", {{"path",scheduled}}}};
    // Existing profile-bound wallpaper keeps precedence over the clock.
    for (auto &p : get(state, "custom"))
        if (str(p, "name") == policy.profile && media(str(p, "wall")))
            config = J{{"*", {{"path", str(p, "wall")}}}};
    if (config.empty()) {
        if (!previous.is_null() || (!safe && existsFile((local / L"original-wallpaper.json").wstring())))
            restore();
        return;
    }
    bool changed = force || previous != config;
    J signature = J::array({config, policy.pause, policy.frameLimit, flag(state, "hardware", true)});
    if (!force && applied == signature)
        return;
    previous = config;
    applied = signature;
    clear();
    HWND parent = nullptr;
    int speed = 15;
    bool warned = false;
    for (auto &d : displays) {
        auto id = config.contains(d.id) ? d.id : "*";
        if (!config.contains(id))
            continue;
        auto &props = config[id];
        auto path = str(props, "path"), mode = str(props, "mode", "fill");
        bool span = mode == "span" && id == "*";
        if (span && !d.primary)
            continue;
        if (!existsFile(ws(path))) {
            logError(ar ? "ملف الخلفية غير موجود" : "Wallpaper file missing");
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
                check(desktop->SetWallpaper(span ? nullptr : ws(d.id).c_str(), ws(path).c_str()),
                      "Cannot apply image. Check the format.");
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
            logError(error.what());
        }
    }
    if (!movies.empty())
        SetTimer(host, 2, 1000 / std::min(speed, policy.frameLimit), nullptr);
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
