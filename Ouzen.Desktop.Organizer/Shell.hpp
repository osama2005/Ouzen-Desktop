#pragma once
#include "../Ouzen.Desktop.Storage/Settings.hpp"
#include <shlguid.h>
#include <shldisp.h>
namespace ouzen::shell {
inline ComPtr<IFolderView2> desktopView() {
    ComPtr<IShellWindows> windows;
    ComPtr<IDispatch> disp;
    long handle = 0;
    VARIANT empty{}, loc{};
    loc.vt = VT_I4;
    loc.lVal = CSIDL_DESKTOP;
    check(CoCreateInstance(CLSID_ShellWindows, nullptr, CLSCTX_LOCAL_SERVER, IID_PPV_ARGS(&windows)),
          "Shell windows");
    check(windows->FindWindowSW(&loc, &empty, SWC_DESKTOP, &handle, SWFO_NEEDDISPATCH, &disp), "Explorer");
    if (!disp)
        throw std::runtime_error("Explorer is unavailable");
    ComPtr<IServiceProvider> provider;
    check(disp.As(&provider), "Shell provider");
    ComPtr<IShellBrowser> browser;
    check(provider->QueryService(SID_STopLevelBrowser, IID_PPV_ARGS(&browser)), "Desktop shell");
    ComPtr<IShellView> view;
    check(browser->QueryActiveShellView(&view), "Desktop view");
    ComPtr<IFolderView2> fv;
    check(view.As(&fv), "Desktop icons");
    return fv;
}
inline J layout(const J *positions = nullptr) {
    auto fv = desktopView();
    int count = 0;
    check(fv->ItemCount(SVGIO_ALLVIEW, &count), "Icon count");
    ComPtr<IShellFolder> dir;
    check(fv->GetFolder(IID_PPV_ARGS(&dir)), "Desktop directory");
    if (positions && fv->GetAutoArrange() == S_OK)
        throw std::runtime_error(ar ? "أوقف الترتيب التلقائي لأيقونات سطح المكتب أولاً"
                                    : "Turn off Auto arrange icons on the desktop first");
    J items = J::object();
    vector<PITEMID_CHILD> ids;
    vector<POINT> points;
    for (int i = 0; i < count; i++) {
        PITEMID_CHILD pidl = nullptr;
        if (FAILED(fv->Item(i, &pidl)) || !pidl)
            continue;
        POINT p{};
        STRRET s{};
        wchar_t file[32768]{};
        if (good(fv->GetItemPosition(pidl, &p)) && good(dir->GetDisplayNameOf(pidl, SHGDN_FORPARSING, &s)) &&
            good(StrRetToBufW(&s, pidl, file, 32768))) {
            auto name = utf(file);
            items[name] = J{{"x", p.x}, {"y", p.y}};
            if (positions && positions->contains(name)) {
                auto &pos = (*positions)[name];
                ids.push_back(pidl);
                points.push_back({num(pos, "x", p.x), num(pos, "y", p.y)});
                continue;
            }
        }
        CoTaskMemFree(pidl);
    }
    if (!ids.empty()) {
        writeJson(local / L"layout-undo.json", items);
        HRESULT hr = fv->SelectAndPositionItems((UINT)ids.size(), (PCUITEMID_CHILD_ARRAY)ids.data(), points.data(),
                                                SVSI_POSITIONITEM);
        for (auto p : ids)
            CoTaskMemFree(p);
        check(hr, "Position icons");
    }
    return items;
}
inline bool hidden = false;
inline void icons(bool hide, int size) {
    auto file = local / L"original-icons.json";
    J old = readJson(file);
    if (!hide && !size && old.is_null()) {
        hidden = false;
        return;
    }
    auto view = desktopView();
    DWORD flags = 0;
    FOLDERVIEWMODE mode;
    int prev = 0;
    check(view->GetCurrentFolderFlags(&flags), "Desktop flags");
    check(view->GetViewModeAndIconSize(&mode, &prev), "Icon size");
    if (!old.is_object()) {
        old = J{{"hidden", bool(flags & FWF_NOICONS)}, {"size", prev}, {"mode", int(mode)}};
        writeJson(file, old);
    }
    bool target = hide || flag(old, "hidden");
    int goal = size ? size : num(old, "size", prev);
    if (bool(flags & FWF_NOICONS) != target)
        check(view->SetCurrentFolderFlags(FWF_NOICONS, target ? FWF_NOICONS : 0),
              "This Explorer build cannot change icon visibility");
    if (goal != prev)
        check(view->SetViewModeAndIconSize((FOLDERVIEWMODE)num(old, "mode", int(mode)), goal), "Icon size");
    hidden = hide;
    if (!hide && !size)
        DeleteFileW(file.c_str());
}
inline bool cursorChanged = false;
inline void cursor(const string &path) {
    if (cursorChanged) {
        SystemParametersInfoW(SPI_SETCURSORS, 0, nullptr, 0);
        cursorChanged = false;
    }
    if (path.empty())
        return;
    if (!localPath(path) || !contains({".cur", ".ani"}, extension(path)))
        throw std::runtime_error("CUR / ANI only");
    HCURSOR c =
        (HCURSOR)LoadImageW(nullptr, ws(path).c_str(), IMAGE_CURSOR, 0, 0, LR_LOADFROMFILE | LR_DEFAULTSIZE);
    if (!c || !SetSystemCursor(c, 32512))
        throw std::runtime_error("Invalid cursor");
    cursorChanged = true;
}
inline void appearance(bool reset) {
    try {
        if(!organizer::active()&&!organizer::conflict())
            icons(!reset && !safe && policy.hideIcons, reset || safe ? 0 : num(state, "iconSize", 0, 0, 256));
    } catch (std::exception &e) {
        logError(e.what());
    }
    try {
        cursor(reset || safe ? "" : str(state, "cursor"));
    } catch (std::exception &e) {
        logError(e.what());
    }
}
} // namespace ouzen::shell
