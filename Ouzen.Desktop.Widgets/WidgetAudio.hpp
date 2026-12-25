#pragma once
#include "Values.hpp"
namespace ouzen::widget_audio {
struct Audio {
    bool available = false;
    bool muted = false;
    int percent = 0;
};
enum class Action { volumeDown, mute, volumeUp };
inline Audio readAudio() {
    Audio out{};
    auto ep = ouzen::panels::volume();
    if (!ep)
        return out;
    float scalar = 0.f;
    BOOL muted = FALSE;
    if (good(ep->GetMasterVolumeLevelScalar(&scalar))) {
        out.available = true;
        out.percent = std::clamp(int(std::lround(scalar * 100.f)), 0, 100);
        if (good(ep->GetMute(&muted)))
            out.muted = muted != FALSE;
    }
    return out;
}
inline void invoke(Action action) {
    auto ep = ouzen::panels::volume();
    if (!ep)
        return;
    if (action == Action::mute) {
        BOOL muted = FALSE;
        if (good(ep->GetMute(&muted)))
            ep->SetMute(!muted, nullptr);
        return;
    }
    float scalar = 0.f;
    if (good(ep->GetMasterVolumeLevelScalar(&scalar))) {
        float delta = action == Action::volumeUp ? 0.05f : -0.05f;
        ep->SetMasterVolumeLevelScalar(std::clamp(scalar + delta, 0.f, 1.f), nullptr);
    }
}
} // namespace ouzen::widget_audio
