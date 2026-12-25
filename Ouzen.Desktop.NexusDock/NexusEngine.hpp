#pragma once
#include "../Ouzen.Desktop.Core/Common.hpp"
#include "NexusModel.hpp"
#include "NexusCommands.hpp"
#include "NexusModules.hpp"
#include "NexusPopups.hpp"
#include <windowsx.h>
#include <map>

namespace ouzen::nexus {

inline constexpr wchar_t DockClassName[] = L"OuzenNexusDock";
inline constexpr UINT_PTR AnimTimerId = 84;
inline constexpr UINT_PTR PollTimerId = 85;
inline constexpr int HotkeyBaseId = 0x4E58;
inline constexpr DWORD DwmBackdropAttr = 38;
inline constexpr DWORD DwmCornerPrefAttr = 33;
inline constexpr UINT AppBarCallbackMsg = WM_APP + 41;

inline ComPtr<ID2D1Factory> d2dFactory;
inline ComPtr<IDWriteFactory> dwFactory;
inline ComPtr<IWICImagingFactory> wicFactory;
inline bool hotkeyRegistered = false;
inline string registeredHotkeyStr;
inline std::map<string, string> alarmLastFired;
inline uint64_t lastAlarmMinute = UINT64_MAX;
inline uint64_t lastMetricSample = 0;
inline J appliedNexusSig;

inline void ensureGraphics() {
    if (!d2dFactory)
        D2D1CreateFactory(D2D1_FACTORY_TYPE_SINGLE_THREADED, d2dFactory.GetAddressOf());
    if (!dwFactory)
        DWriteCreateFactory(DWRITE_FACTORY_TYPE_SHARED, __uuidof(IDWriteFactory),
                            reinterpret_cast<IUnknown **>(dwFactory.GetAddressOf()));
    if (!wicFactory)
        CoCreateInstance(CLSID_WICImagingFactory, nullptr, CLSCTX_INPROC_SERVER, IID_PPV_ARGS(&wicFactory));
}

inline HICON loadIconFromFile(const wstring &path) {
    if (path.empty())
        return nullptr;
    wstring ext = ws(extension(utf(path)));
    if (ext == L".ico") {
        HICON ico = static_cast<HICON>(LoadImageW(nullptr, path.c_str(), IMAGE_ICON, 128, 128, LR_LOADFROMFILE));
        if (ico)
            return ico;
    }
    if ((ext == L".png" || ext == L".jpg" || ext == L".jpeg" || ext == L".bmp") && wicFactory) {
        ComPtr<IWICBitmapDecoder> dec;
        ComPtr<IWICBitmapFrameDecode> frame;
        ComPtr<IWICFormatConverter> conv;
        ComPtr<IWICBitmapScaler> scaler;
        if (SUCCEEDED(wicFactory->CreateDecoderFromFilename(path.c_str(), nullptr, GENERIC_READ,
                                                            WICDecodeMetadataCacheOnDemand, &dec)) &&
            SUCCEEDED(dec->GetFrame(0, &frame)) &&
            SUCCEEDED(wicFactory->CreateBitmapScaler(&scaler)) &&
            SUCCEEDED(scaler->Initialize(frame.Get(), 96, 96, WICBitmapInterpolationModeCubic)) &&
            SUCCEEDED(wicFactory->CreateFormatConverter(&conv)) &&
            SUCCEEDED(conv->Initialize(scaler.Get(), GUID_WICPixelFormat32bppPBGRA,
                                       WICBitmapDitherTypeNone, nullptr, 0.0, WICBitmapPaletteTypeCustom))) {
            UINT w = 96, h = 96;
            vector<BYTE> bgra(w * h * 4);
            if (SUCCEEDED(conv->CopyPixels(nullptr, w * 4, static_cast<UINT>(bgra.size()), bgra.data()))) {
                BITMAPV5HEADER bi{};
                bi.bV5Size = sizeof(bi);
                bi.bV5Width = static_cast<LONG>(w);
                bi.bV5Height = -static_cast<LONG>(h);
                bi.bV5Planes = 1;
                bi.bV5BitCount = 32;
                bi.bV5Compression = BI_BITFIELDS;
                bi.bV5RedMask = 0x00FF0000;
                bi.bV5GreenMask = 0x0000FF00;
                bi.bV5BlueMask = 0x000000FF;
                bi.bV5AlphaMask = 0xFF000000;
                void *bits = nullptr;
                HBITMAP colorBmp = CreateDIBSection(nullptr, reinterpret_cast<BITMAPINFO *>(&bi),
                                                    DIB_RGB_COLORS, &bits, nullptr, 0);
                HBITMAP maskBmp = CreateBitmap(w, h, 1, 1, nullptr);
                if (colorBmp && maskBmp && bits) {
                    memcpy(bits, bgra.data(), bgra.size());
                    ICONINFO ii{TRUE, 0, 0, maskBmp, colorBmp};
                    HICON hIcon = CreateIconIndirect(&ii);
                    DeleteObject(colorBmp);
                    DeleteObject(maskBmp);
                    return hIcon;
                }
                if (colorBmp) DeleteObject(colorBmp);
                if (maskBmp) DeleteObject(maskBmp);
            }
        }
    }
    return nullptr;
}

inline HICON extractShellIcon(const J &item) {
    string custom = jstr(item, "iconPath");
    if (!custom.empty()) {
        if (HICON h = loadIconFromFile(ws(custom)))
            return h;
    }
    string kind = jstr(item, "kind");
    string target = jstr(item, "target");
    if (kind == "app" && !target.empty()) {
        SHFILEINFOW sfi{};
        if (SHGetFileInfoW(ws(target).c_str(), 0, &sfi, sizeof(sfi), SHGFI_ICON | SHGFI_LARGEICON) && sfi.hIcon)
            return sfi.hIcon;
    }
    if (kind == "gridstack" || kind == "subdock") {
        SHSTOCKICONINFO si{sizeof(si)};
        if (SUCCEEDED(SHGetStockIconInfo(SIID_FOLDER, SHGSI_ICON | SHGSI_LARGEICON, &si)) && si.hIcon)
            return si.hIcon;
    }
    return nullptr;
}

inline vector<popups::RunningWin> enumerateRunningWindows() {
    vector<popups::RunningWin> result;
    HWND fg = GetForegroundWindow();
    struct Ctx {
        vector<popups::RunningWin> *list;
        HWND fg;
    } c{&result, fg};
    EnumWindows([](HWND h, LPARAM lp) -> BOOL {
        auto *ctxPtr = reinterpret_cast<Ctx *>(lp);
        if (!IsWindowVisible(h) || GetWindow(h, GW_OWNER) != nullptr)
            return TRUE;
        LONG_PTR ex = GetWindowLongPtrW(h, GWL_EXSTYLE);
        if (ex & WS_EX_TOOLWINDOW)
            return TRUE;
        wchar_t cls[64]{};
        GetClassNameW(h, cls, 64);
        if (!wcscmp(cls, L"Progman") || !wcscmp(cls, L"WorkerW") ||
            !wcscmp(cls, L"Shell_TrayWnd") || !wcscmp(cls, L"Shell_SecondaryTrayWnd") ||
            !wcscmp(cls, DockClassName) || !wcscmp(cls, L"OuzenPanel"))
            return TRUE;
        DWORD cloaked = 0;
        if (SUCCEEDED(DwmGetWindowAttribute(h, DWMWA_CLOAKED, &cloaked, sizeof(cloaked))) && cloaked)
            return TRUE;
        int len = GetWindowTextLengthW(h);
        if (len <= 0)
            return TRUE;
        DWORD pid = 0;
        GetWindowThreadProcessId(h, &pid);
        if (!pid || pid == GetCurrentProcessId())
            return TRUE;
        wchar_t title[256]{};
        GetWindowTextW(h, title, 256);
        wstring exePath;
        if (HANDLE p = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, FALSE, pid)) {
            wchar_t buf[MAX_PATH * 2]{};
            DWORD sz = MAX_PATH * 2;
            if (QueryFullProcessImageNameW(p, 0, buf, &sz))
                exePath.assign(buf, sz);
            CloseHandle(p);
        }
        if (exePath.empty())
            return TRUE;
        ctxPtr->list->push_back({h, pid, exePath, title, h == ctxPtr->fg, IsIconic(h) != FALSE});
        return TRUE;
    }, reinterpret_cast<LPARAM>(&c));
    return result;
}

inline wstring lowerW(wstring s) {
    for (auto &ch : s)
        ch = static_cast<wchar_t>(towlower(ch));
    return s;
}

struct Slot {
    J item;
    bool separator = false;
    bool dynamicRunning = false;
    bool runningSeparator = false;
    HICON icon = nullptr;
    vector<popups::RunningWin> windows;
    vector<BYTE> cachedBgra;
    int cachedBgraSz = 0;
    ComPtr<ID2D1Bitmap> cachedBitmap;
    float centerCoord = 0.0f;
    float slotSize = 48.0f;
    float hoverAmount = 0.0f;
    float launchProgress = 0.0f;
    uint64_t launchStarted = 0;
    RECT lastDrawRect{};

