#pragma once
#include <algorithm>
#include <array>
#include <cstdint>
#include <cmath>

namespace ouzen {
// All samples are bounded scalar peaks. The graph does not hold audio buffers.
struct PlaybackHistory {
    uint64_t lastLoud = 0;
    std::array<float, 34> trail{};
    float level = 0, raw = 0;
    bool available = false;
    bool push(uint64_t now, bool valid, float sample) {
        bool old = available;
        available = valid && std::isfinite(sample);
        raw = available ? std::clamp(sample, 0.f, 1.f) : 0;
        float peak = std::sqrt(raw);
        if (peak > .017f)
            lastLoud = now;
        else
            peak = 0;
        if (peak == 0 && level == 0 && old == available &&
            std::all_of(trail.begin(), trail.end(), [](float a) { return a == 0; }))
            return false;
        level += (peak - level) * (peak > level ? .65f : .24f);
        if (level < .012f)
            level = 0;
        std::move(trail.begin() + 1, trail.end(), trail.begin());
        trail.back() = level;
        return true;
    }
};
} // namespace ouzen
