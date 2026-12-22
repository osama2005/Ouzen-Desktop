#pragma once
#define WINVER 0x0A00
#define _WIN32_WINNT 0x0A00
#define NTDDI_VERSION 0x0A000008
#define NOMINMAX
#define WIN32_LEAN_AND_MEAN
#include <winsock2.h>
#include <ws2tcpip.h>
#include <windows.h>
#include <shlobj.h>
#include <shlwapi.h>
#include <wrl/client.h>
#include <shellapi.h>
#include <commctrl.h>
#include <wtsapi32.h>
#include <sddl.h>
#include <dwmapi.h>
#include <tlhelp32.h>
#include <pdh.h>
#include <psapi.h>
#include <iphlpapi.h>
#include <d2d1.h>
#include <dwrite.h>
#include <wincodec.h>
#include <d3d11.h>
#include <d3d10.h>
#include <dxgi1_4.h>
#include <dcomp.h>
#include <mfapi.h>
#include <mfmediaengine.h>
#include <propvarutil.h>
#include <mmdeviceapi.h>
#include <endpointvolume.h>
#include <objidl.h>
#include <gdiplus.h>
#include <filesystem>
#include <fstream>
#include <memory>
#include <thread>
#include <cmath>
#include <map>
#include <atomic>
#include <ctime>
#include <functional>
#include "../Ouzen.Desktop.Profiles/Rules.hpp"
namespace ouzen {
using Microsoft::WRL::ComPtr;
namespace fs = std::filesystem;
using std::to_string;
using std::to_wstring;
using std::wstring;
inline wstring ws(const string &s) {
    auto n = MultiByteToWideChar(CP_UTF8, MB_ERR_INVALID_CHARS, s.c_str(), (int)s.size(), nullptr, 0);
    wstring t(n, 0);
    if (n)
        MultiByteToWideChar(CP_UTF8, MB_ERR_INVALID_CHARS, s.c_str(), (int)s.size(), t.data(), n);
    return t;
}
inline string utf(const wstring &w) {
    auto n = WideCharToMultiByte(CP_UTF8, 0, w.c_str(), (int)w.size(), nullptr, 0, nullptr, nullptr);
    string s(n, 0);
    if (n)
        WideCharToMultiByte(CP_UTF8, 0, w.c_str(), (int)w.size(), s.data(), n, nullptr, nullptr);
    return s;
}
inline wstring wide(const J &j, const string &k, string fallback = "") {
    return ws(str(j, k, fallback));
}
inline bool existsFile(const wstring &s) {
    auto a = GetFileAttributesW(s.c_str());
    return a != INVALID_FILE_ATTRIBUTES && !(a & FILE_ATTRIBUTE_DIRECTORY);
}
inline int rgb(const J &j, const string &k, int d) {
    auto hex = str(j, k);
    if (hex.size() != 7 || hex[0] != '#' || hex.find_first_not_of("0123456789ABCDEFabcdef", 1) != string::npos)
        return d;
    return int(strtol(hex.c_str() + 1, nullptr, 16));
}
inline bool good(HRESULT hr) {
    return SUCCEEDED(hr);
}
inline void check(HRESULT hr, const char *msg) {
    if (FAILED(hr))
        throw std::runtime_error(string(msg) + " (" + to_string((long)hr) + ")");
}
inline fs::path local, folder;
inline HWND host = nullptr;
inline HINSTANCE instance;
inline J state, stats = J::object();
inline int revision = 0;
inline bool safe = false, ar = false, closing = false;
inline Context ctx;
inline Policy policy{};
inline string lastError;
inline const int TrayMsg = WM_APP + 3, CmdMsg = WM_APP + 4, ReloadMsg = WM_APP + 5, MediaMsg = WM_APP + 6;
inline const wchar_t *tr(const wchar_t *en, const wchar_t *arab) {
    return ar ? arab : en;
}
inline void logError(string error) {
    lastError = error;
    try {
        auto file = local / L"engine.log";
        std::error_code ec;
        if (fs::file_size(file, ec) > 512000 && !ec)
            fs::remove(file, ec);
        std::ofstream f(file, std::ios::app);
        f << time(nullptr) << "  " << error << "\n";
    } catch (...) {
    }
}
inline void launchUI(const wchar_t *page = L"") {
    auto launcher = folder / L"OuzenDesktop.exe";
    if ((INT_PTR)ShellExecuteW(nullptr, L"open", launcher.c_str(), page, folder.c_str(), SW_SHOWNORMAL) <= 32) {
        logError("Launcher unavailable");
        MessageBoxW(host,
                    tr(L"Repair Ouzen Desktop using the installer.", L"أعد تشغيل المثبّت لإصلاح ملفات البرنامج."),
                    L"Ouzen Desktop", MB_ICONERROR);
    }
}
inline void launch(const wstring &path) {
    auto s = utf(path);
    bool url = lower(s).starts_with("https://") || lower(s).starts_with("http://");
    if (!url && !s.starts_with("shell:AppsFolder\\") && !localPath(s))
        return;
    if ((intptr_t)ShellExecuteW(nullptr, L"open", path.c_str(), nullptr, nullptr, SW_SHOWNORMAL) <= 32)
        logError("Cannot open shortcut");
}
inline uint64_t ticks() {
    return GetTickCount64();
}
struct Display {
    string id;
    RECT bounds, work;
    int dpi;
    bool primary;
};
inline vector<Display> displays;
inline Display screen(const string &id) {
    for (auto &m : displays)
        if (m.id == id)
            return m;
    for (auto &m : displays)
        if (m.primary)
            return m;
    if (!displays.empty())
        return displays[0];
    return {"", {0, 0, 1280, 720}, {0, 0, 1280, 680}, 96, true};
}
inline void saveState();
inline void refresh(bool force = false);
inline void requestRefresh() {
    PostMessageW(host, ReloadMsg, 0, 0);
}
inline void updateTimers();
inline void shutdownApp();
} // namespace ouzen