    Slot() = default;
    ~Slot() {
        if (icon)
            DestroyIcon(icon);
    }
    Slot(Slot &&o) noexcept
        : item(std::move(o.item)), separator(o.separator), dynamicRunning(o.dynamicRunning),
          runningSeparator(o.runningSeparator), icon(o.icon), windows(std::move(o.windows)),
          cachedBgra(std::move(o.cachedBgra)), cachedBgraSz(o.cachedBgraSz), cachedBitmap(std::move(o.cachedBitmap)),
          centerCoord(o.centerCoord), slotSize(o.slotSize), hoverAmount(o.hoverAmount),
          launchProgress(o.launchProgress), launchStarted(o.launchStarted), lastDrawRect(o.lastDrawRect) {
        o.icon = nullptr;
        o.cachedBgraSz = 0;
    }
    Slot &operator=(Slot &&o) noexcept {
        if (this != &o) {
            if (icon) DestroyIcon(icon);
            item = std::move(o.item);
            separator = o.separator;
            dynamicRunning = o.dynamicRunning;
            runningSeparator = o.runningSeparator;
            icon = o.icon;
            o.icon = nullptr;
            windows = std::move(o.windows);
            cachedBgra = std::move(o.cachedBgra);
            cachedBgraSz = o.cachedBgraSz;
            o.cachedBgraSz = 0;
            cachedBitmap = std::move(o.cachedBitmap);
            centerCoord = o.centerCoord;
            slotSize = o.slotSize;
            hoverAmount = o.hoverAmount;
            launchProgress = o.launchProgress;
            launchStarted = o.launchStarted;
            lastDrawRect = o.lastDrawRect;
        }
        return *this;
    }
    Slot(const Slot &) = delete;
    Slot &operator=(const Slot &) = delete;
};

struct DockSurface {
    J cfg;
    J modulesCfg;
    string id;
    HWND hwnd = nullptr;
    HDC memDc = nullptr;
    HBITMAP dib = nullptr;
    void *bits = nullptr;
    HGDIOBJ oldBmp = nullptr;
    ComPtr<ID2D1DCRenderTarget> rt;
    int bufW = 0, bufH = 0;
    int winX = 0, winY = 0, winW = 0, winH = 0;
    float scale = 1.0f;
    bool vertical = false;
    bool appBarRegistered = false;
    bool hiddenBySpaceMode = false;
    uint64_t leaveStarted = 0;
    int hoveredIndex = -1;
    bool pointerInside = false;
    float pointerAxis = 0.0f;
    float lastHoverSlot = -1.0f;
    float dockHoverAmount = 0.0f;
    uint64_t hoverPhaseStart = 0;
    vector<Slot> slots;
    uint64_t lastRunningPoll = 0;
    string lastRunningSig;
    int lastModuleMinute = -1;
    int lastModuleSecond = -1;
    RECT shelfRect{};

    ~DockSurface() {
        unregisterAppBar();
        freeBuffer();
        if (hwnd && IsWindow(hwnd))
            DestroyWindow(hwnd);
    }

    void freeBuffer() {
        for (auto &s : slots)
            s.cachedBitmap.Reset();
        rt.Reset();
        if (memDc) {
            if (oldBmp) SelectObject(memDc, oldBmp);
            oldBmp = nullptr;
            if (dib) DeleteObject(dib);
            dib = nullptr;
            DeleteDC(memDc);
            memDc = nullptr;
        }
        bits = nullptr;
        bufW = bufH = 0;
    }

    void ensureBuffer(int w, int h) {
        if (bufW == w && bufH == h && rt && memDc && dib)
            return;
        freeBuffer();
        ensureGraphics();
        BITMAPINFO bi{};
        bi.bmiHeader.biSize = sizeof(BITMAPINFOHEADER);
        bi.bmiHeader.biWidth = w;
        bi.bmiHeader.biHeight = -h;
        bi.bmiHeader.biPlanes = 1;
        bi.bmiHeader.biBitCount = 32;
        bi.bmiHeader.biCompression = BI_RGB;
        memDc = CreateCompatibleDC(nullptr);
        dib = CreateDIBSection(memDc, &bi, DIB_RGB_COLORS, &bits, nullptr, 0);
        if (!dib || !bits) {
            freeBuffer();
            return;
        }
        oldBmp = SelectObject(memDc, dib);
        auto props = D2D1::RenderTargetProperties(
            D2D1_RENDER_TARGET_TYPE_DEFAULT,
            D2D1::PixelFormat(DXGI_FORMAT_B8G8R8A8_UNORM, D2D1_ALPHA_MODE_PREMULTIPLIED), 96, 96);
        if (FAILED(d2dFactory->CreateDCRenderTarget(&props, &rt))) {
            props.type = D2D1_RENDER_TARGET_TYPE_SOFTWARE;
            d2dFactory->CreateDCRenderTarget(&props, &rt);
        }
        bufW = w;
        bufH = h;
    }

    int px(int v) const { return static_cast<int>(std::lround(v * scale)); }

    bool reducedMotion() const {
        BOOL sysAnim = TRUE;
        SystemParametersInfoW(SPI_GETCLIENTAREAANIMATION, 0, &sysAnim, 0);
        return !sysAnim || flag(state, "reduceMotion") || flag(state, "reduce") ||
               policy.low || ctx.battery || ctx.game || ctx.locked || ctx.full || safe;
    }

    void applyBackdropHint() {
        if (!hwnd)
            return;
        // Per-pixel alpha WS_EX_LAYERED windows conflict with DWMSBT_TRANSIENTWINDOW
        // on Windows 11 (can render opaque/black backdrop artifacts). Keep pure Direct2D
        // rounded corners and disable OS-level rounded corner clipping.
        int backdrop = 1; // DWMSBT_NONE
        DwmSetWindowAttribute(hwnd, DwmBackdropAttr, &backdrop, sizeof(backdrop));
        int cornerPref = 1; // DWMWCP_DONOTROUND
        DwmSetWindowAttribute(hwnd, DwmCornerPrefAttr, &cornerPref, sizeof(cornerPref));
    }

    bool hasLiveModules() const {
        for (const auto &s : slots) {
            if (jstr(s.item, "kind") == "module")
                return true;
        }
        return false;
    }

    void rebuildSlots(bool includeRunning = true) {
        slots.clear();
        const auto &items = get(cfg, "items");
        bool hasSettingsItem = hasControlSettingsItem(items);
        if (items.is_array()) {
            for (const auto &it : items) {
                Slot s;
                s.item = it;
                if (jstr(it, "kind") == "separator")
                    s.separator = true;
                else
                    s.icon = extractShellIcon(it);
                slots.push_back(std::move(s));
            }
        }
        if (jflag(cfg, "showControlIcon", true) && !hasSettingsItem) {
            Slot ctrl;
            ctrl.item = J{{"id", "__nexus_ctrl"}, {"kind", "command"}, {"label", ar ? "إعدادات نيكسوس" : "Nexus Settings"}, {"target", "nexus_settings"}};
            slots.push_back(std::move(ctrl));
        }
        if (includeRunning && jflag(cfg, "showRunningApps", true))
            mergeRunningApps();
    }

    static string runningSignature(const vector<popups::RunningWin> &running) {
        string sig;
        for (const auto &w : running) {
            sig += std::to_string(reinterpret_cast<uintptr_t>(w.hwnd));
            sig += '|';
            sig += utf(lowerW(w.exe));
            sig += w.active ? "|1;" : "|0;";
        }
        return sig;
    }

    bool mergeRunningApps(const vector<popups::RunningWin> *precomputed = nullptr) {
        if (!jflag(cfg, "showRunningApps", true)) {
            bool hadDynamic = !slots.empty() && (slots.back().dynamicRunning || slots.back().runningSeparator);
            while (!slots.empty() && (slots.back().dynamicRunning || slots.back().runningSeparator))
                slots.pop_back();
            for (auto &s : slots)
                s.windows.clear();
            lastRunningSig.clear();
            return hadDynamic;
        }
        vector<popups::RunningWin> owned;
        const auto &running = precomputed ? *precomputed : (owned = enumerateRunningWindows());
        string sig = runningSignature(running);
        if (sig == lastRunningSig && precomputed == nullptr)
            return false;
        // Erase previously appended dynamic running slots
        while (!slots.empty() && (slots.back().dynamicRunning || slots.back().runningSeparator))
            slots.pop_back();
        for (auto &s : slots)
            s.windows.clear();
        lastRunningSig = sig;
        bool separate = jflag(cfg, "separateRunningApps", true);
        bool group = jflag(cfg, "groupRunningWindows", true);
        vector<popups::RunningWin> unpinned;
        for (const auto &w : running) {
            wstring wexe = lowerW(w.exe);
            bool matched = false;
            for (auto &s : slots) {
                if (s.separator || jstr(s.item, "kind") != "app")
                    continue;
                wstring target = lowerW(ws(jstr(s.item, "target")));
                if (!target.empty() && (target == wexe || fs::path(target).filename() == fs::path(wexe).filename())) {
                    s.windows.push_back(w);
                    matched = true;
                    break;
                }
            }
            if (!matched)
                unpinned.push_back(w);
        }
        if (unpinned.empty())
            return true;
        if (separate && !slots.empty()) {
            Slot sep;
            sep.separator = true;
            sep.runningSeparator = true;
            slots.push_back(std::move(sep));
        }
        for (const auto &w : unpinned) {
            if (group) {
                auto it = std::find_if(slots.begin(), slots.end(), [&](const Slot &s) {
                    return s.dynamicRunning && lowerW(ws(jstr(s.item, "target"))) == lowerW(w.exe);
                });
                if (it != slots.end()) {
                    it->windows.push_back(w);
                    continue;
                }
            }
            Slot dyn;
            dyn.dynamicRunning = true;
            dyn.item = J{{"id", "run-" + std::to_string(reinterpret_cast<uintptr_t>(w.hwnd))},
                         {"kind", "app"},
                         {"label", utf(fs::path(w.exe).stem().wstring())},
                         {"target", utf(w.exe)}};
            dyn.icon = extractShellIcon(dyn.item);
            dyn.windows.push_back(w);
            slots.push_back(std::move(dyn));
            if (slots.size() >= 84)
                break;
        }
        return true;
    }

