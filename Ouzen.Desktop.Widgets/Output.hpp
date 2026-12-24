// One shared read-only peak meter on the playback endpoint. No microphone or PCM recording.
struct OutputEnvelope : PlaybackHistory {
    ComPtr<walls::PeakMeter> meter;
    uint64_t checkAt = 0;
    void reset() {
        meter.Reset();
        checkAt = 0;
        static_cast<PlaybackHistory &>(*this) = {};
    }
    bool read(uint64_t now) {
        if (now >= checkAt) {
            meter.Reset();
            ComPtr<IMMDeviceEnumerator> e;
            ComPtr<IMMDevice> device;
            if (good(CoCreateInstance(__uuidof(MMDeviceEnumerator), nullptr, CLSCTX_INPROC_SERVER,
                                      IID_PPV_ARGS(&e))) &&
                good(e->GetDefaultAudioEndpoint(eRender, eMultimedia, &device)))
                device->Activate(walls::meterId, CLSCTX_INPROC_SERVER, nullptr, (void **)meter.GetAddressOf());
            checkAt = now + (meter ? 7500 : 3000);
        }
        float v = 0;
        bool valid = meter && good(meter->GetPeakValue(&v));
        if (!valid)
            meter.Reset();
        return push(now, valid, v);
    }
};
inline OutputEnvelope output;
inline bool reduced() {
    return policy.low || flag(state, "reduceMotion") || ctx.adaptivePressure;
}
inline void pace();
