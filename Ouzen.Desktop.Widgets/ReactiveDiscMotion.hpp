#pragma once
#include <algorithm>
#include <cmath>
#include <cstdint>

namespace reactive_disc {
inline constexpr float silenceThreshold=.01f;
inline bool loud(bool available,float raw) noexcept {
    return available&&std::isfinite(raw)&&raw>=silenceThreshold;
}
inline float unit(float sample) noexcept {
    return std::isfinite(sample)?std::clamp(sample,0.f,1.f):0.f;
}
// A phase, not an oscillator producing audio. It rotates only when the
// existing Windows playback-endpoint meter reports a real audible peak.
struct Motion {
    float turns=0.f;
    std::uint64_t last=0;
    bool active=false;
    float update(std::uint64_t now,bool available,float raw,float envelope,bool motionAllowed) noexcept {
        const bool spinning=motionAllowed&&loud(available,raw);
        if(spinning&&active&&last&&now>=last) {
            // Bound stale/hidden intervals. A resumed sample never winds
            // through the seconds spent hidden, stopped or in reduced motion.
            const float dt=float(std::min<std::uint64_t>(now-last,100))/1000.f;
            turns=std::fmod(turns+dt*(.20f+1.50f*unit(envelope)),1.f);
        }
        active=spinning;last=now;
        return turns;
    }
};

// Controls are deliberately limited to true endpoint volume actions.
// Coordinates are normalized against the actual panel, not an assumed size.
inline int liquidAction(float x,float y) noexcept {
    if(!std::isfinite(x)||!std::isfinite(y)||y<.80f||y>.96f)return -1;
    if(x>=.07f&&x<=.33f)return 0;
    if(x>=.37f&&x<=.63f)return 1;
    if(x>=.67f&&x<=.93f)return 2;
    return -1;
}
// Original liquid geometry responds to the shared peak envelope; without
// motion, the orb's physical outline and ripples remain exactly static.
inline float liquidRadius(float angle,float turns,float envelope,bool moving) noexcept {
    if(!moving||!std::isfinite(angle)||!std::isfinite(turns))return 1.f;
    constexpr float tau=6.283185307179586f;
    const float a=unit(envelope);
    return 1.f+a*(.063f*std::sin(angle*3.f+turns*tau)+.025f*std::sin(angle*5.f-turns*tau));
}
} // namespace reactive_disc
