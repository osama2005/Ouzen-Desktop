#pragma once
#include <algorithm>
#include <cstdint>
#include <limits>
namespace ouzen::walls {
// Win32 timer granularity is at least 10ms. Long existing GIF frame delays
// do not require polling continuously; cap idle wake delay at one second.
// This adjusts scheduling only, never the requested FPS, speed or frame data.
inline unsigned gifWakeDelay(std::uint64_t now, std::uint64_t earliestDue) {
    return earliestDue<=now?10u:static_cast<unsigned>(std::clamp<std::uint64_t>(earliestDue-now,10,1000));
}
}
