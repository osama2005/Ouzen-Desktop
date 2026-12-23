#include "../Ouzen.Desktop.SystemMonitor/PowerTelemetry.hpp"
#include <cassert>
using ouzen::powerTelemetry;

int main() {
    auto error = powerTelemetry(false, 0, 0, 78, 3600);
    assert(error.percent == -1 && error.batteryPresence == -1 && error.ac == -1 &&
           error.charging == -1 && error.seconds == -1);
    auto unknown = powerTelemetry(true, 255, 255, 255, UINT32_MAX);
    assert(unknown.percent == -1 && unknown.batteryPresence == -1 && unknown.ac == -1 &&
           unknown.charging == -1 && unknown.seconds == -1);
    auto desktop = powerTelemetry(true, 1, 128, 42, 120);
    assert(desktop.batteryPresence == 0 && desktop.ac == 1 && desktop.percent == -1 &&
           desktop.seconds == -1 && desktop.charging == -1);
    auto present = powerTelemetry(true, 255, 1, 255, UINT32_MAX);
    assert(present.batteryPresence == 1 && present.percent == -1 && present.ac == -1);
    auto charge = powerTelemetry(true, 1, 8, 68, UINT32_MAX);
    assert(charge.batteryPresence == 1 && charge.percent == 68 && charge.ac == 1 && charge.charging == 1);
    auto discharge = powerTelemetry(true, 0, 2, 0, 3600);
    assert(discharge.percent == 0 && discharge.batteryPresence == 1 && discharge.ac == 0 && discharge.seconds == 3600);
    auto validPercentUnknownFlag = powerTelemetry(true, 255, 255, 62, UINT32_MAX);
    assert(validPercentUnknownFlag.batteryPresence == 1 && validPercentUnknownFlag.percent == 62 &&
           validPercentUnknownFlag.ac == -1 && validPercentUnknownFlag.charging == -1);
}
