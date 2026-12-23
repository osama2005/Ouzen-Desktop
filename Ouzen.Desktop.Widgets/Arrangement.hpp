#pragma once
#include <algorithm>
#include <optional>
#include <vector>

namespace ouzen::widget_grid {
struct Area { int left, top, right, bottom; };
struct Taken { Area area; int gap; };
struct Point { int x, y; };
constexpr int gapPx(int gapDip, int dpi) {
    return (std::clamp(gapDip, 0, 64) * std::clamp(dpi, 48, 768) + 48) / 96;
}
constexpr bool overlaps(Area a, Area b, int gap = 0) {
    return a.left < b.right + gap && a.right + gap > b.left &&
           a.top < b.bottom + gap && a.bottom + gap > b.top;
}
// First free logical grid row, reading right-to-left for Arabic if requested. Dimensions
// are physical pixels for the target monitor. Each obstacle retains its requested gap.
inline std::optional<Point> locate(Area work, int width, int height, int gap, bool rtl,
                                   const std::vector<Taken>& occupied) {
    if (width <= 0 || height <= 0 || gap < 0 || work.right <= work.left || work.bottom <= work.top)
        return {};
    const int left = work.left + gap, right = work.right - gap;
    const int top = work.top + gap, bottom = work.bottom - gap;
    if (width > right - left || height > bottom - top)
        return {};
    std::vector<int> rows{top};
    for (const auto& ob : occupied) {
        const int y = ob.area.bottom + std::max(ob.gap, gap);
        if (y > top && y <= bottom - height) rows.push_back(y);
    }
    std::sort(rows.begin(), rows.end());
    rows.erase(std::unique(rows.begin(), rows.end()), rows.end());
    for (int y : rows) {
        std::vector<Area> spans;
        for (const auto& ob : occupied) {
            auto a = ob.area;
            int g = std::max(ob.gap, gap);
            if (y >= a.bottom + g || y + height + g <= a.top ||
                a.left - g >= right || a.right + g <= left) continue;
            spans.push_back({a.left - g, y, a.right + g, y + height});
        }
        if (!rtl) {
            std::sort(spans.begin(), spans.end(), [](auto a, auto b) {return a.left < b.left;});
            int cursor = left;
            for (const auto& span : spans) {
                if (cursor + width <= span.left) break;
                cursor = std::max(cursor, span.right);
            }
            if (cursor + width <= right) return Point{cursor, y};
        } else {
            std::sort(spans.begin(), spans.end(), [](auto a, auto b) {return a.right > b.right;});
            int cursor = right;
            for (const auto& span : spans) {
                if (cursor - width >= span.right) break;
                cursor = std::min(cursor, span.left);
            }
            if (cursor - width >= left) return Point{cursor - width, y};
        }
    }
    return {};
}
} // namespace ouzen::widget_grid
