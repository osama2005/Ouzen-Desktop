#pragma once
#include "../Ouzen.Desktop.Core/Common.hpp"
#include <tuple>
#include "WindowsPins.hpp"
namespace ouzen {
struct Link {
    wstring file, label;
    HWND running{};
    bool active{};
    HICON icon{};
    Link(wstring file, wstring name, HWND h = nullptr)
        : file(file), label(name), running(h), active(h && GetForegroundWindow() == h) {
        SHFILEINFOW info{};
        if (SHGetFileInfoW(file.c_str(), 0, &info, sizeof(info), SHGFI_ICON | SHGFI_LARGEICON))
            icon = info.hIcon;
        if (!icon)
            icon = CopyIcon(LoadIconW(nullptr, IDI_APPLICATION));
    }
    ~Link() {
        if (icon)
            DestroyIcon(icon);
    }
    void open() {
        if (running && IsWindow(running)) {
            if (IsIconic(running))
                ShowWindow(running, SW_RESTORE);
            SetForegroundWindow(running);
        } else
            launch(file);
    }
};
using Links = vector<std::unique_ptr<Link>>;
// Keep HICONs across discovery passes. Only repaint a dock if its visible state changed.
inline bool populate(Links &links, const J &cfg, bool dock, bool replacement=false, const vector<windowsPins::Pin>* pins=nullptr) {
    using Stamp = std::tuple<wstring, wstring, HWND, bool>;
    vector<Stamp> old;
    std::multimap<wstring, std::unique_ptr<Link>> cache;
    for (auto &link : links) {
        old.emplace_back(link->file, link->label, link->running, link->active);
        auto path = link->file;
        cache.emplace(path, std::move(link));
    }
    links.clear();
    auto insert = [&](const wstring &file, const wstring &label, HWND h) {
        auto it = cache.find(file);
        if (it == cache.end())
            links.push_back(std::make_unique<Link>(file, label, h));
        else {
            auto value = std::move(it->second);
            cache.erase(it);
            value->label = label;
            value->running = h;
            value->active = h && GetForegroundWindow() == h;
            links.push_back(std::move(value));
        }
    };
    for (auto &s : get(cfg, "items")) {
        if (!s.is_string())
            continue;
        auto file = ws(s.get<string>());
        auto label = fs::path(file).stem().wstring();
        if (label.empty() || file.starts_with(L"http"))
            label = file;
        insert(file, label, nullptr);
    }
    if(replacement && pins)for(const auto& pin:*pins) {
        const bool duplicate=std::any_of(links.begin(),links.end(),[&](const auto& link){
            return !_wcsicmp(link->file.c_str(),pin.shortcut.c_str()) ||
                   (!pin.matchExe.empty()&&!_wcsicmp(link->file.c_str(),pin.matchExe.c_str()));
        });
        if(!duplicate && links.size()<80)insert(pin.shortcut,pin.label,nullptr);
    }
    if (!dock || (!flag(cfg, "running", replacement) && !flag(cfg, "indicator", true)))
        return true;
    struct Args {
        Links *links;
        bool add;
        decltype(insert) *append;
        const vector<windowsPins::Pin>* pins;
    } args{&links, flag(cfg, "running", replacement), &insert, pins};
    EnumWindows(
        [](HWND h, LPARAM data) -> BOOL {
            if (!IsWindowVisible(h) || GetWindow(h, GW_OWNER) ||
                GetWindowLongW(h, GWL_EXSTYLE) & WS_EX_TOOLWINDOW || !GetWindowTextLengthW(h) ||
                h == GetShellWindow())
                return TRUE;
            DWORD cloaked = 0;
            DwmGetWindowAttribute(h, DWMWA_CLOAKED, &cloaked, sizeof(cloaked));
            if (cloaked)
                return TRUE;
            DWORD pid;
            GetWindowThreadProcessId(h, &pid);
            if (pid == GetCurrentProcessId())
                return TRUE;
            HANDLE proc = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, FALSE, pid);
            if (!proc)
                return TRUE;
            wchar_t file[32768], title[200];
            DWORD len = 32768;
            BOOL ok = QueryFullProcessImageNameW(proc, 0, file, &len);
            CloseHandle(proc);
            if (!ok)
                return TRUE;
            auto &a = *reinterpret_cast<Args *>(data);
            for (auto &link : *a.links)
                if (!_wcsicmp(link->file.c_str(), file) || (a.pins && std::any_of(a.pins->begin(),a.pins->end(),[&](const auto& pin){
                    return !pin.matchExe.empty() && !_wcsicmp(pin.shortcut.c_str(),link->file.c_str()) &&
                           !_wcsicmp(pin.matchExe.c_str(),file);
                }))) {
                    if (!link->running || GetForegroundWindow() == h) {
                        link->running = h;
                        link->active = GetForegroundWindow() == h;
                    }
                    return TRUE;
                }
            if (a.add && a.links->size() < 80) {
                GetWindowTextW(h, title, 200);
                (*a.append)(file, title, h);
            }
            return TRUE;
        },
        (LPARAM)&args);
    if (old.size() != links.size())
        return true;
    for (size_t i = 0; i < links.size(); i++) {
        auto &link = *links[i];
        if (old[i] != std::tie(link.file, link.label, link.running, link.active))
            return true;
    }
    return false;
}
} // namespace ouzen
