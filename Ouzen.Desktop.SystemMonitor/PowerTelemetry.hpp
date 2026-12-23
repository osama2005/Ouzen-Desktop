#pragma once
#include <cstdint>

namespace ouzen {
struct PowerTelemetry {
    int percent = -1;
    int batteryPresence = -1; // unknown, absent, present
    int ac = -1;              // unknown, battery, AC
    int charging = -1;        // unknown, no, yes
    int seconds = -1;
};

// Windows uses 255 for unknown byte fields and UINT32_MAX for unknown lifetime.
// A definite no-battery flag wins over inconsistent percent/lifetime data.
inline PowerTelemetry powerTelemetry(bool available, unsigned ac, unsigned batteryFlag,
                                     unsigned percent, std::uint32_t lifetime) {
    PowerTelemetry reading;
    if (!available)
        return reading;
    if (ac <= 1)
        reading.ac = int(ac);
    if (batteryFlag != 255)
        reading.batteryPresence = (batteryFlag & 128) ? 0 : 1;
    if (reading.batteryPresence == 0)
        return reading;
    if (percent <= 100) {
        reading.percent = int(percent);
        reading.batteryPresence = 1;
    }
    if (batteryFlag != 255)
        reading.charging = (batteryFlag & 8) ? 1 : 0;
    if (lifetime <= 0x7fffffffu)
        reading.seconds = int(lifetime);
    return reading;
}
} // namespace ouzen
