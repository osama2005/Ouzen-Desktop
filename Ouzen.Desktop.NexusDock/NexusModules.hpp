#pragma once
#include "../Ouzen.Desktop.Core/Common.hpp"
#include "NexusModel.hpp"
#include <deque>

namespace ouzen::nexus::modules {

struct History {
    std::deque<float> cpu, ram, net, disk, battery;
    static void push(std::deque<float> &q, float v) {
        q.push_back(std::clamp(v, 0.0f, 100.0f));
        if (q.size() > 24)
            q.pop_front();
    }
    void sample() {
        float c = static_cast<float>(num(stats, "cpu", 0, 0, 100));
        float r = static_cast<float>(num(stats, "ram", 0, 0, 100));
        float d = 0.0f;
        if (stats.contains("drives") && stats["drives"].is_array() && !stats["drives"].empty()) {
            const auto &dr = stats["drives"][0];
            double sz = 0, fr = 0;
            try {
                sz = std::stod(str(dr, "size", "0"));
                fr = std::stod(str(dr, "free", "0"));
            } catch (...) {}
            if (sz > 0)
                d = static_cast<float>(std::clamp(100.0 * (sz - fr) / sz, 0.0, 100.0));
        }
        double down = 0, up = 0;
        try {
            down = std::stod(str(stats, "down", "0"));
            up = std::stod(str(stats, "up", "0"));
        } catch (...) {}
        float n = static_cast<float>(std::clamp((down + up) / (10.0 * 1024.0 * 1024.0) * 100.0, 0.0, 100.0));
        float b = static_cast<float>(std::max(0, num(stats, "battery", 0, 0, 100)));
        push(cpu, c);
        push(ram, r);
        push(net, n);
        push(disk, d);
        push(battery, b);
    }
};

inline History history;

inline D2D1_COLOR_F d2c(int rgbVal, float a = 1.0f) {
    return D2D1::ColorF(((rgbVal >> 16) & 0xFF) / 255.0f,
                        ((rgbVal >> 8) & 0xFF) / 255.0f,
                        (rgbVal & 0xFF) / 255.0f, a);
}

inline int parseHex(const string &hex, int fallback) {
    if (!isHexColor(hex))
        return fallback;
    return static_cast<int>(strtol(hex.c_str() + 1, nullptr, 16));
}

inline void drawCenteredText(ID2D1DCRenderTarget *rt, IDWriteFactory *dw, const wstring &text,
                             float x, float y, float w, float h, float size, int color, bool bold = true,
                             const wchar_t *family = L"Segoe UI") {
    if (!rt || !dw || w <= 1 || h <= 1)
        return;
    ComPtr<IDWriteTextFormat> fmt;
    if (FAILED(dw->CreateTextFormat(family, nullptr,
                                    bold ? DWRITE_FONT_WEIGHT_SEMI_BOLD : DWRITE_FONT_WEIGHT_NORMAL,
                                    DWRITE_FONT_STYLE_NORMAL, DWRITE_FONT_STRETCH_NORMAL,
                                    std::max(7.0f, size), L"", &fmt)))
        return;
    fmt->SetTextAlignment(DWRITE_TEXT_ALIGNMENT_CENTER);
    fmt->SetParagraphAlignment(DWRITE_PARAGRAPH_ALIGNMENT_CENTER);
    fmt->SetWordWrapping(DWRITE_WORD_WRAPPING_NO_WRAP);
    ComPtr<ID2D1SolidColorBrush> brush;
    if (FAILED(rt->CreateSolidColorBrush(d2c(color), &brush)))
        return;
    rt->DrawTextW(text.c_str(), static_cast<UINT32>(text.size()), fmt.Get(),
                  D2D1::RectF(x, y, x + w, y + h), brush.Get(), D2D1_DRAW_TEXT_OPTIONS_CLIP);
}

inline void drawGauge(ID2D1DCRenderTarget *rt, IDWriteFactory *dw, float x, float y, float sz,
                      float percent, const wchar_t *caption, int accent, int fg) {
    ComPtr<ID2D1SolidColorBrush> bgBrush, acBrush;
    rt->CreateSolidColorBrush(d2c(fg, 0.16f), &bgBrush);
    rt->CreateSolidColorBrush(d2c(accent, 0.96f), &acBrush);
    float r = sz * 0.44f, cx = x + sz * 0.5f, cy = y + sz * 0.5f;
    rt->FillRoundedRectangle(D2D1::RoundedRect(D2D1::RectF(x + 1, y + 1, x + sz - 1, y + sz - 1), sz * 0.22f, sz * 0.22f),
                             bgBrush.Get());
    ComPtr<ID2D1SolidColorBrush> track;
    rt->CreateSolidColorBrush(d2c(fg, 0.20f), &track);
    float stroke = std::max(2.0f, sz * 0.085f);
    rt->DrawEllipse(D2D1::Ellipse(D2D1::Point2F(cx, cy), r * 0.78f, r * 0.78f), track.Get(), stroke);
    // Arc represented by clean segmented ticks for maximum compatibility with D2D1
    int segs = 16;
    int lit = std::clamp(static_cast<int>(std::round(percent / 100.0f * segs)), 0, segs);
    for (int i = 0; i < lit; ++i) {
        float ang = (-90.0f + i * (360.0f / segs)) * static_cast<float>(Pi) / 180.0f;
        float px = cx + std::cos(ang) * r * 0.78f;
        float py = cy + std::sin(ang) * r * 0.78f;
        rt->FillEllipse(D2D1::Ellipse(D2D1::Point2F(px, py), stroke * 0.45f, stroke * 0.45f), acBrush.Get());
    }
    wstring pct = std::to_wstring(static_cast<int>(std::round(std::clamp(percent, 0.0f, 100.0f)))) + L"%";
    drawCenteredText(rt, dw, pct, x, y + sz * 0.22f, sz, sz * 0.36f, sz * 0.22f, fg, true);
    drawCenteredText(rt, dw, caption, x, y + sz * 0.56f, sz, sz * 0.26f, sz * 0.16f, accent, true);
}

inline void drawHistogram(ID2D1DCRenderTarget *rt, IDWriteFactory *dw, float x, float y, float sz,
                          const std::deque<float> &vals, const wchar_t *caption, int accent, int fg) {
    ComPtr<ID2D1SolidColorBrush> bgBrush, acBrush;
    rt->CreateSolidColorBrush(d2c(0x0D1117, 0.85f), &bgBrush);
    rt->CreateSolidColorBrush(d2c(accent, 0.92f), &acBrush);
    rt->FillRoundedRectangle(D2D1::RoundedRect(D2D1::RectF(x + 1, y + 1, x + sz - 1, y + sz - 1), sz * 0.20f, sz * 0.20f),
                             bgBrush.Get());
    float pad = sz * 0.14f, gw = sz - pad * 2, gh = sz * 0.52f, gy = y + sz * 0.18f;
    size_t count = std::max<size_t>(1, vals.size());
    float bw = gw / 12.0f;
    size_t start = count > 12 ? count - 12 : 0;
    for (size_t i = start; i < vals.size(); ++i) {
        float v = vals[i] / 100.0f;
        float bh = std::max(2.0f, v * gh);
        float bx = x + pad + static_cast<float>(i - start) * bw;
        rt->FillRoundedRectangle(D2D1::RoundedRect(D2D1::RectF(bx + 1, gy + gh - bh, bx + bw - 1, gy + gh), 1.5f, 1.5f),
                                 acBrush.Get());
    }
    drawCenteredText(rt, dw, caption, x, y + sz * 0.70f, sz, sz * 0.24f, sz * 0.17f, fg, true);
}

inline void draw(ID2D1DCRenderTarget *rt, IDWriteFactory *dw, const string &moduleId, const J &modulesCfg,
                 float x, float y, float sz, int accent, int fg, bool isArabic) {
    if (!rt || !dw || sz < 12.0f)
        return;
    const J cfg = modulesCfg.is_object() && modulesCfg.contains(moduleId) ? modulesCfg[moduleId] : J::object();
    string style = jstr(cfg, "style", "gauge");
    SYSTEMTIME st{};
    GetLocalTime(&st);

    if (moduleId == "clock") {
        ComPtr<ID2D1SolidColorBrush> bgBrush, acBrush, fgBrush;
        rt->CreateSolidColorBrush(d2c(0x101318, 0.90f), &bgBrush);
        rt->CreateSolidColorBrush(d2c(accent), &acBrush);
        rt->CreateSolidColorBrush(d2c(fg), &fgBrush);
        float cx = x + sz * 0.5f, cy = y + sz * 0.5f, r = sz * 0.45f;
        if (style == "analog") {
            rt->FillEllipse(D2D1::Ellipse(D2D1::Point2F(cx, cy), r, r), bgBrush.Get());
            rt->DrawEllipse(D2D1::Ellipse(D2D1::Point2F(cx, cy), r, r), acBrush.Get(), std::max(1.5f, sz * 0.04f));
            for (int i = 0; i < 12; ++i) {
                float a = (i * 30.0f - 90.0f) * static_cast<float>(Pi) / 180.0f;
                rt->DrawLine(D2D1::Point2F(cx + std::cos(a) * r * 0.76f, cy + std::sin(a) * r * 0.76f),
                             D2D1::Point2F(cx + std::cos(a) * r * 0.90f, cy + std::sin(a) * r * 0.90f),
                             fgBrush.Get(), std::max(1.0f, sz * 0.028f));
            }
            float ha = (((st.wHour % 12) + st.wMinute / 60.0f) * 30.0f - 90.0f) * static_cast<float>(Pi) / 180.0f;
            float ma = ((st.wMinute + st.wSecond / 60.0f) * 6.0f - 90.0f) * static_cast<float>(Pi) / 180.0f;
            rt->DrawLine(D2D1::Point2F(cx, cy), D2D1::Point2F(cx + std::cos(ha) * r * 0.48f, cy + std::sin(ha) * r * 0.48f),
                         fgBrush.Get(), std::max(1.8f, sz * 0.055f));
            rt->DrawLine(D2D1::Point2F(cx, cy), D2D1::Point2F(cx + std::cos(ma) * r * 0.72f, cy + std::sin(ma) * r * 0.72f),
                         fgBrush.Get(), std::max(1.2f, sz * 0.038f));
            if (jflag(cfg, "seconds", false)) {
                float sa = (st.wSecond * 6.0f - 90.0f) * static_cast<float>(Pi) / 180.0f;
                rt->DrawLine(D2D1::Point2F(cx, cy), D2D1::Point2F(cx + std::cos(sa) * r * 0.80f, cy + std::sin(sa) * r * 0.80f),
                             acBrush.Get(), std::max(1.0f, sz * 0.02f));
            }
        } else {
            rt->FillRoundedRectangle(D2D1::RoundedRect(D2D1::RectF(x + 1, y + 1, x + sz - 1, y + sz - 1), sz * 0.22f, sz * 0.22f),
                                     bgBrush.Get());
            rt->DrawRoundedRectangle(D2D1::RoundedRect(D2D1::RectF(x + 1, y + 1, x + sz - 1, y + sz - 1), sz * 0.22f, sz * 0.22f),
                                     acBrush.Get(), std::max(1.0f, sz * 0.025f));
            int h = st.wHour;
            if (jflag(cfg, "hour12", false))
                h = h % 12 ? h % 12 : 12;
            wchar_t buf[16]{};
            swprintf_s(buf, L"%02d:%02d", h, st.wMinute);
            drawCenteredText(rt, dw, buf, x, y + sz * 0.16f, sz, sz * 0.44f, sz * 0.26f, fg, true);
            if (jflag(cfg, "seconds", false)) {
                swprintf_s(buf, L"%02d", st.wSecond);
                drawCenteredText(rt, dw, buf, x, y + sz * 0.56f, sz, sz * 0.26f, sz * 0.19f, accent, true);
            } else {
                drawCenteredText(rt, dw, st.wHour >= 12 ? (isArabic ? L"م" : L"PM") : (isArabic ? L"ص" : L"AM"),
                                 x, y + sz * 0.56f, sz, sz * 0.26f, sz * 0.17f, accent, true);
            }
        }
        return;
    }

    if (moduleId == "calendar") {
        ComPtr<ID2D1SolidColorBrush> bgBrush, acBrush;
        rt->CreateSolidColorBrush(d2c(0xFFFFFF, 0.96f), &bgBrush);
        rt->CreateSolidColorBrush(d2c(accent), &acBrush);
        auto card = D2D1::RoundedRect(D2D1::RectF(x + 2, y + 2, x + sz - 2, y + sz - 2), sz * 0.20f, sz * 0.20f);
        rt->FillRoundedRectangle(card, bgBrush.Get());
        auto head = D2D1::RoundedRect(D2D1::RectF(x + 2, y + 2, x + sz - 2, y + sz * 0.34f), sz * 0.16f, sz * 0.16f);
        rt->FillRoundedRectangle(head, acBrush.Get());
        static const wchar_t *enMonths[] = {L"JAN", L"FEB", L"MAR", L"APR", L"MAY", L"JUN", L"JUL", L"AUG", L"SEP", L"OCT", L"NOV", L"DEC"};
        const wchar_t *m = st.wMonth >= 1 && st.wMonth <= 12 ? enMonths[st.wMonth - 1] : L"---";
        int headInk = ((accent >> 16 & 255) * 3 + (accent >> 8 & 255) * 6 + (accent & 255)) > 1450 ? 0x101214 : 0xFFFFFF;
        drawCenteredText(rt, dw, m, x, y + 2, sz, sz * 0.32f, sz * 0.18f, headInk, true);
        drawCenteredText(rt, dw, std::to_wstring(st.wDay), x, y + sz * 0.32f, sz, sz * 0.62f, sz * 0.42f, 0x11151B, true);
        return;
    }

    if (moduleId == "recycleBin") {
        SHQUERYRBINFO info{sizeof(info)};
        LONG64 count = 0;
        if (SUCCEEDED(SHQueryRecycleBinW(nullptr, &info)))
            count = info.i64NumItems;
        ComPtr<ID2D1SolidColorBrush> bgBrush, acBrush;
        rt->CreateSolidColorBrush(d2c(count > 0 ? 0x262C36 : 0x141A22, 0.92f), &bgBrush);
        rt->CreateSolidColorBrush(d2c(count > 0 ? accent : fg, 0.85f), &acBrush);
        auto r = D2D1::RoundedRect(D2D1::RectF(x + 2, y + 2, x + sz - 2, y + sz - 2), sz * 0.22f, sz * 0.22f);
        rt->FillRoundedRectangle(r, bgBrush.Get());
        drawCenteredText(rt, dw, L"\uE74D", x, y + sz * 0.14f, sz, sz * 0.56f, sz * 0.46f, count > 0 ? accent : fg, false, L"Segoe MDL2 Assets");
        wstring label = count > 99 ? L"99+" : std::to_wstring(count);
        drawCenteredText(rt, dw, count > 0 ? label : (isArabic ? L"فارغة" : L"Empty"), x, y + sz * 0.66f, sz, sz * 0.26f, sz * 0.16f, count > 0 ? accent : fg, true);
        return;
    }

    if (moduleId == "weather") {
        ComPtr<ID2D1SolidColorBrush> bgBrush;
        rt->CreateSolidColorBrush(d2c(0x162436, 0.90f), &bgBrush);
        rt->FillRoundedRectangle(D2D1::RoundedRect(D2D1::RectF(x + 2, y + 2, x + sz - 2, y + sz - 2), sz * 0.22f, sz * 0.22f),
                                 bgBrush.Get());
        drawCenteredText(rt, dw, L"\uE753", x, y + sz * 0.10f, sz, sz * 0.46f, sz * 0.36f, accent, false, L"Segoe MDL2 Assets");
        string temp = jstr(cfg, "temp", "--");
        drawCenteredText(rt, dw, ws(temp + "°"), x, y + sz * 0.54f, sz, sz * 0.34f, sz * 0.24f, fg, true);
        return;
    }

    if (moduleId == "cpu") {
        float val = static_cast<float>(num(stats, "cpu", 0, 0, 100));
        if (style == "histogram") drawHistogram(rt, dw, x, y, sz, history.cpu, L"CPU", accent, fg);
        else drawGauge(rt, dw, x, y, sz, val, L"CPU", accent, fg);
    } else if (moduleId == "ram") {
        float val = static_cast<float>(num(stats, "ram", 0, 0, 100));
        if (style == "histogram") drawHistogram(rt, dw, x, y, sz, history.ram, L"RAM", accent, fg);
        else drawGauge(rt, dw, x, y, sz, val, L"RAM", accent, fg);
    } else if (moduleId == "net") {
        float val = history.net.empty() ? 0.0f : history.net.back();
        if (style == "gauge") drawGauge(rt, dw, x, y, sz, val, L"NET", accent, fg);
        else drawHistogram(rt, dw, x, y, sz, history.net, L"NET", accent, fg);
    } else if (moduleId == "disk") {
        float val = history.disk.empty() ? 0.0f : history.disk.back();
        if (style == "histogram") drawHistogram(rt, dw, x, y, sz, history.disk, L"DISK", accent, fg);
        else drawGauge(rt, dw, x, y, sz, val, L"DISK", accent, fg);
    } else if (moduleId == "battery") {
        float val = static_cast<float>(std::max(0, num(stats, "battery", 0, 0, 100)));
        if (style == "histogram") drawHistogram(rt, dw, x, y, sz, history.battery, L"BAT", accent, fg);
        else drawGauge(rt, dw, x, y, sz, val, L"BAT", accent, fg);
    }
}

} // namespace ouzen::nexus::modules
