#pragma once
#include <algorithm>
#include <string_view>

namespace ouzen::widget_appearance {
constexpr bool dark(std::string_view mode, bool savedDark, bool systemDark) {
    return mode == "system" ? systemDark : mode == "dark" ? true : mode == "light" ? false : savedDark;
}
constexpr float arrivalAlpha(unsigned ms) {
    const float left = 1.f - std::clamp(ms / 180.f, 0.f, 1.f);
    return 1.f - .82f * left * left;
}
constexpr float corner(float requested, int width, int height, bool pill) {
    const float half = std::max(0.f, (std::min(width, height) - 2.f) / 2.f);
    return pill ? half : std::clamp(requested, 0.f, half);
}
constexpr float background(std::string_view style) {
    return style == "transparent" || style == "minimal" ? .03f : style == "glass" ? .52f
         : style == "outline" ? .18f : style == "solid" ? 1.f : .90f;
}
} // namespace ouzen::widget_appearance