    void unregisterAppBar() {
        if (appBarRegistered && hwnd) {
            APPBARDATA abd{sizeof(abd)};
            abd.hWnd = hwnd;
            SHAppBarMessage(ABM_REMOVE, &abd);
        }
        appBarRegistered = false;
    }

    void computeGeometry() {
        Display disp = screen(jstr(cfg, "screen"));
        scale = std::max(0.75f, disp.dpi / 96.0f);
        string edge = jstr(cfg, "edge", "bottom");
        vertical = (edge == "left" || edge == "right");
        string align = jstr(cfg, "alignment", "center");
        int offset = px(jnum(cfg, "edgeOffset", 12, 0, 240));
        int iconSz = px(jnum(cfg, "iconSize", 52, 24, 128));
        int gap = px(jnum(cfg, "iconSpacing", 10, 2, 36));
        int maxScalePct = jnum(cfg, "magnifyScale", 155, 110, 220);
        int extraMag = px(jnum(cfg, "iconSize", 52, 24, 128) * (maxScalePct - 100) / 100);
        bool reflect = jflag(cfg, "reflections", true) && !vertical;
        int reflectH = reflect ? iconSz * jnum(cfg, "reflectionHeight", 42, 20, 65) / 100 : 0;
        int labelReserve = (jstr(cfg, "labelMode", "hover") == "hidden") ? px(8) : px(jnum(cfg, "fontSize", 12, 9, 18) + 18);

        int length = px(28);
        for (const auto &s : slots)
            length += s.separator ? px(14) : (iconSz + gap);
        length = std::max(length, px(120)) + extraMag;
        int shelfBreadth = iconSz + px(24) + reflectH;
        int totalBreadth = shelfBreadth + extraMag + labelReserve;

        RECT area = jflag(cfg, "respectTaskbar", true) ? disp.work : disp.bounds;
        int aw = area.right - area.left, ah = area.bottom - area.top;

        if (!vertical) {
            winW = std::min(aw, length);
            winH = std::min(ah, totalBreadth);
            if (align == "start") winX = area.left + offset;
            else if (align == "end") winX = area.right - winW - offset;
            else winX = area.left + (aw - winW) / 2;
            winY = edge == "top" ? area.top + offset : area.bottom - winH - offset;
        } else {
            winH = std::min(ah, length);
            winW = std::min(aw, totalBreadth);
            if (align == "start") winY = area.top + offset;
            else if (align == "end") winY = area.bottom - winH - offset;
            else winY = area.top + (ah - winH) / 2;
            winX = edge == "left" ? area.left + offset : area.right - winW - offset;
        }

        // Reserve space through Windows AppBar when explicitly requested
        string spaceMode = jstr(cfg, "spaceMode", "overlay");
        if (spaceMode == "reserveSpace" && hwnd && !hiddenBySpaceMode) {
            APPBARDATA abd{sizeof(abd)};
            abd.hWnd = hwnd;
            abd.uCallbackMessage = AppBarCallbackMsg;
            if (!appBarRegistered) {
                SHAppBarMessage(ABM_NEW, &abd);
                appBarRegistered = true;
            }
            abd.uEdge = edge == "top" ? ABE_TOP : edge == "left" ? ABE_LEFT : edge == "right" ? ABE_RIGHT : ABE_BOTTOM;
            abd.rc = {winX, winY, winX + winW, winY + winH};
            SHAppBarMessage(ABM_QUERYPOS, &abd);
            if (abd.uEdge == ABE_BOTTOM) abd.rc.top = abd.rc.bottom - shelfBreadth;
            else if (abd.uEdge == ABE_TOP) abd.rc.bottom = abd.rc.top + shelfBreadth;
            else if (abd.uEdge == ABE_LEFT) abd.rc.right = abd.rc.left + shelfBreadth;
            else abd.rc.left = abd.rc.right - shelfBreadth;
            SHAppBarMessage(ABM_SETPOS, &abd);
            winX = edge == "right" ? abd.rc.right - winW : abd.rc.left;
            winY = edge == "bottom" ? abd.rc.bottom - winH : abd.rc.top;
        } else if (appBarRegistered) {
            unregisterAppBar();
        }

        if (hwnd) {
            string z = jstr(cfg, "zOrder", "alwaysOnTop");
            HWND zAfter = z == "alwaysOnTop" ? HWND_TOPMOST : z == "desktopOnly" ? HWND_BOTTOM : HWND_TOP;
            SetWindowPos(hwnd, zAfter, winX, winY, winW, winH, SWP_NOACTIVATE);
        }
    }

    // Draw cached icon and vertically flipped reflection with linear alpha fade directly onto D2D.
    void drawIconWithReflection(ID2D1DCRenderTarget *target, Slot &slot, float x, float y, float sz,
                                bool drawReflect, float reflectAlpha, float reflectH, float floorY,
                                float rotDeg, bool verticalDock) {
        if (!slot.icon || sz < 4.0f)
            return;
        int cacheDim = std::clamp(px(std::max(jnum(cfg, "iconSize", 52, 24, 128) * 2, 96)), 64, 192);
        if (slot.cachedBgra.empty() || slot.cachedBgraSz != cacheDim) {
            BITMAPINFO bi{};
            bi.bmiHeader.biSize = sizeof(BITMAPINFOHEADER);
            bi.bmiHeader.biWidth = cacheDim;
            bi.bmiHeader.biHeight = -cacheDim;
            bi.bmiHeader.biPlanes = 1;
            bi.bmiHeader.biBitCount = 32;
            void *iconBits = nullptr;
            HDC tmpDc = CreateCompatibleDC(nullptr);
            HBITMAP tmpBmp = CreateDIBSection(tmpDc, &bi, DIB_RGB_COLORS, &iconBits, nullptr, 0);
            if (!tmpBmp || !iconBits) {
                if (tmpBmp) DeleteObject(tmpBmp);
                DeleteDC(tmpDc);
                return;
            }
            memset(iconBits, 0, static_cast<size_t>(cacheDim) * cacheDim * 4);
            HGDIOBJ prev = SelectObject(tmpDc, tmpBmp);
            DrawIconEx(tmpDc, 0, 0, slot.icon, cacheDim, cacheDim, 0, nullptr, DI_NORMAL);
            SelectObject(tmpDc, prev);
            DeleteDC(tmpDc);

            BYTE *pxBytes = static_cast<BYTE *>(iconBits);
            bool anyAlpha = false;
            size_t totalBytes = static_cast<size_t>(cacheDim) * cacheDim * 4;
            for (size_t i = 3; i < totalBytes; i += 4)
                if (pxBytes[i] != 0) { anyAlpha = true; break; }
            if (!anyAlpha) {
                for (size_t i = 0; i < totalBytes; i += 4)
                    if (pxBytes[i] | pxBytes[i + 1] | pxBytes[i + 2]) pxBytes[i + 3] = 255;
            }
            slot.cachedBgra.assign(pxBytes, pxBytes + totalBytes);
            slot.cachedBgraSz = cacheDim;
            slot.cachedBitmap.Reset();
            DeleteObject(tmpBmp);
        }

        D2D1_BITMAP_PROPERTIES bprops = D2D1::BitmapProperties(
            D2D1::PixelFormat(DXGI_FORMAT_B8G8R8A8_UNORM, D2D1_ALPHA_MODE_PREMULTIPLIED));
        if (!slot.cachedBitmap) {
            if (FAILED(target->CreateBitmap(D2D1::SizeU(slot.cachedBgraSz, slot.cachedBgraSz),
                                            slot.cachedBgra.data(), slot.cachedBgraSz * 4, &bprops, &slot.cachedBitmap)))
                return;
        }
        D2D1_MATRIX_3X2_F saved;
        target->GetTransform(&saved);
        if (std::fabs(rotDeg) > 0.1f) {
            target->SetTransform(D2D1::Matrix3x2F::Rotation(rotDeg, D2D1::Point2F(x + sz * 0.5f, y + sz * 0.5f)) * saved);
        }
        target->DrawBitmap(slot.cachedBitmap.Get(), D2D1::RectF(x, y, x + sz, y + sz), 1.0f, D2D1_BITMAP_INTERPOLATION_MODE_LINEAR);
        target->SetTransform(saved);

        if (drawReflect && !verticalDock && reflectH > 3.0f) {
            int dim = slot.cachedBgraSz;
            int rRows = std::min(dim, std::max(2, static_cast<int>(std::lround(reflectH))));
            vector<BYTE> refl(static_cast<size_t>(dim) * rRows * 4);
            for (int ry = 0; ry < rRows; ++ry) {
                int srcY = dim - 1 - (ry * dim / std::max(1, rRows * 2));
                srcY = std::clamp(srcY, 0, dim - 1);
                float fade = (1.0f - static_cast<float>(ry) / rRows) * reflectAlpha;
                const BYTE *src = slot.cachedBgra.data() + static_cast<size_t>(srcY) * dim * 4;
                BYTE *dst = refl.data() + static_cast<size_t>(ry) * dim * 4;
                for (int rx = 0; rx < dim; ++rx) {
                    dst[rx * 4 + 0] = static_cast<BYTE>(src[rx * 4 + 0] * fade);
                    dst[rx * 4 + 1] = static_cast<BYTE>(src[rx * 4 + 1] * fade);
                    dst[rx * 4 + 2] = static_cast<BYTE>(src[rx * 4 + 2] * fade);
                    dst[rx * 4 + 3] = static_cast<BYTE>(src[rx * 4 + 3] * fade);
                }
            }
            ComPtr<ID2D1Bitmap> reflBmp;
            if (SUCCEEDED(target->CreateBitmap(D2D1::SizeU(dim, rRows), refl.data(), dim * 4, &bprops, &reflBmp))) {
                target->DrawBitmap(reflBmp.Get(), D2D1::RectF(x, floorY + 2.0f, x + sz, floorY + 2.0f + reflectH),
                                   1.0f, D2D1_BITMAP_INTERPOLATION_MODE_LINEAR);
            }
        }
    }

