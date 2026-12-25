#pragma once
#include "../Ouzen.Desktop.Core/Common.hpp"
#include "Motion.hpp"
#include "GifWakePolicy.hpp"
namespace ouzen::walls {
// Explorer integration is optional. Never use a full-screen top-level overlay as a fallback.
inline HWND surface() {
    HWND prog = FindWindowW(L"Progman", nullptr);
    if (!prog)
        return nullptr;
    DWORD_PTR result;
    SendMessageTimeoutW(prog, 0x052C, 0xD, 0, SMTO_ABORTIFHUNG, 600, &result);
    SendMessageTimeoutW(prog, 0x052C, 0xD, 1, SMTO_ABORTIFHUNG, 600, &result);
    HWND parent = nullptr;
    EnumWindows(
        [](HWND h, LPARAM l) -> BOOL {
            if (FindWindowExW(h, nullptr, L"SHELLDLL_DefView", nullptr)) {
                auto under = FindWindowExW(nullptr, h, L"WorkerW", nullptr);
                if (under) {
                    *reinterpret_cast<HWND *>(l) = under;
                    return FALSE;
                }
            }
            return TRUE;
        },
        reinterpret_cast<LPARAM>(&parent));
    if (FindWindowExW(prog, nullptr, L"SHELLDLL_DefView", nullptr) &&
        (GetWindowLongPtrW(prog, GWL_EXSTYLE) & WS_EX_NOREDIRECTIONBITMAP)) {
        return prog;
    }
    return parent;
}
// Windows N can lack Media Foundation. Only require it for actual video.
struct MediaRuntime {
    HMODULE module{};
    decltype(&MFStartup) startup{};
    decltype(&MFShutdown) shutdown{};
    decltype(&MFCreateDXGIDeviceManager) makeManager{};
    decltype(&MFCreateAttributes) makeAttrs{};
    void load() {
        if (!module)
            module = LoadLibraryExW(L"mfplat.dll", nullptr, LOAD_LIBRARY_SEARCH_SYSTEM32);
        if (module) {
            startup = reinterpret_cast<decltype(startup)>(GetProcAddress(module, "MFStartup"));
            shutdown = reinterpret_cast<decltype(shutdown)>(GetProcAddress(module, "MFShutdown"));
            makeManager =
                reinterpret_cast<decltype(makeManager)>(GetProcAddress(module, "MFCreateDXGIDeviceManager"));
            makeAttrs = reinterpret_cast<decltype(makeAttrs)>(GetProcAddress(module, "MFCreateAttributes"));
        }
        if (!startup || !shutdown || !makeManager || !makeAttrs)
            throw std::runtime_error(ar ? "تشغيل الفيديو يحتاج إلى Media Feature Pack من ويندوز."
                                        : "Video requires the Windows Media Feature Pack.");
    }
};
inline MediaRuntime mediaRuntime;
inline bool started = false;
inline ULONG_PTR gdip = 0;
inline void initGdi() {
    if (!gdip) {
        Gdiplus::GdiplusStartupInput input;
        Gdiplus::GdiplusStartup(&gdip, &input, nullptr);
    }
}
struct Callback final : IMFMediaEngineNotify {
    std::atomic<ULONG> refs{1};
    std::atomic<bool> failed{false};
    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID iid, void **pp) override {
        if (!pp)
            return E_POINTER;
        *pp = nullptr;
        if (iid != IID_IUnknown && iid != __uuidof(IMFMediaEngineNotify))
            return E_NOINTERFACE;
        *pp = static_cast<IMFMediaEngineNotify *>(this);
        AddRef();
        return S_OK;
    }
    ULONG STDMETHODCALLTYPE AddRef() override {
        return ++refs;
    }
    ULONG STDMETHODCALLTYPE Release() override {
        auto n = --refs;
        if (!n)
            delete this;
        return n;
    }
    HRESULT STDMETHODCALLTYPE EventNotify(DWORD event, DWORD_PTR p, DWORD) override {
        if (event == MF_MEDIA_ENGINE_EVENT_NOTIFYSTABLESTATE)
            SetEvent(reinterpret_cast<HANDLE>(p));
        if (event == MF_MEDIA_ENGINE_EVENT_ERROR)
            failed = true;
        return S_OK;
    }
};
struct Movie {
    Motion motion;
    HWND view = nullptr;
    ComPtr<ID3D11Device> device;
    ComPtr<IDXGISwapChain1> swap;
    ComPtr<IDCompositionDevice> composition;
    ComPtr<IDCompositionTarget> target;
    ComPtr<IDCompositionVisual> visual;
    ComPtr<IMFDXGIDeviceManager> manager;
    ComPtr<Callback> callback;
    ComPtr<IMFMediaEngine> engine;
    std::unique_ptr<Gdiplus::Image> gif;
    vector<UINT> delays;
    UINT index = 0;
    uint64_t next = 0;
    int width = 0, height = 0;
    bool failed = false, ended = false;
    J options;
    ~Movie() {
        if (engine)
            engine->Shutdown();
        if (view && IsWindow(view))
            DestroyWindow(view);
    }
    void start(HWND parent, RECT rect, const J &props, bool silent) {
        options = props;
        auto file = wide(props, "path");
        width = rect.right - rect.left;
        height = rect.bottom - rect.top;
        bool isGif = extension(utf(file)) == ".gif";
        POINT p{rect.left, rect.top};
        ScreenToClient(parent, &p);
        view = CreateWindowExW(WS_EX_NOACTIVATE | WS_EX_TRANSPARENT | (isGif ? 0 : WS_EX_NOREDIRECTIONBITMAP),
                               L"STATIC", L"", WS_CHILD | WS_CLIPSIBLINGS, p.x, p.y, width, height, parent,
                               nullptr, instance, nullptr);
        if (!view)
            throw std::runtime_error("Explorer did not accept the live background");
        auto icons = FindWindowExW(parent, nullptr, L"SHELLDLL_DefView", nullptr);
        SetWindowPos(view, icons ? icons : HWND_TOP, p.x, p.y, width, height, SWP_NOACTIVATE);
        if (isGif) {
            initGdi();
            gif.reset(Gdiplus::Image::FromFile(file.c_str()));
            if (!gif || gif->GetLastStatus() != Gdiplus::Ok || !gif->GetWidth() || !gif->GetHeight())
                throw std::runtime_error("Invalid GIF");
            auto count = gif->GetFrameCount(&Gdiplus::FrameDimensionTime);
            if (!count || count > 50000)
                throw std::runtime_error("GIF frame count");
            delays.assign(count, 100);
            UINT size = gif->GetPropertyItemSize(PropertyTagFrameDelay);
            if (size && size < 1024 * 1024) {
                vector<BYTE> buf(size);
                auto prop = (Gdiplus::PropertyItem *)buf.data();
                if (gif->GetPropertyItem(PropertyTagFrameDelay, size, prop) == Gdiplus::Ok &&
                    prop->length >= 4 * count)
                    for (UINT i = 0; i < count; i++)
                        delays[i] = std::clamp(((UINT *)prop->value)[i], 2u, 6000u) * 10;
            }
            return;
        }
        motion.setup(props, rect);
        if (!started) {
            mediaRuntime.load();
            check(mediaRuntime.startup(MF_VERSION, MFSTARTUP_FULL), "Media Foundation unavailable");
            started = true;
        }
        auto driver = flag(state, "hardware", true) ? D3D_DRIVER_TYPE_HARDWARE : D3D_DRIVER_TYPE_WARP;
        auto make = [&](D3D_DRIVER_TYPE d) {
            return D3D11CreateDevice(nullptr, d, nullptr, D3D11_CREATE_DEVICE_BGRA_SUPPORT, nullptr, 0,
                                     D3D11_SDK_VERSION, &device, nullptr, nullptr);
        };
        if (FAILED(make(driver)))
            check(make(D3D_DRIVER_TYPE_WARP), "Direct3D 11");
        ComPtr<ID3D10Multithread> lock;
        if (good(device.As(&lock)))
            lock->SetMultithreadProtected(TRUE);
        ComPtr<IDXGIDevice> dx;
        check(device.As(&dx), "DXGI");
        ComPtr<IDXGIAdapter> adapter;
        check(dx->GetAdapter(&adapter), "Adapter");
        ComPtr<IDXGIFactory2> factory;
        check(adapter->GetParent(IID_PPV_ARGS(&factory)), "DXGI factory");
        DXGI_SWAP_CHAIN_DESC1 desc{};
        desc.Width = width;
        desc.Height = height;
        desc.Format = DXGI_FORMAT_B8G8R8A8_UNORM;
        desc.SampleDesc.Count = 1;
        desc.BufferUsage = DXGI_USAGE_RENDER_TARGET_OUTPUT;
        desc.BufferCount = 2;
        desc.Scaling = DXGI_SCALING_STRETCH;
        desc.SwapEffect = DXGI_SWAP_EFFECT_FLIP_SEQUENTIAL;
        desc.AlphaMode = DXGI_ALPHA_MODE_IGNORE;
        check(factory->CreateSwapChainForComposition(device.Get(), &desc, nullptr, &swap),
              "Composition swap chain");
        check(DCompositionCreateDevice(dx.Get(), IID_PPV_ARGS(&composition)), "DirectComposition");
        check(composition->CreateTargetForHwnd(view, TRUE, &target), "Composition target");
        check(composition->CreateVisual(&visual), "Visual");
        check(visual->SetContent(swap.Get()), "Video content");
        check(target->SetRoot(visual.Get()), "Composition root");
        check(composition->Commit(), "Commit");
        UINT token;
        check(mediaRuntime.makeManager(&token, &manager), "DXGI device manager");
        check(manager->ResetDevice(device.Get(), token), "DXGI reset");
        ComPtr<IMFAttributes> attr;
        check(mediaRuntime.makeAttrs(&attr, 3), "MF attributes");
        callback.Attach(new Callback);
        check(attr->SetUnknown(MF_MEDIA_ENGINE_CALLBACK, callback.Get()), "Media callbacks");
        check(attr->SetUnknown(MF_MEDIA_ENGINE_DXGI_MANAGER, manager.Get()), "Media device");
        check(attr->SetUINT32(MF_MEDIA_ENGINE_VIDEO_OUTPUT_FORMAT, desc.Format), "Pixel format");
        ComPtr<IMFMediaEngineClassFactory> media;
        check(
            CoCreateInstance(CLSID_MFMediaEngineClassFactory, nullptr, CLSCTX_INPROC_SERVER, IID_PPV_ARGS(&media)),
            "Media Engine");
        check(media->CreateInstance(0, attr.Get(), &engine), "Media initialization");
        engine->SetLoop(flag(props, "loop", true));
        engine->SetMuted(silent || flag(props, "mute", true));
        engine->SetVolume(num(props, "volume", 30, 0, 100) / 100.);
        engine->SetDefaultPlaybackRate(num(props, "speed", 100, 25, 200) / 100.);
        DWORD len = 65535;
        vector<wchar_t> url(len);
        check(UrlCreateFromPathW(file.c_str(), url.data(), &len, 0), "Video URL");
        BSTR source = SysAllocString(url.data());
        auto hr = engine->SetSource(source);
        SysFreeString(source);
        check(hr, "Invalid media file");
        check(engine->Play(), "Playback");
        engine->SetPlaybackRate(num(props, "speed", 100, 25, 200) / 100.);
    }
    void draw() {
        auto now = ticks();
        if (failed || ended || now < next)
            return;
        int fps = std::min(policy.frameLimit, num(options, "fps", 30, 15, 60));
        next = now + 1000 / fps;
        if (!IsWindow(view)) {
            failed = true;
            logError("Desktop surface disconnected");
            return;
        }
        int w = width, h = height;
        LONGLONG stamp;
        if (engine) {
            if (callback->failed) {
                logError(ar ? "تعذّر تشغيل الملف. تحقق من الترميز أو جرّب MP4 H.264."
                            : "File cannot be played. Check the codec or try MP4 H.264.");
                failed = true;
                engine->Shutdown();
                return;
            }
            if (engine->IsEnded() && !flag(options, "loop", true)) {
                ended = true;
                return;
            }
            if (engine->OnVideoStreamTick(&stamp) != S_OK)
                return;
            DWORD a = 0, b = 0;
            if (FAILED(engine->GetNativeVideoSize(&a, &b)) || !a || !b)
                return;
            w = a;
            h = b;
        } else {
            w = gif->GetWidth();
            h = gif->GetHeight();
        }
        auto mode = str(options, "mode", "fill");
        double scale = mode == "fit" ? std::min(width / double(w), height / double(h))
                                     : std::max(width / double(w), height / double(h));
        if (mode == "center")
            scale = 1;
        int dw = mode == "stretch" ? width : int(round(w * scale)),
            dh = mode == "stretch" ? height : int(round(h * scale));
        int left = (width - dw) / 2, top = (height - dh) / 2;
        if (!IsWindowVisible(view))
            ShowWindow(view, SW_SHOWNOACTIVATE);
        if (gif) {
            gif->SelectActiveFrame(&Gdiplus::FrameDimensionTime, index);
            Gdiplus::Graphics g(view);
            g.Clear(Gdiplus::Color(255, 0, 0, 0));
            g.DrawImage(gif.get(), left, top, dw, dh);
            next = std::max(next, now + delays[index] * 100 / num(options, "speed", 100, 25, 200));
            if (++index == delays.size()) {
                ended = !flag(options, "loop", true);
                index = 0;
            }
        } else {
            float x = std::max(0, -left) / float(std::max(dw, 1)), y = std::max(0, -top) / float(std::max(dh, 1));
            MFVideoNormalizedRect src{x, y, 1 - x, 1 - y};
            motion.advance(src);
            RECT dest{std::max(left, 0), std::max(top, 0), std::min(width, left + dw), std::min(height, top + dh)};
            MFARGB black{0, 0, 0, 255};
            ComPtr<ID3D11Texture2D> frame;
            if (FAILED(swap->GetBuffer(0, IID_PPV_ARGS(&frame))) ||
                FAILED(engine->TransferVideoFrame(frame.Get(), &src, &dest, &black)) ||
                FAILED(swap->Present(0, 0))) {
                failed = true;
                engine->Pause();
                logError("Video device lost. Reload the background.");
            }
        }
    }
};
inline vector<std::unique_ptr<Movie>> movies;
inline void clear() {
    movies.clear();
    if (started) {
        mediaRuntime.shutdown();
        started = false;
    }
    KillTimer(host, 2);
}
inline void render() {
    bool work = false, videoWork = false;
    uint64_t earliestDue = std::numeric_limits<uint64_t>::max();
    for (auto &m : movies) {
        m->draw();
        if (m->failed || m->ended)
            continue;
        work = true;
        videoWork |= bool(m->engine);
        earliestDue = std::min(earliestDue, m->next);
    }
    if (!work)
        KillTimer(host, 2);
    else if (!videoWork)
        // GIF-only workloads can wait until the next actual frame is due.
        // Mixed/video workloads keep the existing Media Foundation timer.
        // Settings/profile/display changes rebuild and rearm normally.
        SetTimer(host, 2, gifWakeDelay(ticks(), earliestDue), nullptr);
}
} // namespace ouzen::walls
