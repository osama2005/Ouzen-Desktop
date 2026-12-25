#include "../Ouzen.Desktop.NexusDock/NexusModel.hpp"
#include <cmath>
#include <iostream>
#include <stdexcept>
#include <string>

int main() {
    using namespace ouzen::nexus;
    int checked = 0;
    auto expect = [&](bool ok, const std::string &name) {
        if (!ok) throw std::runtime_error(name);
        std::cout << "PASS " << name << "\n";
        ++checked;
    };

    J cfg = defaultConfig();
    expect(validConfig(cfg), "default config valid");
    expect(Themes.size() == 10, "10 theme presets defined");
    for (const auto &t : Themes) {
        expect(isSafeTheme(t.id), std::string("theme allowed: ") + t.id);
        expect(isHexColor(t.bg) && isHexColor(t.accent) && isHexColor(t.text), std::string("theme hex colors: ") + t.id);
    }
    expect(isSafeTheme("custom") && !isSafeTheme("evil_theme"), "custom allowed and unknown rejected");

    // Verify all 18 commands & 9 modules
    for (const char *cmd : {"lock", "sleep", "empty_recycle", "monitor_off", "show_desktop", "task_manager",
                            "win_settings", "control_panel", "screenshot", "explorer", "vol_mute", "vol_up",
                            "vol_down", "media_play", "media_next", "media_prev", "open_ouzen", "nexus_settings"})
        expect(isSafeCommand(cmd), std::string("command allowed: ") + cmd);
    expect(!isSafeCommand("powershell"), "arbitrary command rejected");

    for (const char *mod : {"clock", "cpu", "ram", "net", "disk", "battery", "recycleBin", "weather", "calendar"})
        expect(isSafeModule(mod), std::string("module allowed: ") + mod);
    expect(!isSafeModule("keylogger"), "unknown module rejected");

    // Rejection cases
    J bad = defaultConfig();
    bad["docks"][0]["theme"] = "missing";
    expect(!validConfig(bad), "unknown dock theme rejected");
    bad = defaultConfig();
    bad["docks"][0]["edge"] = "diagonal";
    expect(!validConfig(bad), "bad edge rejected");
    bad = defaultConfig();
    bad["docks"][0]["backgroundColor"] = "red";
    expect(!validConfig(bad), "non-hex background rejected");
    bad = defaultConfig();
    bad["docks"][0]["items"].push_back(J{{"id", "u1"}, {"kind", "url"}, {"target", "javascript:alert(1)"}});
    expect(!validConfig(bad), "javascript url rejected");
    bad = defaultConfig();
    bad["docks"][0]["items"].push_back(J{{"id", "a1"}, {"kind", "app"}, {"target", "\\\\evil\\share.exe"}});
    expect(!validConfig(bad), "UNC app path rejected");
    bad = defaultConfig();
    bad["docks"][0]["items"].push_back(J{
        {"id", "s1"}, {"kind", "subdock"}, {"label", "Sub"},
        {"children", J::array({J{{"id", "s2"}, {"kind", "subdock"}, {"children", J::array({J{{"id", "s3"}, {"kind", "separator"}}})}}})}});
    expect(!validConfig(bad), "nesting depth > 1 rejected");
    bad = defaultConfig();
    bad["docks"][0]["items"].push_back(J{{"id", "s1"}, {"kind", "subdock"}, {"label", "Sub"},
        {"children", J::array({J{{"id", "c1"}, {"kind", "command"}, {"target", "explorer"}}})}});
    expect(validConfig(bad), "depth 1 subdock valid");
    bad = defaultConfig();
    bad["alarms"].push_back(J{{"id", "a1"}, {"label", "Noon"}, {"hour", 12}, {"minute", 30}, {"repeat", "daily"}, {"command", "open_ouzen"}});
    expect(validConfig(bad), "valid alarm accepted");
    bad["alarms"][0]["hour"] = 25;
    expect(!validConfig(bad), "invalid alarm hour rejected");

    // Magnification & animations
    expect(std::fabs(magnifyFactor(0.0f, 3, 1.6f) - 1.6f) < 1e-4f, "magnify peak at center");
    expect(std::fabs(magnifyFactor(3.0f, 3, 1.6f) - 1.0f) < 1e-4f, "magnify returns to 1 at range edge");
    expect(magnifyFactor(1.0f, 3, 1.6f) > magnifyFactor(2.0f, 3, 1.6f), "magnify monotonically falls off");
    expect(hoverTransform("magnify", 1.0f, 0.2f, 0.0f, 3, 1.55f).scaleX > 1.5f, "hover magnify scales");
    expect(hoverTransform("bounce", 1.0f, 0.2f, 0.0f, 3, 1.55f).offsetY < 0.0f, "hover bounce lifts");
    expect(launchTransform("spin", 0.5f).rotationDeg > 170.0f, "launch spin rotates");
    expect(launchTransform("none", 0.5f).rotationDeg == 0.0f, "launch none static");

    // Alarms & wantsMetric
    J alarm{{"id", "x"}, {"hour", 9}, {"minute", 15}, {"repeat", "weekdays"}, {"enabled", true}};
    expect(alarmDue(alarm, 2026, 12, 25, 5, 9, 15, ""), "weekday alarm due on Friday");
    expect(!alarmDue(alarm, 2026, 12, 26, 6, 9, 15, ""), "weekday alarm skipped on Saturday");
    expect(!alarmDue(alarm, 2026, 12, 25, 5, 9, 15, "2026-12-25 9:15"), "duplicate minute alarm skipped");

    expect(!wantsMetric(cfg, "cpu"), "disabled nexus does not demand cpu");
    cfg["enabled"] = true;
    expect(wantsMetric(cfg, "cpu") && wantsMetric(cfg, "ram"), "enabled default dock demands cpu and ram");
    expect(!wantsMetric(cfg, "weather"), "weather module not on default dock");

    // Control icon deduplication
    expect(hasControlSettingsItem(defaultDock()["items"]), "default dock includes nexus_settings item");
    J noSettingsItems = J::array({J{{"id", "x1"}, {"kind", "command"}, {"target", "explorer"}}});
    expect(!hasControlSettingsItem(noSettingsItems), "dock without nexus_settings returns false");

    // Continuous fractional magnification monotonicity
    float m0 = magnifyFactor(0.0f, 3, 1.6f);
    float m05 = magnifyFactor(0.5f, 3, 1.6f);
    float m125 = magnifyFactor(1.25f, 3, 1.6f);
    float m25 = magnifyFactor(2.5f, 3, 1.6f);
    float m30 = magnifyFactor(3.0f, 3, 1.6f);
    expect(m0 > m05 && m05 > m125 && m125 > m25 && m25 > m30 && std::fabs(m30 - 1.0f) < 1e-4f,
           "fractional magnification curve strictly monotonic");

    std::cout << checked << " Nexus Dock native checks passed\n";
    return 0;
}
