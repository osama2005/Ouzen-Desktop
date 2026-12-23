#pragma once
#include <array>
#include <string_view>

namespace ouzen::reference_faces {
enum class Kind { none, instrument, metro, bento, prism, glass, matrix, zen, terminal };
struct Design { std::string_view id; Kind kind; bool wide; };
constexpr std::array<Design, 8> designs{{
    {"instrument", Kind::instrument, false}, {"metro", Kind::metro, true},
    {"bento", Kind::bento, true}, {"prism", Kind::prism, true},
    {"glassfocus", Kind::glass, false}, {"matrixclock", Kind::matrix, true},
    {"zenplayer", Kind::zen, true}, {"terminaltrace", Kind::terminal, true},
}};
constexpr Kind kind(std::string_view type) {
    for (auto entry : designs) if (entry.id == type) return entry.kind;
    return Kind::none;
}
constexpr bool wide(std::string_view type) {
    for (auto entry : designs) if (entry.id == type) return entry.wide;
    return false;
}
constexpr bool audio(std::string_view type) { return kind(type) == Kind::zen; }
constexpr bool metrics(std::string_view type) {
    auto face = kind(type);
    return face == Kind::instrument || face == Kind::bento || face == Kind::prism || face == Kind::terminal;
}
constexpr float ratio(int n) { return n < 0 || n > 100 ? -1.f : n / 100.f; }
constexpr int hour12(int h) { return (h + 11) % 12 + 1; }
constexpr int nextMetric(int i) { return (i + 1) % 3; }
constexpr int focusAction(float x, float y) {
    if (y < .709f || y > .899f) return -1;
    return x >= .104f && x <= .469f ? 0 : x >= .531f && x <= .896f ? 1 : -1;
}
constexpr int mediaAction(int x, int width) {
    return width <= 0 || x < 0 || x >= width ? -1 : x * 3 / width;
}
// 3x5 dot-matrix digits, rows encoded in the low three bits.
constexpr std::array<std::array<unsigned, 5>, 10> digits{{
    {{7,5,5,5,7}}, {{2,6,2,2,7}}, {{7,1,7,4,7}}, {{7,1,7,1,7}}, {{5,5,7,1,1}},
    {{7,4,7,1,7}}, {{7,4,7,5,7}}, {{7,1,2,2,2}}, {{7,5,7,5,7}}, {{7,5,7,1,7}}
}};
constexpr bool dot(int digit, unsigned row, unsigned col) {
    return digit >= 0 && digit <= 9 && row < 5 && col < 3 && (digits[digit][row] & (4u >> col));
}
} // namespace ouzen::reference_faces