    void drawGlyphIcon(ID2D1DCRenderTarget *target, const string &kind, const string &targetId,
                       float x, float y, float sz, int accent, int fg) {
        ComPtr<ID2D1SolidColorBrush> tileBg, inkBrush;
        target->CreateSolidColorBrush(modules::d2c(0x1E232B, 0.90f), &tileBg);
        target->CreateSolidColorBrush(modules::d2c(accent), &inkBrush);
        auto rr = D2D1::RoundedRect(D2D1::RectF(x + 2, y + 2, x + sz - 2, y + sz - 2), sz * 0.24f, sz * 0.24f);
        target->FillRoundedRectangle(rr, tileBg.Get());
        ComPtr<ID2D1SolidColorBrush> edgeBrush;
        target->CreateSolidColorBrush(modules::d2c(accent, 0.45f), &edgeBrush);
        target->DrawRoundedRectangle(rr, edgeBrush.Get(), 1.2f);
        wstring g = L"\uE713";
        if (kind == "url") g = L"\uE774";
        else if (kind == "gridstack") g = L"\uE8B7";
        else if (kind == "subdock") g = L"\uE81E";
        else if (kind == "launchpad") g = L"\uE768";
        else if (targetId == "lock") g = L"\uE72E";
        else if (targetId == "sleep") g = L"\uE708";
        else if (targetId == "empty_recycle") g = L"\uE74D";
        else if (targetId == "monitor_off") g = L"\uE7F4";
        else if (targetId == "show_desktop") g = L"\uE7F3";
        else if (targetId == "task_manager") g = L"\uE9D9";
        else if (targetId == "explorer") g = L"\uE8B7";
        else if (targetId == "screenshot") g = L"\uE722";
        else if (targetId == "vol_mute" || targetId == "vol_up" || targetId == "vol_down") g = L"\uE767";
        else if (targetId == "media_play" || targetId == "media_next" || targetId == "media_prev") g = L"\uE768";
        else if (targetId == "nexus_settings") g = L"\uE952";
        else if (targetId == "open_ouzen") g = L"\uE80F";
        modules::drawCenteredText(target, dwFactory.Get(), g, x, y, sz, sz, sz * 0.44f, fg, false, L"Segoe MDL2 Assets");
    }

    float computeHoverSlot(float axisPos) const {
        float bestSlot = -1.0f;
        float bestDist = 1e9f;
        int prevVis = -1;
        float prevCenter = 0.0f;
        int vis = 0;
        for (const auto &s : slots) {
            if (s.separator) continue;
            float c = s.centerCoord;
            float d = std::fabs(axisPos - c);
            if (prevVis >= 0 && axisPos >= prevCenter && axisPos <= c && (c - prevCenter) > 1.0f) {
                return prevVis + (axisPos - prevCenter) / (c - prevCenter);
            }
            if (d < bestDist) {
                bestDist = d;
                bestSlot = static_cast<float>(vis);
            }
            prevVis = vis;
            prevCenter = c;
            ++vis;
        }
        return bestSlot;
    }

