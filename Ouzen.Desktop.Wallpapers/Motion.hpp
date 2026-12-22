#pragma once
#include "../Ouzen.Desktop.Core/Common.hpp"

namespace ouzen::walls {
// Thin declaration of the Windows Core Audio interface for SDKs that forward-declare it.
struct PeakMeter : IUnknown {
    virtual HRESULT STDMETHODCALLTYPE GetPeakValue(float *) = 0;
    virtual HRESULT STDMETHODCALLTYPE GetMeteringChannelCount(UINT *) = 0;
    virtual HRESULT STDMETHODCALLTYPE GetChannelsPeakValues(UINT, float *) = 0;
    virtual HRESULT STDMETHODCALLTYPE QueryHardwareSupport(DWORD *) = 0;
};
inline constexpr GUID meterId{0xc02216f6, 0x8c67, 0x4b5b, {0x9d, 0x00, 0xd0, 0x08, 0xe7, 0x3e, 0x00, 0x64}};
struct Motion {
    ComPtr<PeakMeter> meter;
    string mode;
    RECT bounds{};
    float peak = 0, panX = .5f, panY = .5f;
    void setup(const J &o, RECT r) {
        bounds = r;
        mode = str(o, "reaction");
        if (mode == "audio") {
            ComPtr<IMMDeviceEnumerator> devices;
            ComPtr<IMMDevice> output;
            if (FAILED(CoCreateInstance(__uuidof(MMDeviceEnumerator), nullptr, CLSCTX_INPROC_SERVER,
                                        IID_PPV_ARGS(&devices))) ||
                FAILED(devices->GetDefaultAudioEndpoint(eRender, eMultimedia, &output)) ||
                FAILED(output->Activate(meterId, CLSCTX_INPROC_SERVER, nullptr, (void **)meter.GetAddressOf())))
                logError("No supported default audio output for reactive mode");
        }
    }
    void advance(MFVideoNormalizedRect &r) {
        if (mode == "mouse") {
            POINT p;
            if (!GetCursorPos(&p))
                return;
            const float x =
                std::clamp((p.x - bounds.left) / float(std::max(1L, bounds.right - bounds.left)), 0.f, 1.f);
            const float y =
                std::clamp((p.y - bounds.top) / float(std::max(1L, bounds.bottom - bounds.top)), 0.f, 1.f);
            panX += (x - panX) * .12f;
            panY += (y - panY) * .12f;
            float dw = (r.right - r.left) * .09f, dh = (r.bottom - r.top) * .09f;
            r.left += dw * panX;
            r.right -= dw * (1 - panX);
            r.top += dh * panY;
            r.bottom -= dh * (1 - panY);
        } else if (meter) {
            float current = 0;
            if (FAILED(meter->GetPeakValue(&current))) {
                meter.Reset();
                logError("Audio output changed. Reapply the wallpaper.");
                return;
            }
            peak = std::max(current, peak * .92f);
            float dw = (r.right - r.left) * .055f * peak, dh = (r.bottom - r.top) * .055f * peak;
            r.left += dw;
            r.right -= dw;
            r.top += dh;
            r.bottom -= dh;
        }
    }
};
} // namespace ouzen::walls
