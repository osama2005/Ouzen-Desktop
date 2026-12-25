// Live collection. All coordinates below are proportional to the current panel.
#include "ArabicFaces.inl"
#include "ReactiveDiscDraw.inl"
#include "LiquidAudioDraw.inl"
#include "CollectionDraw.inl"
uint64_t easeUntil = 0;
std::array<float, 3> prior{}, latest{};
bool primed = false;
int unitIndex = 0;
std::pair<int, int> faceSize() const {
    if(arabic_faces::kind(type)!=arabic_faces::Kind::none)return arabic_faces::dimensions(type);
    if(auto d=collection_faces::find(type);d.kind!=collection_faces::Kind::none)return {d.width,d.height};
    if (reference_faces::wide(type) || type == "flip" || type == "trace" || type == "stream" || type == "player" || type == "solar")
        return {320, 136};
    return {208, 208};
}
float reading(int i) const {
    if (!primed || easeUntil <= ticks() || !motionAllowed())
        return latest[i];
    auto rest = std::clamp((double(easeUntil) - double(ticks())) / 280., 0., 1.);
    return latest[i] + float(rest * rest * rest) * (prior[i] - latest[i]);
}
void sampleLive() {
    using Collection=collection_faces::Kind;
    if(auto face=collection_faces::kind(type);face!=Collection::none){
        if(face==Collection::liquidAudio){if(ticks()-discLiquidReadAt>=1000)paint();return;}
        if(collection_faces::fixed(face))return;
        SYSTEMTIME tm{};GetLocalTime(&tm);
        auto key=to_wstring(tm.wYear)+L":"+two(tm.wMonth)+L":"+two(tm.wDay);
        if(collection_faces::clock(face))key+=two(tm.wHour)+two(tm.wMinute)+
            (face==Collection::blockDial||face==Collection::monoModular?two(tm.wSecond):L"");
        if(collection_faces::timer(face)||collection_faces::stopwatch(face))key=to_wstring(clocks[id].ms()/1000);
        if(face==Collection::islandCpu||face==Collection::netGrid){paint();return;}
        if(face==Collection::ramGrid)key=value("ram")+L"/"+value("used")+L"/"+value("total");
        if(face==Collection::batteryIsland||face==Collection::softBatteryPill)key=value("battery")+L"/"+value("seconds")+L"/"+value("powerSource")+L"/"+value("batteryPresence");
        if(face==Collection::softResourceDial)key=value("cpu")+L"/"+value("ram")+L"/"+value("gpu");
        if(key!=previousText){previousText=key;paint();}
        return;
    }
    if(auto arabicKind=arabic_faces::kind(type);arabicKind!=arabic_faces::Kind::none){
        SYSTEMTIME tm{};GetLocalTime(&tm);
        auto key=to_wstring(tm.wYear)+L":"+two(tm.wMonth)+L":"+two(tm.wDay);
        if(arabic_faces::clock(arabicKind)||arabicKind==arabic_faces::Kind::prayer)key+=L"/"+two(tm.wHour)+two(tm.wMinute)+(flag(item,"seconds")?two(tm.wSecond):L"");
        if(key==previousText)return;
        previousText=key;paint();return;
    }
    using reference_faces::Kind;
    const Kind family = reference_faces::kind(type);
    if (family == Kind::zen || type == "waves" || type == "player" || type == "water")
        return;
    if (type == "rings" || type == "dial") {
        std::array<float, 3> next{};
        int i = 0;
        for (auto key : {"cpu", "ram", "gpu"})
            next[i++] = num(stats, key, -1) / 100.f;
        if (primed && latest == next)
            return;
        for (i = 0; i < 3; i++)
            prior[i] = primed && next[i] >= 0 && latest[i] >= 0 ? reading(i) : next[i];
        primed = true;
        latest = next;
        easeUntil = !motionAllowed() ? 0 : ticks() + 280;
    } else if (family != Kind::terminal && type != "trace" && type != "stream") {
        SYSTEMTIME tm{};
        GetLocalTime(&tm);
        auto key = two(tm.wHour) + two(tm.wMinute);
        if (type == "flip" || type == "orbit" || (type == "solar" && alternate))
            key += two(tm.wSecond);
        if (type == "cells")
            key = value("battery") + L":" + value("seconds") + L":" + value("batteryPresence") + L":" + value("powerSource");
        if (family == Kind::instrument)
            key = value("cpu") + L"/" + value("ram") + L"/" + value("gpu");
        if (family == Kind::bento || family == Kind::prism)
            key += value("battery") + L":" + value("seconds") + L":" + value("batteryPresence") + L":" + value("powerSource");
        if (type == "focus" || family == Kind::glass)
            key = to_wstring(clocks[id].ms() / 1000);
        if (key == previousText)
            return;
        previousText = key;
    }
    paint();
}
void liveClick(int xPos, int yPos) {
    using Collection=collection_faces::Kind;
    if(auto face=collection_faces::kind(type);face!=Collection::none){
        if(w<=0||h<=0||xPos<0||xPos>=w||yPos<0||yPos>=h)return;
        const int action=collection_faces::action(face,float(xPos)/w,float(yPos)/h);
        if(collection_faces::timer(face)||collection_faces::stopwatch(face)){
            auto& timer=clocks[id];
            if(action==1)timer={};
            else if(action==0){
                if(collection_faces::timer(face)&&collection_faces::timerView(timer.ms(),num(item,"minutes",collection_faces::defaultMinutes(face),1,180)).complete)timer={};
                timer.toggle();
            }
        }else if(face==Collection::waterColor&&action>=0){
            int ml=num(item,"amount",0,0,20000);
            item["amount"]=std::clamp(ml+(action==0?-250:250),0,20000);persist();
        }else if(face==Collection::liquidAudio&&action>=0){
            if(discLiquidAudio.available)control_strip::invoke(action==0?control_strip::Action::volumeDown:action==1?control_strip::Action::mute:control_strip::Action::volumeUp);
            discLiquidReadAt=0;paint();
        }else if(collection_faces::audio(type)&&action>=0){
            J media={{"type","media"}};press(media,action,0);
        }else if(face==Collection::softShortcuts&&action>=0){
            const wchar_t* routes[]={L"--full widgets",L"--full settings",L"--full files"};
            launchUI(routes[action]);
        }else if(face==Collection::softResourceDial)unitIndex=reference_faces::nextMetric(unitIndex);
        else if(face==Collection::weekRibbon)shift=0;
        else if(face==Collection::ramGrid||face==Collection::netGrid)launchUI(L"--full monitor");
        else if(collection_faces::weather(face))launchUI(L"--full widgets");
        else if(collection_faces::clock(face)||face==Collection::monoDate||face==Collection::islandCpu||face==Collection::batteryIsland||face==Collection::softBatteryPill)alternate=!alternate;
        return;
    }
    if(auto kind=arabic_faces::kind(type);kind!=arabic_faces::Kind::none){
        if(kind==arabic_faces::Kind::month)shift=std::clamp(xPos<w/3?shift+1:xPos>w*2/3?shift-1:0,-1200,1200);
        else if(arabic_faces::clock(kind))alternate=!alternate;
        return;
    }
    using reference_faces::Kind;
    const Kind family = reference_faces::kind(type);
    if (family == Kind::instrument)
        unitIndex = reference_faces::nextMetric(unitIndex);
    else if (family == Kind::glass && w > 0 && h > 0) {
        int action = reference_faces::focusAction(float(xPos) / w, float(yPos) / h);
        auto &timer = clocks[id];
        if (action == 1)
            timer = {};
        else if (action == 0) {
            if (timer.ms() >= num(item, "minutes", 25, 1, 180) * 60000ull)
                timer = {};
            timer.toggle();
        }
    } else if (family == Kind::zen) {
        int key = reference_faces::mediaAction(xPos, w);
        if (key >= 0 && yPos >= .665f * h && yPos <= .917f * h) {
            J media = {{"type", "media"}};
            press(media, key, 0);
        }
    } else if (type == "rings")
        unitIndex = (unitIndex + 1) % 3;
    else if (type == "waves" || type == "player") {
        J media = {{"type", "media"}};
        press(media, type == "waves" || yPos < h / 2 ? 1 : std::clamp(xPos * 3 / w, 0, 2), 0);
    } else if (type == "water") {
        int ml = num(item, "amount", 0, 0, 20000);
        item["amount"] = std::clamp(ml + (xPos < w / 2 ? -250 : 250), 0, 20000);
        persist();
    } else if (type == "focus") {
        auto &timer = clocks[id];
        if (timer.ms() >= num(item, "minutes", 25, 1, 180) * 60000ull)
            timer = {};
        timer.toggle();
    } else
        alternate = !alternate;
}
void drawLive(Canvas &c, int ink, int bg, int accent, bool preview) {
    SYSTEMTIME now{};
    GetLocalTime(&now);
    if(arabic_faces::kind(type)!=arabic_faces::Kind::none){drawArabic(c,ink,bg,accent,now);return;}
    if(collection_faces::kind(type)!=collection_faces::Kind::none){drawCollection(c,ink,bg,accent,preview,now);return;}
    auto [baseW, baseH] = faceSize();
    float W = w, H = h, S = std::min(W, H), z = std::min(W / baseW, H / baseH);
    bool dark = widgetDark(true);
    int mint = dark ? 0x32e2bd : 0x008471, blue = dark ? 0x54b8ff : 0x1468db;
    int lilac = dark ? 0xbf95ff : 0x7541df, gold = dark ? 0xffce55 : 0xa45600;
    int pink = dark ? 0xff587d : 0xd41b55, sub = dark ? 0xb3bbce : 0x53637a;
    // The tint follows the card's accent and fades toward the center.
    if (c.rt && !item.contains("bg") && str(item, "style", "modern") == "modern") {
        int tone = type == "glassfocus" || type == "prism" || type == "zenplayer" ? lilac
                   : type == "terminaltrace" || type == "instrument" ? gold
                   : type == "solar"                       ? gold
                   : type == "focus" || type == "orbit"  ? lilac
                   : type == "player" || type == "rings" ? pink
                   : type == "dial" || type == "trace"   ? mint
                                                         : blue;
        if (item.contains("accent"))
            tone = accent;
        if (!c.glow || c.glowTone != tone || c.glowDark != dark) {
            c.glow.Reset();
            D2D1_GRADIENT_STOP stops[] = {{0, D2D1::ColorF(UINT32(tone), dark ? .32f : .145f)},
                                          {1, D2D1::ColorF(UINT32(tone), 0.f)}};
            ComPtr<ID2D1GradientStopCollection> ramp;
            if (good(c.rt->CreateGradientStopCollection(stops, 2, &ramp))) {
                auto props = D2D1::RadialGradientBrushProperties(D2D1::Point2F(W * .56f, H * 1.08f),
                                                                 D2D1::Point2F(), W * .86f, H * .98f);
                c.rt->CreateRadialGradientBrush(props, ramp.Get(), &c.glow);
                c.glowDark = dark;
                c.glowTone = tone;
            }
        }
        float radius = px(num(item, "radius", 22, 0, 90));
        if (c.glow)
            c.rt->FillRoundedRectangle(D2D1::RoundedRect(D2D1::RectF(2, 2, W - 2, H - 2), radius, radius),
                                       c.glow.Get());
    }
    auto label = [&](const wstring &s, float x, float y, float width, float height, float size, int color,
                     bool icon = false) {
        c.label(s, W * (x - width / 2), H * (y - height / 2), W * width, H * height, size * z / c.scale, color,
                icon ? L"Segoe MDL2 Assets" : L"Harmattan");
    };
    auto at = [&](float x, float y) { return D2D1::Point2F(W * x, H * y); };
    auto bar = [&](float x, float y, float width, float height, float radius, int col, float alpha = 1.f) {
        if (c.rt && height > 0 && width > 0)
            c.rt->FillRoundedRectangle(
                D2D1::RoundedRect(D2D1::RectF(W * x, H * y, W * (x + width), H * (y + height)), radius * S,
                                  radius * S),
                c.color(col, alpha));
    };
    auto dot = [&](D2D1_POINT_2F p, float r, int col, float alpha = 1.f) {
        if (c.rt)
            c.rt->FillEllipse(D2D1::Ellipse(p, r * S, r * S), c.color(col, alpha));
    };
    auto line = [&](D2D1_POINT_2F a, D2D1_POINT_2F b, float width, int col, float alpha = 1.f) {
        if (c.rt)
            c.rt->DrawLine(a, b, c.color(col, alpha), width * S);
    };
    auto polar = [&](float r, float deg, float cy = .5f) {
        float rad = deg * .01745329252f;
        return D2D1::Point2F(W / 2 + S * r * std::sin(rad), H * cy - S * r * std::cos(rad));
    };
    auto ring = [&](float r, float start, float extent, float part, float weight, int col, float cy = .5f) {
        part = std::clamp(part, 0.f, 1.f);
        auto a = polar(r, start, cy);
        int steps = std::max(10, int(std::abs(extent) / 3));
        for (int i = 1; i <= steps; ++i) {
            auto b = polar(r, start + extent * i / steps, cy);
            bool filled = i <= steps * part;
            if (filled)
                line(a, polar(r, start + extent * (i + .12f) / steps, cy), weight, col);
            else
                line(a, b, weight, ink, .105f);
            a = b;
        }
        if (part > 0) {
            dot(polar(r, start, cy), weight * .5f, col);
            auto head = polar(r, start + extent * part, cy);
            dot(head, weight * .55f, col);
            dot(head, weight * .24f, dark ? 0xffffff : bg);
        }
    };
    auto time = two(now.wHour) + L":" + two(now.wMinute);
    auto date = dateString(now, L"ddd d MMM");
    float day = (now.wHour * 60 + now.wMinute) / 1440.f;
    auto pct = [](float a) { return a < 0 ? wstring(L"—") : to_wstring(int(std::round(a * 100))) + L"%"; };
    if (type == "flip") {
        auto digits = alternate ? two(now.wMinute) + two(now.wSecond) : two(now.wHour) + two(now.wMinute);
        for (int i = 0; i < 4; i++) {
            float left = .045f + i * .222f + (i >= 2 ? .04f : 0.f);
            bar(left, .086f, .204f, .664f, .079f, ink, .105f);
            bar(left, .086f, .204f, .332f, .06f, ink, .052f);
            label(digits.substr(i, 1), left + .102f, .408f, .20f, .67f, 83, ink);
            line(at(left, .416f), at(left + .204f, .416f), .014f, bg);
        }
        for (float q : {.35f, .48f})
            dot(at(.5f, q), .019f, now.wSecond % 2 ? blue : sub);
        label(alternate ? tr(L"Minutes / seconds", L"دقائق / ثوانٍ") : date, .5f, .878f, .94f, .22f, 18, sub);
    } else if (type == "rings" || type == "dial") {
        float a[3];
        int i = 0;
        for (auto key : {"cpu", "ram", "gpu"}) {
            a[i] = primed ? reading(i) : num(stats, key, -1) / 100.f;
            ++i;
        }
        if (type == "rings") {
            const int colors[] = {pink, mint, blue};
            const wchar_t *names[] = {L"CPU", L"RAM", L"GPU"};
            for (i = 0; i < 3; i++)
                ring(.406f - i * .082f, -40.f * i, 355, a[i], .061f, colors[i]);
            label(names[unitIndex], .5f, .426f, .4f, .18f, 19, colors[unitIndex]);
            label(pct(num(stats,unitIndex==0?"cpu":unitIndex==1?"ram":"gpu",-1)/100.f), .5f, .559f, .45f, .21f, 34, ink);
        } else {
            int j = alternate ? 1 : 0;
            ring(.392f, -135, 270, a[j], .039f, alternate ? lilac : mint, .55f);
            for (int k = 0; k <= 30; k++) {
                float theta = -135 + k * 9.f;
                line(polar(.34f, theta, .55f), polar(k % 5 ? .313f : .278f, theta, .55f), k % 5 ? .007f : .013f,
                     sub);
            }
            if (a[j] >= 0)
                line(at(.5f, .55f), polar(.26f, -135 + 270 * a[j], .55f), .018f, pink);
            dot(at(.5f, .55f), .034f, pink);
            label(pct(num(stats,j?"ram":"cpu",-1)/100.f), .5f, .725f, .61f, .21f, 35, ink);
            label(alternate ? L"RAM" : L"CPU", .5f, .879f, .6f, .14f, 18, sub);
        }
    } else if (type == "trace" || type == "stream") {
        bool net = type == "stream";
        string key = net ? (alternate ? "up" : "down") : (alternate ? "ram" : "cpu");
        int col = alternate ? lilac : mint;
        label(net ? (alternate ? tr(L"Upload", L"رفع") : tr(L"Download", L"تنزيل"))
                  : (alternate ? L"RAM" : L"CPU"),
              .205f, .20f, .36f, .28f, 21, col);
        label(net ? rate(key) : value(key, L"%"), .713f, .21f, .50f, .33f, 25, ink);
        auto &history = traces[key];
        float maximum = 100;
        if (net && !history.empty())
            maximum = std::max(1.f, *std::max_element(history.begin(), history.end()));
        for (int k = 0; k < 3; k++)
            line(at(.07f, .425f + .22f * k), at(.93f, .425f + .22f * k), .006f, sub, .23f);
        if (history.empty())
            label(L"—", .5f, .63f, .9f, .3f, 18, sub);
        D2D1_POINT_2F last{};
        for (int i = 0; i < int(history.size()); ++i) {
            auto point =
                at(.07f + .86f * i / std::max(1, int(history.size()) - 1), .865f - .44f * history[i] / maximum);
            if (i) {
                line(last, point, .048f, col, .11f);
                line(last, point, .015f, col);
            }
            if (i + 1 == int(history.size()))
                dot(point, .025f, col);
            last = point;
        }
    } else if (type == "cells") {
        int n = num(stats, "battery", -1);
        int presence = num(stats, "batteryPresence", -1);
        auto level = n >= 0 ? to_wstring(n) + L"%"
                            : presence == 0 ? tr(L"No battery", L"لا توجد بطارية") : L"—";
        label(level, .5f, .205f, .93f, .25f, n >= 0 ? 36 : 22, ink);
        for (int i = 0; i < 5; i++) {
            float x = .112f + .161f * i, f = std::clamp(n / 20.f - i, 0.f, 1.f);
            bar(x, .365f, .13f, .316f, .027f, ink, .115f);
            bar(x, .681f - .316f * f, .13f, .316f * f, .026f, n < 20 ? pink : i < 3 ? blue : mint);
        }
        int seconds = num(stats, "seconds", -1);
        int source = num(stats, "powerSource", -1);
        auto supply = source == 1 ? tr(L"Plugged in", L"موصول بالشاحن")
                                 : source == 0 ? tr(L"On battery", L"على البطارية") : L"—";
        label(alternate ? (seconds < 0 ? L"—" : duration(seconds)) : supply,
              .5f, .828f, .92f, .216f, 19, sub);
    } else if (type == "solar") {
        label(time, .225f, .207f, .41f, .33f, 29, ink);
        label(alternate ? tr(L"Day left", L"المتبقي من اليوم") : tr(L"Day progress", L"تقدّم اليوم"), .736f, .214f,
              .456f, .29f, 20, gold);
        auto arc = [&](float k) { return at(.081f + .838f * k, .735f - .25f * std::sin(k * 3.14159265f)); };
        for (int i = 1; i <= 80; i++)
            line(arc((i - 1) / 80.f), arc(i / 80.f), .045f, gold, i / 80.f <= day ? 1.f : .18f);
        dot(arc(day), .095f, gold, .20f);
        dot(arc(day), .055f, gold);
        dot(arc(day), .032f, 0xffffff);
        label(alternate ? duration((1440 - now.wHour * 60 - now.wMinute) * 60 - now.wSecond) : pct(day), .5f,
              .813f, .57f, .25f, 21, ink);
    } else if (type == "water") {
        float amount = num(item, "amount", 0, 0, 20000), goal = num(item, "goal", 2000, 250, 20000);
        float progress = std::min(amount / goal, 1.f);
        dot(at(.5f, .448f), .373f, blue, .12f);
        for (int k = 0; k < 90 * progress; k++) {
            float y = .36f - .72f * k / 90.f, dx = std::sqrt(std::max(0.f, .1296f - y * y));
            line(at(.5f - dx, .448f + y), at(.5f + dx, .448f + y), .009f, blue, .44f);
        }
        // Vector drop, independent of the installed Windows symbol font.
        dot(at(.5f, .277f), .044f, blue);
        for (int row = 0; row < 16; row++) {
            float t = row / 16.f;
            line(at(.5f - .042f * t, .19f + .079f * t), at(.5f + .042f * t, .19f + .079f * t), .007f, blue);
        }
        dot(at(.487f, .286f), .01f, 0xffffff);
        label(to_wstring(int(amount)) + L" ml", .5f, .464f, .76f, .2f, 29, ink);
        label(pct(progress), .5f, .623f, .52f, .16f, 18, ink);
        label(L"−250", .25f, .891f, .43f, .16f, 20, sub);
        label(L"+250", .75f, .891f, .43f, .16f, 20, blue);
    } else if (type == "focus") {
        Clock blank;
        auto &timer = preview ? blank : clocks[id];
        unsigned total = num(item, "minutes", 25, 1, 180) * 60;
        unsigned elapsed = std::min<unsigned>(timer.ms() / 1000, total);
        if (timer.started && elapsed >= total) {
            timer = {0, total * 1000ull};
            MessageBeep(MB_OK);
        }
        ring(.397f, -145, 290, 1.f - float(elapsed) / total, .057f, lilac);
        label(tr(L"Focus", L"تركيز"), .5f, .32f, .66f, .19f, 21, lilac);
        label(two((total - elapsed) / 60) + L":" + two((total - elapsed) % 60), .5f, .505f, .75f, .26f, 38, ink);
        float radius=.097f*S;
        actionPlate(c,W*.5f-radius,H*.795f-radius,2*radius,2*radius,radius,lilac,1.f);
        label(timer.started ? L"\uE769" : L"\uE768", .5f, .795f, .28f, .20f, 16, str(item,"controlStyle")=="outline"?lilac:(dark ? bg : 0xffffff), true);
    } else if (type == "orbit") {
        ring(.39f, 0, 360, day, .065f, blue);
        ring(.301f, 0, 360, now.wMinute / 60.f, .026f, lilac);
        for (int k = 0; k < 24; k++)
            dot(polar(.39f, k * 15.f), .009f, ink, k % 6 ? .38f : 1.f);
        int hour = alternate ? (now.wHour + 11) % 12 + 1 : now.wHour;
        label(two(hour) + L":" + two(now.wMinute), .5f, .447f, .59f, .25f, 33, ink);
        label(alternate ? (now.wHour < 12 ? L"AM" : L"PM") : dateString(now, L"ddd d"), .5f, .604f, .58f, .18f, 16,
              sub);
        dot(polar(.301f, now.wSecond * 6.f), .021f, mint);
#include "ReferenceDraw.inl"
    } else if (type == "player" || type == "waves") {
        bool deck = type == "player";
        int col = deck ? pink : blue;
        bool sound = output.available && output.level > .01f;
        if (deck) {
            for (int i = 0; i < 34; i++) {
                float height = std::max(.025f, output.trail[i] * .345f);
                bar(.055f + i * .0263f, .261f - height / 2, .015f, height, .016f, i < 17 ? pink : lilac, .84f);
            }
            for (int i = 0; i < 3; i++) {
                float x = (i + .5f) / 3;
                dot(at(x, .738f), i == 1 ? .181f : .14f, i == 1 ? col : ink, i == 1 ? 1.f : .086f);
                label(i == 0   ? L"\uE892"
                      : i == 2 ? L"\uE893"
                               : L"\uE768",
                      x, .738f, .236f, .34f, 17, i == 1 ? 0xffffff : ink, true);
            }
        } else {
            label(tr(L"Listening", L"الصوت"), .5f, .205f, .9f, .22f, 24, ink);
            label(sound              ? pct(output.raw)
                  : output.available ? tr(L"Quiet", L"صامت")
                  : preview          ? tr(L"Play audio", L"شغّل صوتًا")
                                     : tr(L"No output", L"لا يوجد مخرج"),
                  .5f, .39f, .93f, .19f, 17, sub);
            for (int k = 0; k < 3; k++) {
                auto point = [&](int i) {
                    float f = i / 33.f;
                    return at(.067f + .866f * f,
                              .79f - (.18f - k * .035f + .22f * output.trail[i]) * std::sin(3.141593f * f));
                };
                int color = k == 0 ? mint : k == 1 ? blue : lilac;
                for (int i = 1; i <= 33; i++) {
                    line(point(i - 1), point(i), .041f, color, .095f);
                    line(point(i - 1), point(i), .009f, color);
                }
            }
            dot(at(.5f, .862f), .079f, col, .22f);
            label(L"\uE768", .5f, .862f, .3f, .15f, 13, col, true);
        }
    }
}