    void paint() {
        if (!hwnd || winW <= 0 || winH <= 0 || hiddenBySpaceMode)
            return;
        ensureBuffer(winW, winH);
        if (!rt || !memDc)
            return;

        auto bgHex = jstr(cfg, "backgroundColor", "#101722");
        auto acHex = jstr(cfg, "accentColor", "#5CC8FF");
        auto fgHex = jstr(cfg, "textColor", "#F2F6FC");
        int bgCol = modules::parseHex(bgHex, 0x101722);
        int acCol = modules::parseHex(acHex, 0x5CC8FF);
        int fgCol = modules::parseHex(fgHex, 0xF2F6FC);
        float bgOpacity = jnum(cfg, "opacity", 82, 15, 100) / 100.0f;
        float cornerR = static_cast<float>(px(jnum(cfg, "cornerRadius", 22, 0, 48)));
        string bgStyle = jstr(cfg, "backgroundStyle", "glass3d");
        string edge = jstr(cfg, "edge", "bottom");
        int iconSz = px(jnum(cfg, "iconSize", 52, 24, 128));
        int gap = px(jnum(cfg, "iconSpacing", 10, 2, 36));
        bool doReflect = jflag(cfg, "reflections", true) && !vertical;
        float reflectAlpha = jnum(cfg, "reflectionOpacity", 38, 10, 80) / 100.0f;
        float reflectH = doReflect ? iconSz * (jnum(cfg, "reflectionHeight", 42, 20, 65) / 100.0f) : 0.0f;
        string hoverEff = reducedMotion() ? "none" : jstr(cfg, "hoverEffect", "magnify");
        float maxScale = jnum(cfg, "magnifyScale", 155, 110, 220) / 100.0f;
        int magRange = jnum(cfg, "magnifyRange", 3, 1, 5);
        string launchEff = reducedMotion() ? "none" : jstr(cfg, "launchEffect", "bounce");
        string indStyle = jstr(cfg, "runningIndicatorStyle", "neonBar");
        string labelMode = jstr(cfg, "labelMode", "hover");
        string labelPos = jstr(cfg, "labelPosition", "above");
        float fontSz = static_cast<float>(px(jnum(cfg, "fontSize", 12, 9, 18)));
        uint64_t now = ticks();
        float phaseSec = hoverPhaseStart ? (now - hoverPhaseStart) / 1000.0f : 0.0f;

        // Smoothly ease dock hover intensity in and out (no instant snap on leave).
        float targetDockHover = (pointerInside && hoverEff != "none") ? 1.0f : 0.0f;
        if (reducedMotion()) {
            dockHoverAmount = targetDockHover;
        } else {
            dockHoverAmount += (targetDockHover - dockHoverAmount) * (pointerInside ? 0.34f : 0.24f);
            if (!pointerInside && dockHoverAmount < 0.008f) dockHoverAmount = 0.0f;
            if (pointerInside && dockHoverAmount > 0.992f) dockHoverAmount = 1.0f;
        }
        // Pre-compute slot poses and dynamic expanded lengths so magnified icons push neighbors apart cleanly.
        vector<IconPose> poses(slots.size());
        vector<float> slotAxes(slots.size(), 0.0f);
        float sepLen = static_cast<float>(px(14));
        float contentLen = static_cast<float>(px(24));
        int visIdx = 0;
        for (size_t i = 0; i < slots.size(); ++i) {
            auto &s = slots[i];
            if (s.separator) {
                slotAxes[i] = sepLen;
                contentLen += sepLen;
                continue;
            }
            float dist = lastHoverSlot >= 0.0f ? (static_cast<float>(visIdx) - lastHoverSlot) : 99.0f;
            s.hoverAmount += (targetDockHover - s.hoverAmount) * (reducedMotion() ? 1.0f : (pointerInside ? 0.35f : 0.25f));
            if (!pointerInside && s.hoverAmount < 0.008f) s.hoverAmount = 0.0f;
            IconPose pose = hoverTransform(hoverEff, dockHoverAmount, phaseSec, dist, magRange, maxScale);
            if (s.launchStarted) {
                float lp = (now - s.launchStarted) / 480.0f;
                if (lp >= 1.0f) {
                    s.launchStarted = 0;
                    s.launchProgress = 0.0f;
                } else {
                    s.launchProgress = lp;
                    auto lpose = launchTransform(launchEff, lp);
                    pose.scaleX *= lpose.scaleX;
                    pose.scaleY *= lpose.scaleY;
                    pose.offsetY += lpose.offsetY;
                    pose.rotationDeg += lpose.rotationDeg;
                    pose.glowAlpha = std::max(pose.glowAlpha, lpose.glowAlpha);
                }
            }
            poses[i] = pose;
            float drawAxis = vertical ? (iconSz * pose.scaleY) : (iconSz * pose.scaleX);
            slotAxes[i] = std::max(static_cast<float>(iconSz), drawAxis) + gap;
            contentLen += slotAxes[i];
            ++visIdx;
        }
        float maxSpan = static_cast<float>(vertical ? winH - px(8) : winW - px(8));
        float fitRatio = (contentLen > maxSpan && contentLen > 1.0f) ? (maxSpan / contentLen) : 1.0f;
        contentLen = std::min(contentLen, maxSpan);
        float shelfThick = static_cast<float>(iconSz + px(22) + static_cast<int>(reflectH));
        float padMargin = static_cast<float>(px(6));

        D2D1_RECT_F plate{};
        if (!vertical) {
            float sx = (winW - contentLen) * 0.5f;
            float sy = edge == "top" ? padMargin : (winH - shelfThick - padMargin);
            plate = D2D1::RectF(sx, sy, sx + contentLen, sy + shelfThick);
        } else {
            float sy = (winH - contentLen) * 0.5f;
            float sx = edge == "left" ? padMargin : (winW - shelfThick - padMargin);
            plate = D2D1::RectF(sx, sy, sx + shelfThick, sy + contentLen);
        }
        shelfRect = {static_cast<LONG>(plate.left), static_cast<LONG>(plate.top),
                     static_cast<LONG>(plate.right), static_cast<LONG>(plate.bottom)};

        RECT bindRect{0, 0, winW, winH};
        if (FAILED(rt->BindDC(memDc, &bindRect))) {
            rt.Reset();
            return;
        }
        rt->BeginDraw();
        rt->Clear(D2D1::ColorF(0, 0, 0, 0));

        // Draw Dock Background Plate
        if (bgStyle != "transparent") {
            auto rr = D2D1::RoundedRect(plate, cornerR, cornerR);
            ComPtr<ID2D1SolidColorBrush> fillBrush, borderBrush, sheenBrush;
            rt->CreateSolidColorBrush(modules::d2c(bgCol, bgOpacity), &fillBrush);
            rt->CreateSolidColorBrush(
                modules::d2c(bgStyle == "neonEdge" ? acCol : fgCol, bgStyle == "neonEdge" ? 0.72f : 0.24f),
                &borderBrush);
            if (bgStyle == "pill") {
                float pr = std::min(plate.right - plate.left, plate.bottom - plate.top) * 0.5f;
                rr = D2D1::RoundedRect(plate, pr, pr);
            } else if (bgStyle == "flat") {
                rr = D2D1::RoundedRect(plate, cornerR * 0.5f, cornerR * 0.5f);
            }
            if (bgStyle == "glass3d" || bgStyle == "shelf") {
                D2D1_GRADIENT_STOP stops[] = {
                    {0.0f, modules::d2c(0xFFFFFF, bgOpacity * 0.22f)},
                    {0.42f, modules::d2c(bgCol, bgOpacity * 0.92f)},
                    {1.0f, modules::d2c(0x05080F, std::min(1.0f, bgOpacity + 0.08f))},
                };
                ComPtr<ID2D1GradientStopCollection> coll;
                ComPtr<ID2D1LinearGradientBrush> grad;
                if (SUCCEEDED(rt->CreateGradientStopCollection(stops, 3, &coll)) &&
                    SUCCEEDED(rt->CreateLinearGradientBrush(
                        D2D1::LinearGradientBrushProperties(D2D1::Point2F(plate.left, plate.top), D2D1::Point2F(plate.left, plate.bottom)),
                        coll.Get(), &grad))) {
                    rt->FillRoundedRectangle(rr, grad.Get());
                } else {
                    rt->FillRoundedRectangle(rr, fillBrush.Get());
                }
                if (bgStyle == "shelf" && !vertical) {
                    ComPtr<ID2D1SolidColorBrush> lip;
                    rt->CreateSolidColorBrush(modules::d2c(acCol, 0.35f), &lip);
                    rt->DrawLine(D2D1::Point2F(plate.left + cornerR * 0.5f, plate.bottom - 2.0f),
                                 D2D1::Point2F(plate.right - cornerR * 0.5f, plate.bottom - 2.0f), lip.Get(), 2.5f);
                }
            } else {
                rt->FillRoundedRectangle(rr, fillBrush.Get());
            }
            rt->DrawRoundedRectangle(rr, borderBrush.Get(), bgStyle == "neonEdge" ? 1.8f : 1.0f);
            if (bgStyle == "glass3d") {
                rt->CreateSolidColorBrush(modules::d2c(0xFFFFFF, 0.24f), &sheenBrush);
                rt->DrawLine(D2D1::Point2F(plate.left + cornerR, plate.top + 1.5f),
                             D2D1::Point2F(plate.right - cornerR, plate.top + 1.5f), sheenBrush.Get(), 1.0f);
            }
        }

        // Draw Slots advancing cursor by expanded slotAxes[i] so icons never overlap
        float cursor = (vertical ? plate.top : plate.left) + static_cast<float>(px(12)) * fitRatio;
        for (size_t i = 0; i < slots.size(); ++i) {
            auto &s = slots[i];
            float slotStep = slotAxes[i] * fitRatio;
            if (s.separator) {
                ComPtr<ID2D1SolidColorBrush> sepBrush;
                rt->CreateSolidColorBrush(modules::d2c(s.runningSeparator ? acCol : fgCol, s.runningSeparator ? 0.55f : 0.26f), &sepBrush);
                float mid = cursor + slotStep * 0.5f;
                if (!vertical)
                    rt->DrawLine(D2D1::Point2F(mid, plate.top + px(12)), D2D1::Point2F(mid, plate.bottom - px(12) - reflectH), sepBrush.Get(), 1.5f);
                else
                    rt->DrawLine(D2D1::Point2F(plate.left + px(12), mid), D2D1::Point2F(plate.right - px(12), mid), sepBrush.Get(), 1.5f);
                s.lastDrawRect = {static_cast<LONG>(cursor), static_cast<LONG>(plate.top),
                                  static_cast<LONG>(cursor + slotStep), static_cast<LONG>(plate.bottom)};
                cursor += slotStep;
                continue;
            }
            const IconPose &pose = poses[i];
            float drawW = iconSz * pose.scaleX * fitRatio;
            float drawH = iconSz * pose.scaleY * fitRatio;
            float centerAxis = cursor + slotStep * 0.5f;
            float centerX = vertical ? (plate.left + plate.right) * 0.5f : centerAxis;
            float floorY = vertical ? 0.0f : (plate.bottom - px(10) - reflectH);
            float drawX = vertical ? (centerX - drawW * 0.5f) : (centerX - drawW * 0.5f);
            float drawY = vertical
                              ? (centerAxis - drawH * 0.5f)
                              : (edge == "top" ? (plate.top + px(10) - pose.offsetY) : (floorY - drawH + pose.offsetY));
            s.centerCoord = centerAxis;
            s.slotSize = slotStep;
            s.lastDrawRect = {static_cast<LONG>(drawX), static_cast<LONG>(drawY),
                              static_cast<LONG>(drawX + drawW), static_cast<LONG>(drawY + drawH)};

            if (pose.glowAlpha > 0.02f) {
                ComPtr<ID2D1SolidColorBrush> glowBrush;
                rt->CreateSolidColorBrush(modules::d2c(acCol, std::min(0.45f, pose.glowAlpha * 0.45f)), &glowBrush);
                rt->FillRoundedRectangle(D2D1::RoundedRect(D2D1::RectF(drawX - 4, drawY - 4, drawX + drawW + 4, drawY + drawH + 4), 14, 14), glowBrush.Get());
            }

            string kind = jstr(s.item, "kind");
            string targetId = jstr(s.item, "target");
            if (kind == "module") {
                modules::draw(rt.Get(), dwFactory.Get(), targetId, modulesCfg, drawX, drawY, std::min(drawW, drawH), acCol, fgCol, ar);
            } else if (s.icon) {
                drawIconWithReflection(rt.Get(), s, drawX, drawY, std::min(drawW, drawH), doReflect, reflectAlpha, reflectH, floorY, pose.rotationDeg, vertical);
            } else {
                drawGlyphIcon(rt.Get(), kind, targetId, drawX, drawY, std::min(drawW, drawH), acCol, fgCol);
            }

            // Running indicator
            if (!s.windows.empty() && indStyle != "none") {
                bool anyActive = std::any_of(s.windows.begin(), s.windows.end(), [](const auto &w) { return w.active; });
                ComPtr<ID2D1SolidColorBrush> indBrush;
                rt->CreateSolidColorBrush(modules::d2c(anyActive ? acCol : fgCol, anyActive ? 1.0f : 0.72f), &indBrush);
                if (indStyle == "glowDot") {
                    float ix = vertical ? (plate.right - px(5)) : centerX;
                    float iy = vertical ? centerAxis : (floorY + px(5));
                    rt->FillEllipse(D2D1::Ellipse(D2D1::Point2F(ix, iy), px(3), px(3)), indBrush.Get());
                } else if (indStyle == "neonBar") {
                    float len = anyActive ? px(16) : px(8);
                    float ix = vertical ? (plate.right - px(5)) : centerX;
                    float iy = vertical ? centerAxis : (floorY + px(5));
                    auto bar = vertical
                                   ? D2D1::RoundedRect(D2D1::RectF(ix - 2, iy - len * 0.5f, ix + 2, iy + len * 0.5f), 2, 2)
                                   : D2D1::RoundedRect(D2D1::RectF(ix - len * 0.5f, iy - 2, ix + len * 0.5f, iy + 2), 2, 2);
                    rt->FillRoundedRectangle(bar, indBrush.Get());
                } else if (indStyle == "ring") {
                    rt->DrawRoundedRectangle(D2D1::RoundedRect(D2D1::RectF(drawX - 2, drawY - 2, drawX + drawW + 2, drawY + drawH + 2), 10, 10),
                                             indBrush.Get(), anyActive ? 2.0f : 1.2f);
                }
                if (s.windows.size() > 1) {
                    ComPtr<ID2D1SolidColorBrush> badgeBg;
                    rt->CreateSolidColorBrush(modules::d2c(acCol), &badgeBg);
                    float bx = drawX + drawW - px(7), by = drawY + px(7);
                    rt->FillEllipse(D2D1::Ellipse(D2D1::Point2F(bx, by), px(7), px(7)), badgeBg.Get());
                    int ink = ((acCol >> 16 & 255) * 3 + (acCol >> 8 & 255) * 6 + (acCol & 255)) > 1450 ? 0x101214 : 0xFFFFFF;
                    modules::drawCenteredText(rt.Get(), dwFactory.Get(), std::to_wstring(std::min<size_t>(9, s.windows.size())),
                                              bx - px(7), by - px(7), px(14), px(14), px(9), ink, true);
                }
            }

            // Label rendering (hover or always)
            bool showLabel = (labelMode == "always") || (labelMode == "hover" && static_cast<int>(i) == hoveredIndex && pointerInside);
            if (showLabel && !vertical) {
                wstring lbl = ws(jstr(s.item, "label"));
                if (lbl.empty() && kind == "command")
                    lbl = commandLabel(targetId);
                if (!lbl.empty()) {
                    float lw = std::max(static_cast<float>(px(52)), std::min(static_cast<float>(px(150)), lbl.size() * fontSz * 0.65f + px(18)));
                    float lh = fontSz + px(10);
                    float lx = std::clamp(centerX - lw * 0.5f, 2.0f, winW - lw - 2.0f);
                    float ly = labelPos == "below" ? std::min(winH - lh - 1.0f, plate.bottom + 2.0f)
                                                   : std::max(1.0f, drawY - lh - px(6));
                    ComPtr<ID2D1SolidColorBrush> lblBg, lblEdge;
                    rt->CreateSolidColorBrush(modules::d2c(bgCol, 0.94f), &lblBg);
                    rt->CreateSolidColorBrush(modules::d2c(acCol, 0.55f), &lblEdge);
                    auto lrr = D2D1::RoundedRect(D2D1::RectF(lx, ly, lx + lw, ly + lh), lh * 0.45f, lh * 0.45f);
                    rt->FillRoundedRectangle(lrr, lblBg.Get());
                    rt->DrawRoundedRectangle(lrr, lblEdge.Get(), 1.0f);
                    modules::drawCenteredText(rt.Get(), dwFactory.Get(), lbl, lx + px(4), ly, lw - px(8), lh, fontSz, fgCol, true);
                }
            }

            cursor += slotStep;
        }

        HRESULT hr = rt->EndDraw();
        if (FAILED(hr)) {
            for (auto &s : slots)
                s.cachedBitmap.Reset();
            rt.Reset();
            return;
        }
        POINT dst{winX, winY}, src{0, 0};
        SIZE sz{winW, winH};
        BLENDFUNCTION bf{AC_SRC_OVER, 0, 255, AC_SRC_ALPHA};
        UpdateLayeredWindow(hwnd, nullptr, &dst, &sz, memDc, &src, 0, &bf, ULW_ALPHA);
    }

