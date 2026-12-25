#include "Client.hpp"
#include "Routes.hpp"
#include <commdlg.h>
#include <array>
namespace ouzen::quick {
constexpr auto ClassName = L"Ouzen.Desktop.Quick";
constexpr UINT Done = WM_APP + 16, Route = WM_APP + 17, Stop = WM_APP + 18;
constexpr int PageCount = 6, W = 794, H = 520;
int fullRoute = -1, launchedRoute = -1;
uint64_t routeReadyDeadline=0;
int page = 0, dpi = 96, revisionNow = 0;
bool connected = false, busy = false, exitAfter = false, closingUI = false, waiting = false, modern = false;
bool trayAvailable = false;

std::thread worker;
J answer;
string failure;
wstring status, notice;
Handle readyEvent, full;
uint64_t deadline = 0;
HICON icon = nullptr;
HFONT regular = nullptr, bold = nullptr, title = nullptr;
HWND buttons[40]{};
struct Action {
    wstring label;
    std::function<void()> invoke;
};
vector<Action> actions;
const wchar_t *names[] = {L"Home", L"Wallpapers", L"Widgets", L"Dock & groups", L"Profiles", L"Settings"};
const wchar_t *arabic[] = {L"الرئيسية", L"الخلفيات", L"الويدجت", L"الشريط والملفات", L"الأوضاع", L"الإعدادات"};
const wchar_t *label(int i) {
    return ar ? arabic[i] : names[i];
}
int px(int n) {
    return MulDiv(n, dpi, 96);
}
void fonts();
void update();
void showFull();
void connect();
void quit();
void run(J request, bool start = false) {
    if (busy || closingUI)
        return;
    busy = true;
    notice.clear();
    update();
    try {
        worker = std::thread([req = std::move(request), start] {
            try {
                answer = ask(req, start);
            } catch (const std::exception &e) {
                failure = e.what();
                record("IPC: " + failure);
            }
            PostMessageW(host, Done, 0, 0);
        });
    } catch (...) {
        busy = false;
        throw;
    }
}
void connect() {
    run({{"cmd", "get"}}, true);
}
void finish() {
    if (worker.joinable())
        worker.join();
    busy = false;
    if (closingUI) {
        DestroyWindow(host);
        return;
    }
    if (!failure.empty()) {
        connected = false;
        exitAfter = false;
        notice = ws(failure);
        failure.clear();
    } else if (exitAfter) {
        DestroyWindow(host);
        return;
    } else if (answer.contains("state")) {
        if (!connected)
            record("Engine connected");
        connected = true;
        trayAvailable = flag(answer, "trayAvailable");
        state = std::move(answer["state"]);
        auto lang = str(state, "lang", ar ? "ar" : "en") == "ar";
        if (ar != lang) {
            ar = lang;
            fonts();
        }
        revisionNow = num(answer, "revision", 0, 0, INT_MAX);
        safe = flag(answer, "safe");
        notice = wide(answer, "warning");
        if (safe && notice.empty())
            notice = tr(L"Safe mode is on. Resume from Settings.", L"الوضع الآمن مفعّل. أوقفه من الإعدادات.");
    }
    answer.clear();
    update();
}
void save(J value,bool applyWallpaper=false) {
    J request={{"cmd","save"},{"state",std::move(value)},{"revision",revisionNow}};
    if(applyWallpaper)request["applyWallpaper"]=true;
    run(std::move(request));
}
bool confirm(const wchar_t *message) {
    return MessageBoxW(host, message, L"Ouzen Desktop",
                       MB_YESNO | MB_DEFBUTTON2 | MB_ICONQUESTION | (ar ? MB_RTLREADING | MB_RIGHT : 0)) == IDYES;
}
void quit() {
    if (busy || waiting)
        return;
    if (flag(state, "confirmExit", true) &&
        !confirm(tr(L"Exit Ouzen? Still wallpapers will remain. Live wallpapers and temporary desktop changes will stop.",
                    L"الخروج من أوزن؟ ستبقى الخلفيات الثابتة، وتتوقف الخلفيات المتحركة وتُستعاد تغييرات سطح المكتب المؤقتة.")))
        return;
    exitAfter = true;
    run({{"cmd", "exit"}});
}
void flip(const char *key, bool fallback = false) {
    auto s = state;
    s[key] = !flag(s, key, fallback);
    save(std::move(s));
}
void chooseProfile(string id) {
    auto s = state;
    s["profile"] = id;
    s["automatic"] = false;
    save(std::move(s));
}
wstring pick(bool wallpaper) {
    wchar_t name[32768] = {};
    OPENFILENAMEW o{sizeof(o)};
    o.hwndOwner = host;
    o.lpstrFile = name;
    o.nMaxFile = 32768;
    o.lpstrFilter = wallpaper ? L"Images & Video\0*.png;*.jpg;*.jpeg;*.bmp;*.webp;*.gif;*.mp4;*.webm;*.mkv\0\0"
                              : L"Files\0*.*\0\0";
    o.Flags = OFN_EXPLORER | OFN_FILEMUSTEXIST | OFN_PATHMUSTEXIST | OFN_NOCHANGEDIR | OFN_NODEREFERENCELINKS;
    if (!GetOpenFileNameW(&o))
        return {};
    auto value = utf(name);
    if (!localPath(value) || (wallpaper && !media(value)))
        throw std::runtime_error("Select a supported local file.");
    return name;
}
void chooseWall() {
    auto file = pick(true);
    if (file.empty())
        return;
    if (!confirm((wstring(tr(L"Use on all displays?\n", L"تعيين هذه الخلفية على كل الشاشات؟\n")) +
                  fs::path(file).filename().wstring())
                     .c_str()))
        return;
    auto s = state;
    s["walls"] = J{{"*",
                    {{"path", utf(file)},
                     {"source", utf(file)},
                     {"mode", "fill"},
                     {"fps", 30},
                     {"volume", 0},
                     {"loop", true}}}};
    s["interval"] = 0;
    save(std::move(s),true);
}
void removeWall() {
    if (!confirm(tr(L"Restore the original Windows wallpaper on all displays?",
                    L"استعادة خلفية ويندوز الأصلية لكل الشاشات؟")))
        return;
    auto s = state;
    s["walls"] = J::object();
    s["interval"] = 0;
    s["changeStartup"] = false;
    save(std::move(s));
}
void toggleWidget(const string &type, const wstring &name) {
    auto s = state;
    auto &list = s["widgets"];
    if (!list.is_array())
        list = J::array();
    for (auto &v : list)
        if (str(v, "id") == "quick-" + type) {
            bool on = !flag(v, "enabled", true);
            v["enabled"] = on;
            if (on)
                s["pauseWidgets"] = false;
            save(std::move(s));
            return;
        }
    int i = (int)list.size();
    list.push_back({{"type", type},
                    {"id", "quick-" + type},
                    {"name", utf(name)},
                    {"enabled", true},
                    {"size", type == "clock" ? 35 : 22},
                    {"x", 28 + 268 * (i / 4 % 3)},
                    {"y", 30 + 126 * (i % 4)},
                    {"width", 248},
                    {"height", 106}});
    s["pauseWidgets"] = false;
    save(std::move(s));
}
void shortcut(bool dock) {
    auto file = pick(false);
    if (file.empty())
        return;
    auto s = state;
    auto &list = s[dock ? "docks" : "groups"];
    if (!list.is_array())
        list = J::array();
    const string id = dock ? "quick-dock" : "quick-group";
    auto it = std::find_if(list.begin(), list.end(), [&](const J &item) { return str(item, "id") == id; });
    if (it == list.end()) {
        list.push_back({{"type", dock ? "dock" : "group"},
                        {"id", id},
                        {"name", ar ? "وصول سريع" : "Quick access"},
                        {"items", J::array()},
                        {"x", 70},
                        {"y", 80},
                        {"height", 220},
                        {"width", 300},
                        {"style", "modern"},
                        {"edge", 10}});
        it = list.end() - 1;
    }
    auto &links = (*it)["items"];
    if (!links.is_array())
        links = J::array();
    if (std::find(links.begin(), links.end(), utf(file)) == links.end())
        links.push_back(utf(file));
    (*it)["enabled"] = true;
    if (dock)
        s["hideDock"] = false;
    save(std::move(s));
}
void add(wstring text, std::function<void()> f) {
    actions.push_back({std::move(text), std::move(f)});
}
void build() {
    actions.clear();
    auto toggle = [](const char *key, const wchar_t *off, const wchar_t *on, bool def = false) {
        add(flag(state, key, def) ? on : off, [=] { flip(key, def); });
    };
    auto pause = [&] {
        toggle("pause", tr(L"Pause live wallpapers", L"إيقاف الخلفيات المتحركة"),
               tr(L"Resume live wallpapers", L"تشغيل الخلفيات المتحركة"));
    };
    auto go = [](int i) {
        page = i;
        update();
    };
    auto logs = [] {
        if (local.empty() ||
            (INT_PTR)ShellExecuteW(host, L"open", local.c_str(), nullptr, nullptr, SW_SHOWNORMAL) <= 32)
            MessageBoxW(host, local.c_str(), L"Ouzen Desktop", MB_ICONINFORMATION);
    };
    if (!connected) {
        if (!busy)
            add(tr(L"Reconnect to engine", L"إعادة الاتصال بالمحرّك"), connect);
        add(tr(L"Open diagnostic folder", L"فتح مجلد التشخيص"), logs);
        add(tr(L"Close window", L"إغلاق النافذة"), [] { PostMessageW(host, WM_CLOSE, 0, 0); });
        return;
    }
    if (page == 0) {
        add(tr(L"Choose a wallpaper", L"اختيار خلفية"), chooseWall);
        add(tr(L"Show or hide widgets", L"إظهار الويدجت أو إخفاؤها"), [=] { go(2); });
        add(tr(L"Change profile", L"تغيير الوضع"), [=] { go(4); });
        pause();
    } else if (page == 1) {
        add(tr(L"Choose image or video", L"اختيار صورة أو فيديو"), chooseWall);
        pause();
        toggle("pauseFull", tr(L"Enable pause in full screen", L"تفعيل الإيقاف عند ملء الشاشة"),
               tr(L"Disable pause in full screen", L"إلغاء الإيقاف عند ملء الشاشة"), true);
        toggle("pauseBattery", tr(L"Enable pause on battery", L"تفعيل الإيقاف على البطارية"),
               tr(L"Disable pause on battery", L"إلغاء الإيقاف على البطارية"), true);
        add(tr(L"Restore Windows wallpaper", L"استعادة خلفية ويندوز"), removeWall);
    } else if (page == 2) {
        auto widget = [](string type, wstring name) {
            bool on = false;
            for (auto &v : get(state, "widgets"))
                if (str(v, "id") == "quick-" + type)
                    on = flag(v, "enabled", true);
            add(name + (on ? tr(L"   ·   On", L"   ·   مفعّل") : tr(L"   ·   Off", L"   ·   متوقف")),
                [=] { toggleWidget(type, name); });
        };
        widget("clock", tr(L"Clock", L"الساعة"));
        widget("date", tr(L"Date", L"التاريخ"));
        widget("cpu", tr(L"CPU usage", L"استهلاك المعالج"));
        widget("ram", tr(L"Memory usage", L"استهلاك الذاكرة"));
        toggle("pauseWidgets", tr(L"Hide all widgets", L"إخفاء كل الويدجت"),
               tr(L"Show enabled widgets", L"إظهار الويدجت المفعّلة"));
    } else if (page == 3) {
        add(tr(L"Add a file to the quick dock", L"إضافة ملف إلى الشريط السريع"), [] { shortcut(true); });
        add(tr(L"Add a file to the quick group", L"إضافة ملف إلى مجموعة الوصول السريع"), [] { shortcut(false); });
        toggle("hideDock", tr(L"Hide docks", L"إخفاء أشرطة التطبيقات"),
               tr(L"Show docks", L"إظهار أشرطة التطبيقات"));
        toggle("hideIcons", tr(L"Hide desktop icons", L"إخفاء أيقونات سطح المكتب"),
               tr(L"Show desktop icons", L"إظهار أيقونات سطح المكتب"));
    } else if (page == 4) {
        auto profile = [](string id, wstring name) {
            auto active = str(state, "profile", "desktop") == id && !flag(state, "automatic", true);
            add(name + (active ? tr(L"   ·   Selected", L"   ·   محدد") : L""), [=] { chooseProfile(id); });
        };
        profile("desktop", tr(L"Desktop", L"سطح المكتب"));
        profile("minimal", tr(L"Minimal", L"بسيط"));
        profile("gaming", tr(L"Gaming", L"الألعاب"));
        profile("battery", tr(L"Battery saver", L"توفير البطارية"));
        toggle("automatic", tr(L"Enable automatic profiles", L"تفعيل التبديل التلقائي"),
               tr(L"Disable automatic profiles", L"إلغاء التبديل التلقائي"), true);
    } else {
        add(ar ? L"English" : L"العربية", [] {
            auto s = state;
            s["lang"] = ar ? "en" : "ar";
            save(std::move(s));
        });
        add(str(state, "quality") == "low" ? tr(L"Balanced performance  ·  30 FPS", L"أداء متوازن  ·  30 إطارًا")
                                           : tr(L"Use less power  ·  15 FPS", L"تقليل الاستهلاك  ·  15 إطارًا"),
            [] {
                auto s = state;
                bool low = str(s, "quality") != "low";
                s["quality"] = low ? "low" : "balanced";
                s["limit"] = low ? 15 : 30;
                s["rate"] = low ? 4 : 2;
                s["reduce"] = low;
                save(std::move(s));
            });
        add(safe ? tr(L"Leave safe mode", L"مغادرة الوضع الآمن") : tr(L"Enter safe mode", L"تشغيل الوضع الآمن"),
            [] { run({{"cmd", "safe"}, {"value", !safe}, {"revision", revisionNow}}); });
        add(tr(L"Open diagnostic folder", L"فتح مجلد التشخيص"), logs);
        add(tr(L"Exit Ouzen", L"خروج من أوزن"), quit);
    }
}
void fonts() {
    auto make = [](int points, int weight) {
        for (auto family : {L"Harmattan", L"Segoe UI", L"Tahoma", L"DejaVu Sans", L"Arial"}) {
            auto f =
                CreateFontW(-px(points), 0, 0, 0, weight, 0, 0, 0, ar ? ARABIC_CHARSET : DEFAULT_CHARSET,
                            OUT_DEFAULT_PRECIS, CLIP_DEFAULT_PRECIS, CLEARTYPE_QUALITY, DEFAULT_PITCH, family);
            if (!f)
                continue;
            if (!ar)
                return f;
            auto dc = GetDC(host);
            auto old = SelectObject(dc, f);
            WORD indices[4] = {};
            auto found = GetGlyphIndicesW(dc, L"عربي", 4, indices, GGI_MARK_NONEXISTING_GLYPHS);
            SelectObject(dc, old);
            ReleaseDC(host, dc);
            if (found == 4 && std::all_of(indices, indices + 4, [](WORD id) { return id != 0xffff && id != 0; }))
                return f;
            DeleteObject(f);
        }
        return CreateFontW(-px(points), 0, 0, 0, weight, 0, 0, 0, DEFAULT_CHARSET, OUT_DEFAULT_PRECIS,
                           CLIP_DEFAULT_PRECIS, CLEARTYPE_QUALITY, DEFAULT_PITCH, L"Segoe UI");
    };
    DeleteObject(regular);
    DeleteObject(bold);
    DeleteObject(title);
    regular = make(19, FW_NORMAL);
    bold = make(19, FW_SEMIBOLD);
    title = make(27, FW_SEMIBOLD);
}
// Quick remains the independent, low-resource native fallback. Its fixed
// brand palette does not read, write or replace the full editor's saved
// appearance. This is the same charcoal and actual #E8FF39 logo accent.
struct QuickColours {
    COLORREF bg, side, surface, pressedSurface, accent, pressedAccent, fg, muted, controlInk, disabledInk, onAccent, ok, warning;
};
constexpr QuickColours logoColours{
    RGB(23, 26, 27), RGB(24, 27, 29), RGB(46, 49, 51), RGB(64, 68, 70),
    RGB(232, 255, 57), RGB(205, 229, 46), RGB(245, 246, 241), RGB(188, 193, 190),
    RGB(245, 246, 241), RGB(188, 193, 190), RGB(21, 24, 20), RGB(54, 179, 126), RGB(240, 180, 76)
};
QuickColours quickColours() {
    // Owner-drawn controls retain their BUTTON roles, keyboard focus and
    // native high-contrast system colors; styling must never hide a command.
    HIGHCONTRASTW hc{};
    hc.cbSize = sizeof(hc);
    if (SystemParametersInfoW(SPI_GETHIGHCONTRAST, sizeof(hc), &hc, 0) && (hc.dwFlags & HCF_HIGHCONTRASTON)) {
        auto window = GetSysColor(COLOR_WINDOW);
        auto face = GetSysColor(COLOR_BTNFACE);
        auto text = GetSysColor(COLOR_WINDOWTEXT);
        auto selected = GetSysColor(COLOR_HIGHLIGHT);
        auto selectedText = GetSysColor(COLOR_HIGHLIGHTTEXT);
        return {window, window, face, face, selected, selected, text, text,
                GetSysColor(COLOR_BTNTEXT), GetSysColor(COLOR_GRAYTEXT), selectedText, text, text};
    }
    return logoColours;
}
RECT rect(int x, int y, int w, int h) {
    if (ar)
        x = W - x - w;
    return RECT{px(x), px(y), px(x + w), px(y + h)};
}
void fill(HDC dc, RECT r, COLORREF c) {
    SetDCBrushColor(dc, c);
    FillRect(dc, &r, (HBRUSH)GetStockObject(DC_BRUSH));
}
void drawText(HDC dc, RECT r, const wstring &text, HFONT font, COLORREF color, bool center = false,
              bool wrap = false) {
    SetBkMode(dc, TRANSPARENT);
    SetTextColor(dc, color);
    auto old = SelectObject(dc, font);
    DrawTextW(dc, text.c_str(), -1, &r,
              DT_END_ELLIPSIS | DT_NOPREFIX | (wrap ? DT_WORDBREAK : DT_SINGLELINE | DT_VCENTER) |
                  (center ? DT_CENTER
                   : ar   ? DT_RIGHT | DT_RTLREADING
                          : DT_LEFT));
    SelectObject(dc, old);
}
void paint(HDC dc) {
    const auto colors = quickColours();
    RECT area;
    GetClientRect(host, &area);
    fill(dc, area, colors.bg);
    fill(dc, rect(0, 0, 205, H), colors.side);
    auto ir = rect(17, 24, 34, 34);
    DrawIconEx(dc, ir.left, ir.top, icon, px(34), px(34), 0, nullptr, DI_NORMAL);
    drawText(dc, rect(60, 20, 140, 40), L"Ouzen Desktop", bold, colors.fg);
    drawText(dc, rect(22, 470, 168, 27), tr(L"Quick view  ·  1.13.0", L"واجهة خفيفة  ·  1.13.0"), regular, colors.muted);
    drawText(dc, rect(235, 20, 402, 45), label(page), title, colors.fg);
    auto c = connected ? colors.ok : colors.warning;
    drawText(dc, rect(622, 26, 142, 34),
             connected ? tr(L"Connected", L"متصل")
             : busy    ? tr(L"Connecting…", L"جارٍ الاتصال")
                       : tr(L"Offline", L"غير متصل"),
             regular, c, true);
    wstring captions[] = {
        tr(L"Quick access to your desktop controls", L"وصول سريع إلى أدوات سطح المكتب"),
        tr(L"These choices apply to all screens.", L"تُطبّق هذه الخيارات على كل الشاشات."),
        tr(L"Click to toggle a widget. Drag it on the desktop to move it.",
           L"اضغط للتبديل واسحب الويدجت على سطح المكتب لتغيير موضعها."),
        tr(L"Files stay in their original folders.", L"تبقى ملفاتك في مجلداتها الأصلية."),
        tr(L"Select a profile to switch to manual control.", L"اختيار وضع يوقف التبديل التلقائي."),
        tr(L"Language, performance and startup diagnostics", L"اللغة والأداء وتشخيص بدء التشغيل")};
    drawText(dc, rect(235, 65, 531, 38), captions[page], regular, colors.muted);
    wstring hint = waiting ? tr(L"Opening the full interface…", L"جارٍ فتح الواجهة الكاملة…")
                   : busy  ? tr(L"Working…", L"جارٍ التنفيذ…")
                           : notice;
    if (hint.empty())
        hint = tr(L"Use the tray icon to reopen Ouzen or exit completely.",
                  L"يمكنك إعادة الفتح أو الخروج بالكامل من الأيقونة بجوار الساعة.");
    drawText(dc, rect(235, 411, 531, 43), hint, regular,
             !waiting && !busy && !notice.empty() ? colors.warning : colors.muted, false, true);
}
void symbol(HDC dc, int id, RECT r, COLORREF color) {
    int x = ar ? r.right - px(33) : px(14), y = (r.bottom - px(20)) / 2;
    auto pen = CreatePen(PS_SOLID, std::max(1, px(1)), color);
    auto prev = SelectObject(dc, pen);
    auto brush = SelectObject(dc, GetStockObject(NULL_BRUSH));
    auto line = [&](int a, int b, int c, int d) {
        MoveToEx(dc, x + px(a), y + px(b), nullptr);
        LineTo(dc, x + px(c), y + px(d));
    };
    auto box = [&](int a, int b, int c, int d) {
        RoundRect(dc, x + px(a), y + px(b), x + px(c), y + px(d), px(3), px(3));
    };
    switch (id) {
    case 1:
        line(1, 9, 10, 1);
        line(10, 1, 19, 9);
        line(3, 8, 3, 18);
        line(3, 18, 17, 18);
        line(17, 18, 17, 8);
        box(8, 12, 13, 19);
        break;
    case 2:
        box(1, 2, 20, 18);
        line(2, 14, 8, 8);
        line(8, 8, 17, 17);
        line(13, 12, 16, 9);
        line(16, 9, 19, 12);
        Ellipse(dc, x + px(12), y + px(4), x + px(16), y + px(8));
        break;
    case 3:
        box(1, 1, 10, 9);
        box(12, 1, 20, 9);
        box(1, 11, 10, 19);
        box(12, 11, 20, 19);
        break;
    case 4:
        box(0, 5, 21, 16);
        for (int i = 4; i < 18; i += 6)
            line(i, 8, i, 13);
        break;
    case 5:
        Ellipse(dc, x + px(5), y + px(1), x + px(15), y + px(10));
        box(1, 12, 19, 19);
        break;
    case 6:
        line(1, 5, 5, 5);
        box(5, 3, 10, 8);
        line(10, 5, 19, 5);
        line(1, 14, 11, 14);
        box(11, 12, 16, 17);
        line(16, 14, 19, 14);
        break;
    }
    SelectObject(dc, prev);
    SelectObject(dc, brush);
    DeleteObject(pen);
}
void button(DRAWITEMSTRUCT *d) {
    int id = d->CtlID;
    auto dc = d->hDC;
    auto r = d->rcItem;
    wchar_t text[300];
    GetWindowTextW(d->hwndItem, text, 300);
    const auto colors = quickColours();
    bool nav = id < 10, selected = id == page + 1;
    bool press = (d->itemState & ODS_SELECTED) != 0;
    bool disabled = (d->itemState & ODS_DISABLED) != 0;
    bool highlighted = !disabled && (selected || id == 30);
    auto color = highlighted ? (press ? colors.pressedAccent : colors.accent)
                 : press && !disabled ? colors.pressedSurface
                 : nav ? colors.side : colors.surface;
    // Logo lime is intentionally bright; every selected/primary label and
    // selected icon uses dark ink, never white-on-lime.
    auto ink = highlighted ? colors.onAccent : disabled ? colors.disabledInk : nav ? colors.fg : colors.controlInk;
    fill(dc, r, nav ? colors.side : colors.bg);
    auto old = SelectObject(dc, GetStockObject(DC_BRUSH));
    auto pen = SelectObject(dc, GetStockObject(NULL_PEN));
    SetDCBrushColor(dc, color);
    RoundRect(dc, r.left, r.top, r.right, r.bottom, px(13), px(13));
    SelectObject(dc, old);
    SelectObject(dc, pen);
    if (selected) {
        auto strip = r;
        if (ar)
            strip.left = r.right - px(3);
        else
            strip.right = px(3);
        strip.top += px(9);
        strip.bottom -= px(9);
        fill(dc, strip, highlighted ? colors.onAccent : colors.accent);
    }
    if (d->itemState & ODS_FOCUS) {
        RECT k = r;
        InflateRect(&k, -px(3), -px(3));
        DrawFocusRect(dc, &k);
    }
    if (nav) {
        symbol(dc, id, r, highlighted ? colors.onAccent : colors.muted);
        if (ar)
            r.right -= px(32);
        else
            r.left += px(32);
    }
    InflateRect(&r, -px(14), 0);
    drawText(dc, r, text, selected || id == 30 ? bold : regular, ink,
             id >= 30);
}
void place(int id, const wstring &text, int x, int y, int w, int h, bool enabled) {
    auto &b = buttons[id];
    if (!b)
        b = CreateWindowExW(0, L"BUTTON", L"", WS_TABSTOP | WS_CHILD | BS_OWNERDRAW, 0, 0, 1, 1, host,
                            (HMENU)(INT_PTR)id, instance, nullptr);
    if (!b)
        throw std::runtime_error("Button creation");
    auto r = rect(x, y, w, h);
    wchar_t prevText[256]{};
    GetWindowTextW(b, prevText, 256);
    if (text != prevText)
        SetWindowTextW(b, text.c_str());
    RECT before{};
    GetWindowRect(b, &before);
    MapWindowPoints(HWND_DESKTOP, host, reinterpret_cast<POINT*>(&before), 2);
    if (!EqualRect(&r, &before))
        MoveWindow(b, r.left, r.top, r.right - r.left, r.bottom - r.top, FALSE);
    EnableWindow(b, enabled);
    ShowWindow(b, SW_SHOWNA);
}
void update() {
    build();
    for (int i = 0; i < PageCount; ++i)
        place(i + 1, label(i), 10, 87 + i * 52, 185, 44, true);
    for (int i = 0; i < 5; ++i) {
        if (i < (int)actions.size())
            place(10 + i, actions[i].label, 235, 115 + 58 * i, 530, 49, !busy && !waiting);
        else if (buttons[10 + i])
            ShowWindow(buttons[10 + i], SW_HIDE);
    }
    place(30, tr(L"Open full interface", L"فتح الواجهة الكاملة"), 235, 461, 320, 42, !waiting && !busy);
    place(31, tr(L"Refresh", L"تحديث"), 567, 461, 198, 42, !waiting && !busy);
    RedrawWindow(host, nullptr, nullptr, RDW_INVALIDATE | RDW_ALLCHILDREN | RDW_NOERASE);
}
bool focusFull(int route) {
    HWND h = FindWindowW(nullptr, L"Ouzen Desktop");
    DWORD pid = 0;
    if (!h || !IsWindowVisible(h) || !GetWindowThreadProcessId(h, &pid) ||
        !ipc::peer(pid, L"Ouzen.Desktop.UI.exe"))
        return false;
    if (IsIconic(h))
        ShowWindowAsync(h, SW_RESTORE);
    SetForegroundWindow(h);
    if (launcher_routes::valid(route)&&!PostMessageW(h, RegisterWindowMessageW(L"Ouzen.Desktop.Navigate.1"), WPARAM(route), 0))
        return false;
    return true;
}
void fallback(const string &why) {
    fullRoute = launchedRoute = -1;
    routeReadyDeadline=0;
    KillTimer(host, 1);
    waiting = false;
    readyEvent.reset();
    full.reset();
    record("WinUI unavailable: " + why);
    ShowWindow(host, SW_SHOWNORMAL);
    SetForegroundWindow(host);
    status = tr(L"Full interface unavailable. Quick view is ready. See Settings for logs.",
                L"تعذر فتح الواجهة الكاملة. يمكنك المتابعة هنا وفتح السجلات من الإعدادات.");
    if (!connected && !busy)
        connect();
    notice = status;
    if (connected)
        status.clear();
    update();
}
void showFull() {
    if (busy || waiting)
        return;
    status.clear();
    const int requested=launcher_routes::valid(fullRoute)?fullRoute:launcher_routes::fromQuick(page);
    if (focusFull(requested)) {
        DestroyWindow(host);
        return;
    }
    try {
        auto token = to_wstring(GetCurrentProcessId()) + L"." + to_wstring(ticks());
        auto key = L"Local\\Ouzen.Desktop.Ready." + token;
        readyEvent.reset(CreateEventW(nullptr, TRUE, FALSE, key.c_str()));
        if (!readyEvent.h || GetLastError() == ERROR_ALREADY_EXISTS)
            throw std::runtime_error("Ready event");
        startProcess(L"Ouzen.Desktop.UI.exe",
                     wstring(launcher_routes::name(requested)) + L" --ready=" + token, full);
        launchedRoute=requested;routeReadyDeadline=0;
        deadline = ticks() + 25000;
        waiting = true;
        if (!SetTimer(host, 1, 125, nullptr))
            throw std::runtime_error("Ready timer");
        update();
    } catch (const std::exception &e) {
        fallback(e.what());
    }
}
void dispatch(int id) {
    if (id >= 1 && id <= PageCount) {
        fullRoute = -1;
        page = id - 1;
        update();
        return;
    }
    if (busy || waiting)
        return;
    if (id == 30)
        showFull();
    else if (id == 31)
        connect();
    else if (id >= 10 && id < 10 + (int)actions.size()) {
        auto fn = actions[id - 10].invoke;
        fn();
    }
}
void resize(int x, int y) {
    RECT r{0, 0, px(W), px(H)};
    AdjustWindowRectExForDpi(&r, (DWORD)GetWindowLongPtrW(host, GWL_STYLE), FALSE, 0, dpi);
    int w = r.right - r.left, h = r.bottom - r.top;
    MONITORINFO info{sizeof(info)};
    GetMonitorInfoW(MonitorFromWindow(host, MONITOR_DEFAULTTONEAREST), &info);
    auto a = info.rcWork;
    if (x == CW_USEDEFAULT) {
        x = a.left + (a.right - a.left - w) / 2;
        y = a.top + (a.bottom - a.top - h) / 2;
    }
    x = std::clamp<int>(x, a.left, std::max<int>(a.left, a.right - w));
    y = std::clamp<int>(y, a.top, std::max<int>(a.top, a.bottom - h));
    SetWindowPos(host, nullptr, x, y, w, h,
                 SWP_NOACTIVATE | SWP_NOZORDER);
}
void scale(UINT newDpi) {
    MONITORINFO mi{sizeof(mi)};
    GetMonitorInfoW(MonitorFromWindow(host, MONITOR_DEFAULTTONEAREST), &mi);
    auto a = mi.rcWork;
    dpi = std::clamp<int>(
        std::min<int>(newDpi, std::min((a.right - a.left - 24) * 96 / W, (a.bottom - a.top - 90) * 96 / H)), 64,
        480);
    fonts();
}
LRESULT CALLBACK proc(HWND h, UINT m, WPARAM w, LPARAM l) {
    try {
        switch (m) {
        case WM_ERASEBKGND:
            return 1;
        case WM_SYSCOLORCHANGE:
        case WM_SETTINGCHANGE:
            if (host)
                RedrawWindow(host, nullptr, nullptr, RDW_INVALIDATE | RDW_ALLCHILDREN | RDW_NOERASE);
            break;
        case WM_PAINT: {
            PAINTSTRUCT ps;
            auto dc = BeginPaint(h, &ps);
            if (host)
                paint(dc);
            EndPaint(h, &ps);
            return 0;
        }
        case WM_DRAWITEM:
            button((DRAWITEMSTRUCT *)l);
            return TRUE;
        case WM_COMMAND:
            if (HIWORD(w) == BN_CLICKED && l)
                dispatch(LOWORD(w));
            return 0;
        case WM_DPICHANGED:
            if (host) {
                auto r = *(RECT *)l;
                scale(HIWORD(w));
                resize(r.left, r.top);
                update();
            }
            return 0;
        case WM_TIMER:
            if (w == 1 && waiting) {
                if (WaitForSingleObject(readyEvent.h, 0) == WAIT_OBJECT_0) {
                    // A second explicit full route may arrive during startup.
                    // The launched child received the first route. Deliver only
                    // the newer requested route to its actual exact-process
                    // window before releasing the launcher.
                    if(launcher_routes::valid(fullRoute)&&fullRoute!=launchedRoute){
                        if(!routeReadyDeadline)routeReadyDeadline=ticks()+2000;
                        if(!focusFull(fullRoute)){
                            if(ticks()>=routeReadyDeadline)fallback("pending navigation was not accepted");
                            return 0;
                        }
                        launchedRoute=fullRoute;
                    }
                    record("Full interface ready");
                    KillTimer(h, 1);
                    waiting = false;
                    DestroyWindow(h);
                } else if (WaitForSingleObject(full.h, 0) == WAIT_OBJECT_0) {
                    DWORD result = 0;
                    GetExitCodeProcess(full.h, &result);
                    fallback("exit " + code(result));
                } else if (ticks() > deadline)
                    fallback("startup timeout");
                else if (modern && ticks() + 19500 >= deadline && !IsWindowVisible(h)) {
                    ShowWindow(h, SW_SHOWNOACTIVATE);
                    UpdateWindow(h);
                    record("Showing progress while the editor loads");
                }
            }
            return 0;
        case Route: {
            // Wire route is the managed page index, not a Quick index.
            // Preserve the six Quick sections and use a safe fallback for
            // full-only routes if the managed UI cannot load.
            const auto requested=w<launcher_routes::Count?int(w):-1;
            const auto next=launcher_routes::pendingRoute(fullRoute,requested,waiting,l!=0);
            if(waiting&&!l)return 0;
            fullRoute=next;
            if(launcher_routes::valid(requested)){page=launcher_routes::toQuick(fullRoute);update();}
            if (l) showFull();
            return 0;
        }
        case Done:
            finish();
            if (!status.empty() && connected) {
                notice = status;
                status.clear();
                update();
            }
            return 0;
        case WM_CLOSE:
            if (!waiting && !busy && connected) {
                if (!flag(state, "tray", true)) {
                    quit();
                    return 0;
                }
                if (!trayAvailable && !confirm(tr(L"The notification icon may be unavailable. Close the interface anyway? You can reopen Ouzen from the Start menu.",
                                                  L"قد تكون أيقونة أوزن غير متاحة بجوار الساعة. هل تريد إغلاق الواجهة؟ يمكنك إعادة فتح أوزن من قائمة ابدأ.")))
                    return 0;
            }
            [[fallthrough]];
        case Stop:
            if (busy) {
                closingUI = true;
                ShowWindow(h, SW_HIDE);
            } else
                DestroyWindow(h);
            return 0;
        case WM_DESTROY:
            PostQuitMessage(0);
            return 0;
        }
    } catch (const std::exception &e) {
        record(e.what());
        notice = ws(e.what());
        InvalidateRect(h, nullptr, FALSE);
    }
    return DefWindowProcW(h, m, w, l);
}
int launch() {
    wchar_t file[32768];
    GetModuleFileNameW(nullptr, file, 32768);
    folder = fs::path(file).parent_path();
    for(auto face:{L"Harmattan-Regular.ttf",L"Harmattan-Bold.ttf"})
        AddFontResourceExW((folder/L"Assets"/L"Fonts"/face).c_str(),FR_PRIVATE,nullptr);
    ar = PRIMARYLANGID(GetUserDefaultUILanguage()) == LANG_ARABIC;
    PWSTR path = nullptr;
    if (SUCCEEDED(SHGetKnownFolderPath(FOLDERID_LocalAppData, 0, nullptr, &path))) {
        local = fs::path(path) / L"OuzenDesktop";
        CoTaskMemFree(path);
        std::error_code ec;
        fs::create_directories(local, ec);
    }
    OSVERSIONINFOW os{sizeof(os)};
    GetVersionExW(&os);
    int n = 0;
    auto args = CommandLineToArgvW(GetCommandLineW(), &n);
    int route = -1;
    bool quickOnly = false, fullOnly = false;
    for (int i = 1; i < n; i++) {
        const auto selected=launcher_routes::parse(args[i]);
        if(launcher_routes::valid(selected))route=selected;
        if (!wcscmp(args[i], L"--quick"))
            quickOnly = true;
        if (!wcscmp(args[i], L"--full"))
            fullOnly = true;

    }
    if (args)
        LocalFree(args);
    if (focusFull(route))
        return 0;
    fullRoute=route;
    page=launcher_routes::toQuick(route);
    const auto key = L"Local\\Ouzen.Desktop.Launcher." + ipc::sid();
    Handle guard(CreateMutexW(nullptr, TRUE, key.c_str()));
    auto err = GetLastError();
    if (!guard.h)
        throw std::runtime_error("Launcher lock " + code(err));
    if (err == ERROR_ALREADY_EXISTS) {
        HWND previous = nullptr;
        for (int k = 0; k < 40 && !previous; k++) {
            previous = FindWindowW(ClassName, nullptr);
            if (!previous)
                Sleep(50);
        }
        DWORD id = 0;
        if (!previous || !GetWindowThreadProcessId(previous, &id) || !ipc::peer(id, L"OuzenDesktop.exe"))
            throw std::runtime_error("Another copy of Ouzen is open. Close it first.");
        ShowWindowAsync(previous, SW_RESTORE);
        SetForegroundWindow(previous);
        PostMessageW(previous, Route, launcher_routes::valid(route)?WPARAM(route):WPARAM(-1), fullOnly || !quickOnly);
        return 0;
    }
    modern = fullOnly || !quickOnly;
    if (modern && route < 0)
        page = 0;
    record("1.13.0 x64 Windows build " + to_string(os.dwBuildNumber) + (modern ? " full" : " quick"));
    icon = LoadIconW(instance, MAKEINTRESOURCEW(1));
    WNDCLASSW wc{};
    wc.hInstance = instance;
    wc.lpszClassName = ClassName;
    wc.lpfnWndProc = proc;
    wc.hIcon = icon;
    wc.hCursor = LoadCursorW(nullptr, IDC_ARROW);
    if (!RegisterClassW(&wc))
        throw std::runtime_error("Window class " + code(GetLastError()));
    host = CreateWindowW(ClassName, L"Ouzen Desktop  |  Quick",
                         WS_MINIMIZEBOX | WS_CAPTION | WS_SYSMENU | WS_CLIPCHILDREN, CW_USEDEFAULT, CW_USEDEFAULT,
                         W, H, nullptr, nullptr, instance, nullptr);
    if (!host)
        throw std::runtime_error("Quick window " + code(GetLastError()));
    scale(GetDpiForWindow(host));
    resize(CW_USEDEFAULT, 0);
    update();
    if (modern) {
        showFull();
    } else {
        ShowWindow(host, SW_SHOWNORMAL);
        UpdateWindow(host);
        SetForegroundWindow(host);
        record("Quick window shown");
        connect();
    }
    MSG msg;
    while (GetMessageW(&msg, nullptr, 0, 0) > 0) {
        if (msg.message == WM_KEYDOWN && msg.wParam == VK_ESCAPE && page != 0) {
            dispatch(1);
            SetFocus(buttons[1]);
            continue;
        }
        if (msg.message == WM_KEYDOWN && GetKeyState(VK_CONTROL) < 0 && msg.wParam == VK_TAB) {
            const int delta = GetKeyState(VK_SHIFT) < 0 ? PageCount - 1 : 1;
            dispatch(1 + (page + delta) % PageCount);
            SetFocus(buttons[page + 1]);
            continue;
        }
        if (msg.message == WM_KEYDOWN && GetKeyState(VK_CONTROL) < 0 && msg.wParam >= '1' && msg.wParam <= '6') {
            dispatch(int(msg.wParam - '0'));
            SetFocus(buttons[page + 1]);
            continue;
        }
        if (msg.message == WM_KEYDOWN && msg.wParam == VK_F5) {
            dispatch(31);
            continue;
        }
        if (msg.message == WM_KEYDOWN && msg.wParam == VK_RETURN) {
            auto focused = GetFocus();
            if (focused && GetParent(focused) == host)
                SendMessageW(focused, BM_CLICK, 0, 0);
            continue;
        }
        if (!IsDialogMessageW(host, &msg)) {
            TranslateMessage(&msg);
            DispatchMessageW(&msg);
        }
    }
    if (worker.joinable())
        worker.join();
    DeleteObject(regular);
    DeleteObject(bold);
    DeleteObject(title);
    return 0;
}
} // namespace ouzen::quick
int WINAPI wWinMain(HINSTANCE h, HINSTANCE, LPWSTR, int) {
    using namespace ouzen;
    instance = h;
    SetDefaultDllDirectories(LOAD_LIBRARY_SEARCH_APPLICATION_DIR | LOAD_LIBRARY_SEARCH_SYSTEM32);
    auto hr = CoInitializeEx(nullptr, COINIT_APARTMENTTHREADED);
    int result = 1;
    try {
        result = quick::launch();
    } catch (const std::exception &e) {
        quick::record(e.what());
        MessageBoxW(nullptr, ws(e.what()).c_str(), L"Ouzen Desktop", MB_ICONERROR);
    }
    if (SUCCEEDED(hr))
        CoUninitialize();
    return result;
}
