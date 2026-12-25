#pragma once
#include "../Ouzen.Desktop.Core/Common.hpp"
#include "NexusModel.hpp"
#include "NexusCommands.hpp"

namespace ouzen::nexus::popups {

struct RunningWin {
    HWND hwnd = nullptr;
    DWORD pid = 0;
    wstring exe;
    wstring title;
    bool active = false;
    bool minimized = false;
};

inline void focusWindow(HWND hwnd) {
    if (!IsWindow(hwnd))
        return;
    if (IsIconic(hwnd))
        ShowWindow(hwnd, SW_RESTORE);
    SetForegroundWindow(hwnd);
}

inline void openItemTarget(const J &item);

inline void showGridStack(HWND owner, const wstring &folderPath, POINT pt, int depth = 0) {
    if (depth > 4 || folderPath.empty() || !isSafeLocalPath(utf(folderPath)))
        return;
    DWORD attr = GetFileAttributesW(folderPath.c_str());
    if (attr == INVALID_FILE_ATTRIBUTES || !(attr & FILE_ATTRIBUTE_DIRECTORY)) {
        launch(folderPath);
        return;
    }
    HMENU menu = CreatePopupMenu();
    if (!menu)
        return;
    struct Entry {
        wstring full;
        bool dir;
    };
    vector<Entry> entries;
    entries.push_back({folderPath, false});
    AppendMenuW(menu, MF_STRING, 1, tr(L"Open folder in Explorer", L"فتح المجلد في المستكشف"));
    AppendMenuW(menu, MF_SEPARATOR, 0, nullptr);
    WIN32_FIND_DATAW fd{};
    wstring pattern = folderPath;
    if (!pattern.ends_with(L'\\') && !pattern.ends_with(L'/'))
        pattern.push_back(L'\\');
    pattern.push_back(L'*');
    HANDLE hFind = FindFirstFileW(pattern.c_str(), &fd);
    if (hFind != INVALID_HANDLE_VALUE) {
        int count = 0;
        do {
            if (!wcscmp(fd.cFileName, L".") || !wcscmp(fd.cFileName, L".."))
                continue;
            if (fd.dwFileAttributes & (FILE_ATTRIBUTE_HIDDEN | FILE_ATTRIBUTE_SYSTEM))
                continue;
            bool isDir = (fd.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY) != 0;
            wstring full = folderPath;
            if (!full.ends_with(L'\\') && !full.ends_with(L'/'))
                full.push_back(L'\\');
            full += fd.cFileName;
            wstring label = (isDir ? L"📁 " : L"") + wstring(fd.cFileName);
            entries.push_back({full, isDir});
            AppendMenuW(menu, MF_STRING, static_cast<UINT_PTR>(entries.size()), label.c_str());
            if (++count >= 48)
                break;
        } while (FindNextFileW(hFind, &fd));
        FindClose(hFind);
    }
    SetForegroundWindow(owner);
    int chosen = TrackPopupMenu(menu, TPM_RETURNCMD | TPM_RIGHTBUTTON | (ar ? TPM_LAYOUTRTL : 0), pt.x, pt.y, 0, owner, nullptr);
    DestroyMenu(menu);
    PostMessageW(owner, WM_NULL, 0, 0);
    if (chosen == 1) {
        launch(folderPath);
    } else if (chosen >= 2 && static_cast<size_t>(chosen) <= entries.size()) {
        const auto &e = entries[static_cast<size_t>(chosen) - 1];
        if (e.dir)
            showGridStack(owner, e.full, pt, depth + 1);
        else
            launch(e.full);
    }
}

inline void showSubDock(HWND owner, const J &item, POINT pt) {
    const auto &children = get(item, "children");
    if (!children.is_array() || children.empty())
        return;
    HMENU menu = CreatePopupMenu();
    if (!menu)
        return;
    vector<J> list;
    for (const auto &ch : children) {
        string kind = jstr(ch, "kind");
        if (kind == "separator") {
            AppendMenuW(menu, MF_SEPARATOR, 0, nullptr);
            continue;
        }
        wstring lbl = ws(jstr(ch, "label"));
        if (lbl.empty()) {
            if (kind == "command")
                lbl = commandLabel(jstr(ch, "target"));
            else
                lbl = fs::path(ws(jstr(ch, "target"))).filename().wstring();
        }
        if (lbl.empty())
            lbl = L"Item";
        list.push_back(ch);
        AppendMenuW(menu, MF_STRING, static_cast<UINT_PTR>(list.size()), lbl.c_str());
    }
    SetForegroundWindow(owner);
    int chosen = TrackPopupMenu(menu, TPM_RETURNCMD | TPM_RIGHTBUTTON | (ar ? TPM_LAYOUTRTL : 0), pt.x, pt.y, 0, owner, nullptr);
    DestroyMenu(menu);
    PostMessageW(owner, WM_NULL, 0, 0);
    if (chosen >= 1 && static_cast<size_t>(chosen) <= list.size())
        openItemTarget(list[static_cast<size_t>(chosen) - 1]);
}

inline void launchPadAll(const J &item) {
    const auto &children = get(item, "children");
    if (!children.is_array())
        return;
    for (const auto &ch : children) {
        if (jstr(ch, "kind") != "launchpad")
            openItemTarget(ch);
    }
}

inline void showRunningList(HWND owner, const vector<RunningWin> &wins, POINT pt) {
    if (wins.empty())
        return;
    if (wins.size() == 1) {
        focusWindow(wins[0].hwnd);
        return;
    }
    HMENU menu = CreatePopupMenu();
    if (!menu)
        return;
    for (size_t i = 0; i < wins.size(); ++i) {
        wstring caption = wins[i].title.empty() ? fs::path(wins[i].exe).filename().wstring() : wins[i].title;
        if (caption.size() > 64)
            caption = caption.substr(0, 61) + L"...";
        AppendMenuW(menu, MF_STRING | (wins[i].active ? MF_CHECKED : 0), static_cast<UINT_PTR>(i + 1), caption.c_str());
    }
    SetForegroundWindow(owner);
    int chosen = TrackPopupMenu(menu, TPM_RETURNCMD | TPM_RIGHTBUTTON | (ar ? TPM_LAYOUTRTL : 0), pt.x, pt.y, 0, owner, nullptr);
    DestroyMenu(menu);
    PostMessageW(owner, WM_NULL, 0, 0);
    if (chosen >= 1 && static_cast<size_t>(chosen) <= wins.size())
        focusWindow(wins[static_cast<size_t>(chosen) - 1].hwnd);
}

inline void openItemTarget(const J &item) {
    string kind = jstr(item, "kind");
    string target = jstr(item, "target");
    if (kind == "command") {
        executeCommand(target);
    } else if (kind == "url") {
        if (isSafeUrl(target))
            launch(ws(target));
    } else if (kind == "app") {
        if (!target.empty())
            launch(ws(target));
    } else if (kind == "module") {
        if (target == "recycleBin")
            ShellExecuteW(nullptr, L"open", L"shell:RecycleBinFolder", nullptr, nullptr, SW_SHOWNORMAL);
        else if (target == "cpu" || target == "ram" || target == "net" || target == "disk")
            executeCommand("task_manager");
        else if (target == "clock" || target == "calendar")
            launchUI(L"--full home");
        else
            launchUI(L"--full monitor");
    } else if (kind == "launchpad") {
        launchPadAll(item);
    } else if (kind == "gridstack") {
        POINT pt{};
        GetCursorPos(&pt);
        showGridStack(host, ws(target), pt);
    } else if (kind == "subdock") {
        POINT pt{};
        GetCursorPos(&pt);
        showSubDock(host, item, pt);
    }
}

} // namespace ouzen::nexus::popups