    int hitSlot(int x, int y) const {
        for (size_t i = 0; i < slots.size(); ++i) {
            if (slots[i].separator)
                continue;
            const auto &r = slots[i].lastDrawRect;
            if (x >= r.left - px(4) && x <= r.right + px(4) && y >= r.top - px(4) && y <= r.bottom + px(4))
                return static_cast<int>(i);
        }
        return -1;
    }

    bool animating() const {
        string hoverEff = reducedMotion() ? "none" : jstr(cfg, "hoverEffect", "magnify");
        if (hoverEff != "none") {
            if (pointerInside && (dockHoverAmount < 0.992f || hoverEff == "bounce" || hoverEff == "swing" || hoverEff == "rock" || hoverEff == "fluidWave"))
                return true;
            if (!pointerInside && dockHoverAmount > 0.008f)
                return true;
        }
        for (const auto &s : slots) {
            if (s.launchStarted != 0)
                return true;
            if (s.hoverAmount > 0.01f && !pointerInside)
                return true;
        }
        return false;
    }

    void checkSpaceMode() {
        string mode = jstr(cfg, "spaceMode", "overlay");
        bool wantHide = false;
        if (mode == "autoHide" || mode == "dodgeWindows") {
            POINT pt{};
            GetCursorPos(&pt);
            RECT r{winX - px(8), winY - px(8), winX + winW + px(8), winY + winH + px(8)};
            Display disp = screen(jstr(cfg, "screen"));
            const RECT &ref = jflag(cfg, "respectTaskbar", true) ? disp.work : disp.bounds;
            string edge = jstr(cfg, "edge", "bottom");
            bool atEdge = (edge == "bottom" && (pt.y >= ref.bottom - 6 || pt.y >= disp.bounds.bottom - 6)) ||
                          (edge == "top" && (pt.y <= ref.top + 6 || pt.y <= disp.bounds.top + 6)) ||
                          (edge == "left" && (pt.x <= ref.left + 6 || pt.x <= disp.bounds.left + 6)) ||
                          (edge == "right" && (pt.x >= ref.right - 6 || pt.x >= disp.bounds.right - 6));
            bool reveal = PtInRect(&r, pt) || (jflag(cfg, "edgeBumpReveal", true) && atEdge);
            if (mode == "autoHide") {
                if (reveal) {
                    leaveStarted = 0;
                    wantHide = false;
                } else {
                    if (!leaveStarted) leaveStarted = ticks();
                    uint64_t delay = static_cast<uint64_t>(jnum(cfg, "autoHideDelayMs", 650, 100, 3000));
                    wantHide = (ticks() - leaveStarted) >= delay;
                }
            } else {
                HWND fg = GetForegroundWindow();
                if (!reveal && fg && fg != hwnd && fg != GetShellWindow()) {
                    RECT fgRect{}, myRect{winX, winY, winX + winW, winY + winH}, inter{};
                    if (GetWindowRect(fg, &fgRect) && IntersectRect(&inter, &fgRect, &myRect))
                        wantHide = true;
                }
            }
        }
        if (wantHide != hiddenBySpaceMode) {
            hiddenBySpaceMode = wantHide;
            if (hwnd)
                ShowWindow(hwnd, hiddenBySpaceMode ? SW_HIDE : SW_SHOWNOACTIVATE);
            if (!hiddenBySpaceMode)
                paint();
        }
    }
};

// Note: Avoid heap leak in rt->BindDC by binding a stack RECT cleanly. Let's override safely via free helper below.
inline vector<std::unique_ptr<DockSurface>> docks;
inline bool classRegistered = false;

