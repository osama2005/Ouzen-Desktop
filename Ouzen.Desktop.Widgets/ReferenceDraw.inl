// User-approved reference families. Called with the existing native renderer's normalized drawing primitives.
    } else if (reference_faces::kind(type) != reference_faces::Kind::none) {
        using reference_faces::Kind;
        const Kind face = reference_faces::kind(type);
        auto battery = reference_faces::ratio(num(stats, "battery", -1));
        auto localTime = alternate ? two(reference_faces::hour12(now.wHour)) + L":" + two(now.wMinute) : time;
        auto period = now.wHour < 12 ? tr(L"AM", L"ص") : tr(L"PM", L"م");
        const auto rail = [&](float left, float top, float width, float fraction, int tone) {
            bar(left, top, width, .075f, .018f, ink, .13f);
            bar(left, top, width * std::clamp(fraction, 0.f, 1.f), .075f, .018f, tone);
        };
        const auto clockHands = [&](float cx, float cy, float scale, int tone) {
            auto point = [&](float radius, float steps) {
                float angle = steps * .104719755f;
                return at(cx + scale * radius * std::sin(angle) * S / W,
                          cy - scale * radius * std::cos(angle) * S / H);
            };
            for (int i = 0; i < 60; ++i)
                line(point(.47f, float(i)), point(i % 5 ? .44f : .38f, float(i)),
                     i % 5 ? .006f : .011f, ink, i % 5 ? .25f : .76f);
            line(at(cx, cy), point(.24f, (now.wHour % 12) * 5.f + now.wMinute / 12.f), .027f, ink);
            line(at(cx, cy), point(.34f, float(now.wMinute)), .016f, tone);
            dot(at(cx, cy), .025f, tone);
        };
        switch (face) {
        case Kind::instrument: {
            constexpr const char *keys[] = {"cpu", "ram", "gpu"};
            constexpr const wchar_t *names[] = {L"CPU", L"RAM", L"GPU"};
            int tone = unitIndex == 0 ? (dark ? 0xd8fc55 : 0x506600) : unitIndex == 1 ? blue : pink;
            float r = reference_faces::ratio(num(stats, keys[unitIndex], -1));
            dot(at(.5f, .49f), .448f, ink, .045f);
            ring(.397f, -135, 270, r, .067f, tone, .49f);
            for (int k = 0; k <= 24; ++k) {
                float a = -135.f + k * 11.25f;
                line(polar(.335f, a, .49f), polar(k % 4 ? .31f : .28f, a, .49f), k % 4 ? .006f : .011f,
                     k > 21 ? pink : sub, .75f);
            }
            label(pct(r), .5f, .46f, .57f, .27f, 41, ink);
            label(names[unitIndex], .5f, .64f, .56f, .15f, 20, tone);
            label(tr(L"TAP TO SWITCH", L"انقر للتبديل"), .5f, .87f, .80f, .14f, 15, sub);
            break;
        }
        case Kind::metro:
            bar(.035f, .08f, .565f, .84f, .145f, blue, dark ? .23f : .15f);
            bar(.625f, .08f, .34f, .84f, .145f, gold, dark ? .19f : .13f);
            label(localTime, .317f, .46f, .51f, .64f, 65, ink);
            label(alternate ? period : tr(L"LOCAL", L"محلي"), .317f, .77f, .50f, .22f, 16, blue);
            clockHands(.795f, .39f, .60f, gold);
            label(dateString(now, L"ddd d"), .795f, .779f, .31f, .23f, 19, ink);
            break;
        case Kind::bento: {
            int red = dark ? 0xff6e67 : 0xb12229;
            bar(.035f, .08f, .385f, .84f, .123f, ink, .10f);
            bar(.45f, .08f, .515f, .38f, .105f, ink, .072f);
            bar(.45f, .50f, .515f, .42f, .105f, red, .17f);
            clockHands(.228f, .50f, .79f, red);
            label(date, .706f, .27f, .49f, .30f, 25, ink);
            auto supply = flag(stats, "ac") ? tr(L"AC", L"شاحن") : tr(L"Battery", L"بطارية");
            int seconds = num(stats, "seconds", -1);
            label(alternate ? (seconds >= 0 && battery >= 0 ? duration(seconds) : L"—") :
                              (battery >= 0 ? pct(battery) : L"—"), .581f, .70f, .25f, .31f, 27, ink);
            label(supply, .795f, .629f, .24f, .19f, 18, red);
            rail(.725f, .755f, .194f, battery, red);
            break;
        }
        case Kind::prism: {
            int tone = alternate ? blue : lilac;
            float fraction = alternate ? battery : day;
            bar(.05f, .10f, .90f, .80f, .16f, tone, dark ? .26f : .16f);
            for (int j = 0; j < 4; ++j)
                bar(.57f + .012f * j, .18f + .018f * j, .314f - .024f * j, .25f - .036f * j, .096f,
                    j % 2 ? blue : lilac, .080f);
            label(alternate ? tr(L"Battery", L"البطارية") : tr(L"Day progress", L"تقدّم اليوم"),
                  .265f, .26f, .39f, .27f, 22, ink);
            label(pct(fraction), .26f, .555f, .41f, .37f, 48, ink);
            for (int k = 0; k < 22; ++k) {
                float fill = std::clamp(fraction * 22 - k, 0.f, 1.f), x = .506f + k * .0173f;
                bar(x, .53f, .011f, .211f, .012f, ink, .20f);
                bar(x, .741f - fill * .211f, .011f, fill * .211f, .012f, k < 11 ? tone : mint);
            }
            break;
        }
        case Kind::glass: {
            Clock empty;
            auto &timer = preview ? empty : clocks[id];
            unsigned total = num(item, "minutes", 25, 1, 180) * 60;
            unsigned elapsed = static_cast<unsigned>(std::min<uint64_t>(timer.ms() / 1000, total));
            if (timer.started && elapsed >= total) {
                timer = {0, total * 1000ull};
                MessageBeep(MB_OK);
            }
            auto remaining = total - elapsed;
            bar(.076f, .102f, .848f, .565f, .11f, lilac, .16f);
            bar(.13f, .132f, .74f, .095f, .048f, blue, .17f);
            label(tr(L"Focus", L"تركيز"), .5f, .241f, .78f, .2f, 25, ink);
            label(two(remaining / 60) + L":" + two(remaining % 60), .5f, .422f, .83f, .29f, 42, ink);
            rail(.185f, .555f, .63f, float(remaining) / total, mint);
            actionPlate(c,W*.104f,H*.709f,W*.365f,H*.19f,S*.091f,blue,.29f);
            actionPlate(c,W*.531f,H*.709f,W*.365f,H*.19f,S*.091f,pink,.24f);
            label(timer.started ? tr(L"Pause", L"إيقاف") : tr(L"Start", L"ابدأ"), .287f, .803f, .352f, .19f, 20, ink);
            label(tr(L"Reset", L"تصفير"), .714f, .803f, .352f, .19f, 20, ink);
            break;
        }
        case Kind::matrix: {
            for (int d = 0; d < 4; ++d) {
                int digit = localTime[d < 2 ? d : d + 1] - L'0';
                float left = .137f + d * .18f + (d >= 2 ? .043f : 0.f);
                for (unsigned row = 0; row < 5; ++row)
                    for (unsigned col = 0; col < 3; ++col)
                        dot(at(left + col * .039f, .218f + row * .109f), .022f, ink,
                            reference_faces::dot(digit, row, col) ? 1.f : .10f);
            }
            dot(at(.474f, .348f), .026f, pink);
            dot(at(.474f, .534f), .026f, pink);
            if (!c.rt) label(localTime, .5f, .44f, .90f, .67f, 49, ink);
            label(alternate ? date + L"  ·  " + period : date, .5f, .838f, .94f, .22f, 20, sub);
            break;
        }
        case Kind::zen: {
            bar(.034f, .08f, .932f, .53f, .13f, lilac, .18f);
            dot(at(.153f, .345f), .174f, ink, .18f);
            dot(at(.153f, .345f), .102f, lilac, .28f);
            dot(at(.153f, .345f), .034f, lilac);
            label(!output.available ? tr(L"No audio output", L"لا يوجد مخرج صوت")
                                   : (output.raw <= .01f ? tr(L"Quiet", L"صامت") : tr(L"System audio", L"صوت النظام")),
                  .61f, .24f, .69f, .22f, 23, ink);
            if (output.available)
                for (int i = 0; i < 34; ++i) {
                    float ht = std::max(.02f, output.trail[i] * .23f);
                    bar(.301f + i * .0174f, .443f - ht / 2, .010f, ht, .008f, i < 17 ? blue : lilac);
                }
            for (int i = 0; i < 3; ++i) {
                float x = (i + .5f) / 3;
                actionPlate(c,W*(x-.127f),H*.665f,W*.254f,H*.252f,S*.099f,i==1?lilac:ink,i==1?.32f:.10f);
                label(i == 0 ? L"\uE892" : i == 1 ? L"\uE768" : L"\uE893", x, .794f, .244f, .23f, 18, ink, true);
            }
            break;
        }
        case Kind::terminal: {
            int tone = dark ? 0xff9160 : 0x9b350e;
            string key = alternate ? "ram" : "cpu";
            auto series = traces.find(key);
            label(alternate ? L"RAM" : L"CPU", .177f, .232f, .28f, .28f, 22, tone);
            label(pct(reference_faces::ratio(num(stats, key, -1))), .183f, .565f, .32f, .39f, 33, ink);
            label(tr(L"LIVE", L"مباشر"), .181f, .827f, .32f, .17f, 16, sub);
            bar(.37f, .12f, .58f, .76f, .09f, ink, .058f);
            for (int i = 1; i <= 4; ++i) {
                line(at(.40f, .14f + i * .14f), at(.92f, .14f + i * .14f), .005f, sub, .24f);
                line(at(.40f + i * .102f, .20f), at(.40f + i * .102f, .80f), .004f, sub, .18f);
            }
            if (series == traces.end() || series->second.empty()) {
                label(L"—", .655f, .48f, .43f, .40f, 31, sub);
            } else {
                const auto &history = series->second;
                D2D1_POINT_2F last{};
                for (int i = 0, n = static_cast<int>(history.size()); i < n; ++i) {
                    auto pos = at(.405f + .50f * i / std::max(1, n - 1), .772f - .52f * std::clamp(history[i] / 100.f, 0.f, 1.f));
                    line(at(pos.x / W, .764f), pos, .005f, tone, .35f);
                    if (i) line(last, pos, .012f, tone);
                    if (i + 1 == n) dot(pos, .018f, tone);
                    last = pos;
                }
            }
            break;
        }
        default: break;
        }