inline void showContextMenu(DockSurface &d, int slotIndex, POINT pt) {
    HMENU menu = CreatePopupMenu();
    if (!menu)
        return;
    if (slotIndex >= 0 && static_cast<size_t>(slotIndex) < d.slots.size()) {
        const auto &s = d.slots[static_cast<size_t>(slotIndex)];
        AppendMenuW(menu, MF_STRING, 1, tr(L"Open", L"فتح"));
        if (s.dynamicRunning)
            AppendMenuW(menu, MF_STRING, 2, tr(L"Pin to Nexus Dock", L"تثبيت في نيكسوس دوك"));
        else if (!jflag(d.cfg, "lockIcons", false))
            AppendMenuW(menu, MF_STRING, 3, tr(L"Remove from Dock", L"إزالة من الشريط"));
        AppendMenuW(menu, MF_SEPARATOR, 0, nullptr);
    }
    AppendMenuW(menu, MF_STRING | (jflag(d.cfg, "reflections", true) ? MF_CHECKED : 0), 10, tr(L"Live icon reflections", L"انعكاسات الأيقونات الحية"));
    AppendMenuW(menu, MF_STRING | (jflag(d.cfg, "lockIcons", false) ? MF_CHECKED : 0), 11, tr(L"Lock dock icons", L"قفل أيقونات الشريط"));
    AppendMenuW(menu, MF_SEPARATOR, 0, nullptr);
    AppendMenuW(menu, MF_STRING, 20, tr(L"Nexus Dock Preferences…", L"إعدادات نيكسوس دوك…"));
    SetForegroundWindow(d.hwnd);
    int cmd = TrackPopupMenu(menu, TPM_RETURNCMD | TPM_RIGHTBUTTON | (ar ? TPM_LAYOUTRTL : 0), pt.x, pt.y, 0, d.hwnd, nullptr);
    DestroyMenu(menu);
    PostMessageW(d.hwnd, WM_NULL, 0, 0);
    if (cmd == 1 && slotIndex >= 0 && static_cast<size_t>(slotIndex) < d.slots.size()) {
        const auto &s = d.slots[static_cast<size_t>(slotIndex)];
        if (!s.windows.empty()) popups::showRunningList(d.hwnd, s.windows, pt);
        else popups::openItemTarget(s.item);
    } else if (cmd == 2 && slotIndex >= 0 && static_cast<size_t>(slotIndex) < d.slots.size()) {
        if (!state.contains("nexus") || !state["nexus"].is_object())
            return;
        for (auto &dc : state["nexus"]["docks"]) {
            if (jstr(dc, "id") == d.id && dc["items"].is_array() && dc["items"].size() < MaxItems) {
                auto newItem = d.slots[static_cast<size_t>(slotIndex)].item;
                newItem["id"] = "pin-" + std::to_string(ticks());
                dc["items"].push_back(newItem);
                saveState();
                requestRefresh();
                break;
            }
        }
    } else if (cmd == 3 && slotIndex >= 0 && static_cast<size_t>(slotIndex) < d.slots.size()) {
        string removeId = jstr(d.slots[static_cast<size_t>(slotIndex)].item, "id");
        if (!removeId.empty() && state.contains("nexus") && state["nexus"].is_object()) {
            for (auto &dc : state["nexus"]["docks"]) {
                if (jstr(dc, "id") == d.id && dc["items"].is_array()) {
                    auto &arr = dc["items"];
                    arr.erase(std::remove_if(arr.begin(), arr.end(),
                                             [&](const J &it) { return jstr(it, "id") == removeId; }),
                              arr.end());
                    saveState();
                    requestRefresh();
                    break;
                }
            }
        }
    } else if (cmd == 10 || cmd == 11) {
        if (state.contains("nexus") && state["nexus"].is_object()) {
            for (auto &dc : state["nexus"]["docks"]) {
                if (jstr(dc, "id") == d.id) {
                    const char *k = cmd == 10 ? "reflections" : "lockIcons";
                    dc[k] = !jflag(dc, k, cmd == 10);
                    saveState();
                    requestRefresh();
                    break;
                }
            }
        }
    } else if (cmd == 20) {
        launchUI(L"--full dock");
    }
}

inline void handleDropFiles(DockSurface &d, HDROP hDrop) {
    if (!jflag(d.cfg, "dragAndDropEnabled", true)) {
        DragFinish(hDrop);
        return;
    }
    POINT pt{};
    DragQueryPoint(hDrop, &pt);
    int targetSlot = d.hitSlot(pt.x, pt.y);
    UINT count = DragQueryFileW(hDrop, 0xFFFFFFFF, nullptr, 0);
    bool changed = false;
    for (UINT i = 0; i < count && i < 16; ++i) {
        wchar_t pathBuf[MAX_PATH * 2]{};
        if (!DragQueryFileW(hDrop, i, pathBuf, MAX_PATH * 2))
            continue;
        wstring file(pathBuf);
        string utfFile = utf(file);
        string ext = extension(utfFile);
        if (!isSafeLocalPath(utfFile))
            continue;
        // If dropped onto an existing pinned slot:
        if (targetSlot >= 0 && static_cast<size_t>(targetSlot) < d.slots.size() && !d.slots[static_cast<size_t>(targetSlot)].dynamicRunning) {
            auto &slotItem = d.slots[static_cast<size_t>(targetSlot)].item;
            if ((ext == ".ico" || ext == ".png") && !jflag(d.cfg, "lockIcons", false)) {
                string itemId = jstr(slotItem, "id");
                for (auto &dc : state["nexus"]["docks"]) {
                    if (jstr(dc, "id") == d.id) {
                        for (auto &it : dc["items"]) {
                            if (jstr(it, "id") == itemId) {
                                it["iconPath"] = utfFile;
                                changed = true;
                            }
                        }
                    }
                }
                continue;
            }
            if (jstr(slotItem, "kind") == "app") {
                wstring exe = ws(jstr(slotItem, "target"));
                if (!exe.empty())
                    ShellExecuteW(nullptr, L"open", exe.c_str(), (L"\"" + file + L"\"").c_str(), nullptr, SW_SHOWNORMAL);
                continue;
            }
        }
        // Otherwise pin onto the dock if unlocked
        if (!jflag(d.cfg, "lockIcons", false)) {
            DWORD attr = GetFileAttributesW(file.c_str());
            bool isDir = attr != INVALID_FILE_ATTRIBUTES && (attr & FILE_ATTRIBUTE_DIRECTORY);
            for (auto &dc : state["nexus"]["docks"]) {
                if (jstr(dc, "id") == d.id && dc["items"].is_array() && dc["items"].size() < MaxItems) {
                    dc["items"].push_back(J{
                        {"id", "drop-" + std::to_string(ticks()) + "-" + std::to_string(i)},
                        {"kind", isDir ? "gridstack" : "app"},
                        {"label", utf(fs::path(file).stem().wstring())},
                        {"target", utfFile},
                        {"iconPath", ""},
                    });
                    changed = true;
                    break;
                }
            }
        }
    }
    DragFinish(hDrop);
    if (changed) {
        saveState();
        requestRefresh();
    }
}

inline LRESULT CALLBACK dockProc(HWND h, UINT msg, WPARAM wp, LPARAM lp) {
    DockSurface *d = reinterpret_cast<DockSurface *>(GetWindowLongPtrW(h, GWLP_USERDATA));
    if (msg == WM_NCCREATE) {
        auto *cs = reinterpret_cast<CREATESTRUCTW *>(lp);
        d = static_cast<DockSurface *>(cs->lpCreateParams);
        SetWindowLongPtrW(h, GWLP_USERDATA, reinterpret_cast<LONG_PTR>(d));
        d->hwnd = h;
        return DefWindowProcW(h, msg, wp, lp);
    }
    if (!d)
        return DefWindowProcW(h, msg, wp, lp);
    switch (msg) {
    case WM_MOUSEACTIVATE:
        return MA_NOACTIVATE;
    case WM_MOUSEMOVE: {
        int x = GET_X_LPARAM(lp), y = GET_Y_LPARAM(lp);
        float axis = static_cast<float>(d->vertical ? y : x);
        bool wasInside = d->pointerInside;
        d->pointerInside = true;
        d->pointerAxis = axis;
        float hs = d->computeHoverSlot(axis);
        bool slotMoved = hs >= 0.0f && std::fabs(hs - d->lastHoverSlot) > 0.02f;
        if (hs >= 0.0f) d->lastHoverSlot = hs;
        int idx = d->hitSlot(x, y);
        if (!wasInside || idx != d->hoveredIndex || slotMoved) {
            if (!wasInside || idx != d->hoveredIndex)
                d->hoverPhaseStart = ticks();
            d->hoveredIndex = idx;
            d->paint();
            SetTimer(host, AnimTimerId, 16, nullptr);
        }
        TRACKMOUSEEVENT tme{sizeof(tme), TME_LEAVE, h, 0};
        TrackMouseEvent(&tme);
        return 0;
    }
    case WM_MOUSELEAVE:
        if (d->pointerInside || d->hoveredIndex != -1) {
            d->pointerInside = false;
            d->hoveredIndex = -1;
            d->paint();
            SetTimer(host, AnimTimerId, 16, nullptr);
        }
        return 0;
    case WM_LBUTTONUP: {
        int x = GET_X_LPARAM(lp), y = GET_Y_LPARAM(lp);
        int idx = d->hitSlot(x, y);
        if (idx >= 0 && static_cast<size_t>(idx) < d->slots.size()) {
            auto &s = d->slots[static_cast<size_t>(idx)];
            s.launchStarted = ticks();
            SetTimer(host, AnimTimerId, 16, nullptr);
            POINT pt{x, y};
            ClientToScreen(h, &pt);
            if (!s.windows.empty() && jflag(d->cfg, "singleInstanceLaunch", true)) {
                if (s.windows.size() == 1) {
                    HWND target = s.windows[0].hwnd;
                    if (IsWindow(target)) {
                        if (GetForegroundWindow() == target && !IsIconic(target)) {
                            ShowWindowAsync(target, SW_MINIMIZE);
                        } else {
                            if (IsIconic(target))
                                ShowWindowAsync(target, SW_RESTORE);
                            SetForegroundWindow(target);
                        }
                    }
                } else {
                    popups::showRunningList(h, s.windows, pt);
                }
            }
            else if (jstr(s.item, "kind") == "gridstack" && jflag(d->cfg, "openFoldersAsMenus", true))
                popups::showGridStack(h, ws(jstr(s.item, "target")), pt);
            else if (jstr(s.item, "kind") == "subdock")
                popups::showSubDock(h, s.item, pt);
            else
                popups::openItemTarget(s.item);
        }
        return 0;
    }
    case WM_RBUTTONUP: {
        POINT pt{GET_X_LPARAM(lp), GET_Y_LPARAM(lp)};
        int idx = d->hitSlot(pt.x, pt.y);
        ClientToScreen(h, &pt);
        showContextMenu(*d, idx, pt);
        return 0;
    }
    case WM_DROPFILES:
        handleDropFiles(*d, reinterpret_cast<HDROP>(wp));
        return 0;
    }
    return DefWindowProcW(h, msg, wp, lp);
}

inline void registerWindowClass() {
    if (classRegistered)
        return;
    WNDCLASSW wc{};
    wc.hInstance = instance;
    wc.hCursor = LoadCursorW(nullptr, IDC_ARROW);
    wc.lpszClassName = DockClassName;
    wc.lpfnWndProc = dockProc;
    classRegistered = RegisterClassW(&wc) != 0;
}

inline void unregisterHotkeys() {
    if (hotkeyRegistered && host) {
        UnregisterHotKey(host, HotkeyBaseId);
        hotkeyRegistered = false;
        registeredHotkeyStr.clear();
    }
}

inline void registerHotkeys() {
    const J &nx = get(state, "nexus");
    if (!nx.is_object() || !jflag(nx, "enabled", false)) {
        unregisterHotkeys();
        return;
    }
    string hk = jstr(nx, "hotkey", "Ctrl+Shift+Space");
    if (hk.empty() || hk == "Off" || hk == "None") {
        unregisterHotkeys();
        return;
    }
    if (hotkeyRegistered && registeredHotkeyStr == hk)
        return;
    unregisterHotkeys();
    UINT mods = MOD_NOREPEAT;
    if (hk.find("Ctrl") != string::npos) mods |= MOD_CONTROL;
    if (hk.find("Shift") != string::npos) mods |= MOD_SHIFT;
    if (hk.find("Alt") != string::npos) mods |= MOD_ALT;
    UINT vk = VK_SPACE;
    if (hk.ends_with("+D")) vk = 'D';
    else if (hk.ends_with("+N")) vk = 'N';
    else if (hk.ends_with("+F12")) vk = VK_F12;
    else if (hk.ends_with("+F11")) vk = VK_F11;
    if (host && RegisterHotKey(host, HotkeyBaseId, mods, vk)) {
        hotkeyRegistered = true;
        registeredHotkeyStr = hk;
    }
}

inline bool handleHotkey(WPARAM wp) {
    if (static_cast<int>(wp) != HotkeyBaseId)
        return false;
    for (auto &d : docks) {
        d->hiddenBySpaceMode = false;
        d->leaveStarted = 0;
        if (d->hwnd) {
            ShowWindow(d->hwnd, SW_SHOWNOACTIVATE);
            SetWindowPos(d->hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            d->paint();
        }
    }
    return true;
}

inline void clear() {
    KillTimer(host, AnimTimerId);
    KillTimer(host, PollTimerId);
    docks.clear();
    appliedNexusSig = J();
    unregisterHotkeys();
}

inline void rebuild(bool force = false) {
    J dispSig = J::array();
    for (const auto &disp : displays) {
        dispSig.push_back(J::array({disp.id, disp.work.left, disp.work.top, disp.work.right, disp.work.bottom, disp.dpi}));
    }
    J sig = J::array({get(state, "nexus"), policy.hideDock, policy.profile, policy.low, safe, ar, workspace::clean, dispSig});
    if (!force && sig == appliedNexusSig)
        return;
    appliedNexusSig = sig;
    docks.clear();
    KillTimer(host, AnimTimerId);
    KillTimer(host, PollTimerId);
    if (safe || workspace::clean || policy.hideDock || ctx.locked) {
        unregisterHotkeys();
        return;
    }
    if (!state.contains("nexus") || !state["nexus"].is_object()) {
        unregisterHotkeys();
        return;
    }
    const J &nx = state["nexus"];
    if (!jflag(nx, "enabled", false)) {
        unregisterHotkeys();
        return;
    }
    registerWindowClass();
    ensureGraphics();
    const J &list = get(nx, "docks");
    if (list.is_array()) {
        for (const auto &cfg : list) {
            if (!jflag(cfg, "enabled", true))
                continue;
            auto d = std::make_unique<DockSurface>();
            d->cfg = cfg;
            d->modulesCfg = nx.contains("modules") ? nx["modules"] : defaultModules();
            d->id = jstr(cfg, "id", "nexus-main");
            d->rebuildSlots(true);
            d->computeGeometry();
            DWORD ex = WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
            d->hwnd = CreateWindowExW(ex, DockClassName, L"Ouzen Nexus Dock", WS_POPUP,
                                      d->winX, d->winY, d->winW, d->winH, nullptr, nullptr, instance, d.get());
            if (!d->hwnd)
                continue;
            DragAcceptFiles(d->hwnd, jflag(cfg, "dragAndDropEnabled", true) ? TRUE : FALSE);
            d->applyBackdropHint();
            d->computeGeometry();
            d->paint();
            ShowWindow(d->hwnd, SW_SHOWNOACTIVATE);
            docks.push_back(std::move(d));
        }
    }
    registerHotkeys();
    if (!docks.empty())
        SetTimer(host, PollTimerId, 250, nullptr);
}

inline void animate() {
    bool any = false;
    for (auto &d : docks) {
        if (d->animating()) {
            d->paint();
            any = true;
        }
    }
    if (!any)
        KillTimer(host, AnimTimerId);
}

inline void checkAlarms() {
    const J &nx = get(state, "nexus");
    if (!nx.is_object() || !jflag(nx, "enabled", false))
        return;
    SYSTEMTIME st{};
    GetLocalTime(&st);
    uint64_t minuteStamp = static_cast<uint64_t>(st.wYear) * 100000000ULL +
                           st.wMonth * 1000000ULL + st.wDay * 10000ULL +
                           st.wHour * 100ULL + st.wMinute;
    if (minuteStamp == lastAlarmMinute)
        return;
    lastAlarmMinute = minuteStamp;
    const J &alarms = get(nx, "alarms");
    if (!alarms.is_array())
        return;
    string key = std::to_string(st.wYear) + "-" + std::to_string(st.wMonth) + "-" + std::to_string(st.wDay) +
                 " " + std::to_string(st.wHour) + ":" + std::to_string(st.wMinute);
    for (const auto &alarm : alarms) {
        string id = jstr(alarm, "id");
        if (alarmDue(alarm, st.wYear, st.wMonth, st.wDay, st.wDayOfWeek, st.wHour, st.wMinute, alarmLastFired[id])) {
            alarmLastFired[id] = key;
            string cmd = jstr(alarm, "command");
            if (!cmd.empty())
                executeCommand(cmd);
            wstring label = ws(jstr(alarm, "label", "Nexus Alarm"));
            MessageBeep(MB_ICONINFORMATION);
            logError("Nexus alarm: " + utf(label));
        }
    }
}

inline void tick() {
    if (docks.empty())
        return;
    uint64_t now = ticks();
    bool sampledMetrics = false;
    if (now - lastMetricSample >= 1000) {
        modules::history.sample();
        lastMetricSample = now;
        sampledMetrics = true;
    }
    bool needRunningPoll = false;
    for (const auto &d : docks) {
        if (jflag(d->cfg, "showRunningApps", true) && now - d->lastRunningPoll >= 1200) {
            needRunningPoll = true;
            break;
        }
    }
    vector<popups::RunningWin> running;
    string runSig;
    if (needRunningPoll) {
        running = enumerateRunningWindows();
        runSig = DockSurface::runningSignature(running);
    }
    SYSTEMTIME st{};
    GetLocalTime(&st);
    for (auto &d : docks) {
        d->checkSpaceMode();
        bool layoutChanged = false;
        bool needRepaint = false;
        if (needRunningPoll && jflag(d->cfg, "showRunningApps", true) && now - d->lastRunningPoll >= 1200) {
            d->lastRunningPoll = now;
            if (runSig != d->lastRunningSig) {
                layoutChanged = d->mergeRunningApps(&running);
                needRepaint = layoutChanged;
            }
        }
        if (!d->hiddenBySpaceMode && d->hasLiveModules() && (sampledMetrics || st.wSecond != d->lastModuleSecond)) {
            d->lastModuleMinute = st.wMinute;
            d->lastModuleSecond = st.wSecond;
            needRepaint = true;
        }
        if (needRepaint && !d->hiddenBySpaceMode) {
            if (layoutChanged)
                d->computeGeometry();
            d->paint();
        }
    }
    checkAlarms();
}

} // namespace ouzen::nexus
