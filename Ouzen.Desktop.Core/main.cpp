#include "../Ouzen.Desktop.IPC/Server.hpp"
#include "../Ouzen.Desktop.Wallpapers/Desktop.hpp"
#include "../Ouzen.Desktop.Organizer/PecoOrganizer.hpp"
#include "../Ouzen.Desktop.Organizer/Shell.hpp"
#include "../Ouzen.Desktop.Organizer/Shortcut.hpp"
#include "../Ouzen.Desktop.Profiles/WorkspaceRuntime.hpp"
#include "../Ouzen.Desktop.Widgets/Surface.hpp"
#include "../Ouzen.Desktop.NexusDock/NexusEngine.hpp"
#include "TrayStyle.hpp"
#include "../Ouzen.Desktop.Updater/GitHub.hpp"

namespace ouzen {
NOTIFYICONDATAW tray{sizeof(tray)};
UINT explorerMessage = 0;
uint64_t wakeUntil = 0;
bool modal = false;
int heartbeat = 0;
int lastTimeAppearancePhase = 0;
bool trayInstalled = false;
constexpr UINT_PTR TrayRetryTimer = 87;
void installTray() {
    tray.hWnd = host;
    tray.uID = 1;
    tray.uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP;
    tray.uCallbackMessage = TrayMsg;
    tray.hIcon = (HICON)LoadImageW(instance, MAKEINTRESOURCEW(1), IMAGE_ICON, GetSystemMetrics(SM_CXSMICON),
                                   GetSystemMetrics(SM_CYSMICON), LR_SHARED);
    wcscpy_s(tray.szTip, L"Ouzen Desktop 1.15.0");
    trayInstalled = Shell_NotifyIconW(NIM_ADD, &tray) || Shell_NotifyIconW(NIM_MODIFY, &tray);
    if (trayInstalled) {
        KillTimer(host, TrayRetryTimer);
        updates::notify(tray,true);
    } else
        SetTimer(host, TrayRetryTimer, 5000, nullptr);
}
inline bool measuring() {
    const J &nx = get(state, "nexus");
    return metricWant("cpu") || metricWant("ram") || metricWant("battery") || metricWant("gpu") || metricWant("network") || metricWant("disk") ||
           metricWant("storage") || metricWant("rings") || metricWant("dial") || metricWant("trace") || metricWant("stream") || metricWant("instrument") || metricWant("terminaltrace") || metricWant("ref_island_cpu") || metricWant("ref_ram_grid") || metricWant("ref_net_grid") || metricWant("ref_battery_island") || metricWant("soft_battery_pill") || metricWant("soft_resource_dial") ||
           nexus::wantsMetric(nx, "cpu") || nexus::wantsMetric(nx, "ram") || nexus::wantsMetric(nx, "net") || nexus::wantsMetric(nx, "disk") || nexus::wantsMetric(nx, "battery");
}
inline void updateTimers() {
    bool live = !walls::movies.empty();
    for (auto &entry : get(state, "walls"))
        if (video(str(entry, "path")))
            live = true;
    for (auto &entry : get(state, "custom"))
        if (str(entry, "name") == policy.profile && video(str(entry, "wall")))
            live = true;
    bool periodic = !nexus::docks.empty() ||
        std::any_of(panels::all.begin(), panels::all.end(), [](const auto &p) {
            return periodicPanel(p->item)||(panels::smartEnabled()&&liveFace(p->type));
        });
    bool needsVideo =
        live && !safe && !flag(state, "pause") && policy.base != "gaming" && policy.base != "battery";
    int period = cadence(state, policy, ctx.locked, needsVideo, periodic, wakeUntil != 0);
    if (period != heartbeat) {
        KillTimer(host, 1);
        if (period)
            SetTimer(host, 1, period, nullptr);
        heartbeat = period;
    }
    panels::pace();
    if ((!lastUI || ctx.locked) && (!metricWant("gpu") && !metricWant("rings") && !metricWant("instrument") && !metricWant("soft_resource_dial") && !metricWant("disk") && !nexus::wantsMetric(get(state, "nexus"), "disk")))
        metrics.close();
}
inline void refresh(bool force) {
    if (closing)
        return;
    ar = str(state, "lang") == "ar";
    environment();
    ctx.resumed = ticks() < wakeUntil;
    if (!ctx.resumed)
        wakeUntil = 0;
    auto before = policy;
    if(safe && organizer::active())organizer::requestStop();
    policy = workspace::policyFor();
    if (force || before.hideIcons != policy.hideIcons)
        shell::appearance(false);
    walls::apply(force);
    lastTimeAppearancePhase=timeAppearancePhase(state,ctx.minute,safe);
    panels::rebuild(force);
    nexus::rebuild(force);
    if (!nexus::docks.empty() && measuring()) {
        metrics.collect(false);
        nexus::modules::history.sample();
        for (auto &d : nexus::docks) {
            if (!d->hiddenBySpaceMode && d->hasLiveModules())
                d->paint();
        }
    }
    workspace::syncKeys();
    updateTimers();
    updates::schedule();
    if(!updates::enabled() && !updates::manual)updates::stop();
    updates::notify(tray,trayInstalled);
}
void heartbeatTick() {
    auto was = policy;
    environment();
    ctx.resumed = ticks() < wakeUntil;
    if (!ctx.resumed)
        wakeUntil = 0;
    policy = workspace::policyFor();
    if (was.profile != policy.profile || was.pause != policy.pause || was.hideWidgets != policy.hideWidgets ||
        was.hideDock != policy.hideDock || was.hideIcons != policy.hideIcons || was.low != policy.low ||
        lastTimeAppearancePhase!=timeAppearancePhase(state,ctx.minute,safe))
        refresh();
    panels::updateSmartDemand();
    if (measuring()&&panels::smartMetricsAllowed())
        metrics.collect(false);
    panels::tick();
    nexus::tick();
    updateTimers();
    int minutes = num(state, "interval", 0, 0, 10080);
    if (!policy.pause && minutes > 0 && !get(state, "playlist").empty() && walls::schedulePicture(ctx.minute).empty()) {
        if (!walls::deadline)
            walls::deadline = ticks() + minutes * 60000ull;
        if (ticks() >= walls::deadline) {
            walls::deadline = 0;
            walls::advance();
        }
    }
}
void commit(J changed,bool wallpaperIntent=false) {
    if (!valid(changed))
        throw std::runtime_error("Invalid settings");
    bool resetShell =
        num(state, "iconSize", 0) != num(changed, "iconSize", 0) || str(state, "cursor") != str(changed, "cursor");
    if (get(state, "playlist") != get(changed, "playlist") ||
        num(state, "interval", 0) != num(changed, "interval", 0))
        walls::deadline = 0;
    state.swap(changed);
    try {
        saveState();
    } catch (...) {
        state.swap(changed);
        throw;
    }
    lastError.clear();
    if(wallpaperIntent)walls::invalidate();
    refresh();
    if(wallpaperIntent&&lastError.empty()&&walls::effectiveConfig()!=get(state,"walls"))
        logError(ar?"حُفظ الاختيار؛ الخلفية التلقائية أو خلفية الوضع الحالي لها الأولوية حاليًا.":
            "Choice saved. The active profile or scheduled wallpaper currently takes precedence.");
    // An enabled widget is saved even when a user's profile, clean workspace,
    // pause setting or safe mode intentionally suppresses it. Say why instead
    // of suggesting a desktop reload that cannot override that policy.
    if(lastError.empty())for(const auto& widget:get(state,"widgets")){
        if(!flag(widget,"enabled",true))continue;
        auto id=str(widget,"id");if(id.empty())continue;
        const auto& before=get(changed,"widgets");
        auto old=std::find_if(before.begin(),before.end(),[&](const auto& item){return str(item,"id")==id;});
        if(old!=before.end()&&flag(*old,"enabled",true))continue;
        if(safe||workspace::clean||policy.hideWidgets||policy.base=="minimal"||
            (!str(widget,"profile").empty()&&str(widget,"profile")!=policy.profile)){
            logError(ar?"حُفظ الويدجت، لكنه مخفي بسبب الوضع الحالي أو إعداد إخفاء الويدجت. فعّل عرضه من الإعدادات المناسبة.":
                "Widget saved, but the current profile or widget visibility setting hides it. Enable its display in the relevant settings.");
            break;
        }
    }
    if (resetShell)
        shell::appearance(false);
}
J response(const J &msg) {
    string cmd = str(msg, "cmd");
    if(cmd=="workspaceStatus") return workspace::status();
    if(cmd=="workspaceRetryKeys"){
        workspace::syncKeys(true);
        return workspace::status();
    }
    if(cmd=="workspaceClean"){
        const auto next=flag(msg,"value");
        if(workspace::clean!=next){
            workspace::clean=next;
            refresh(true);
            ++revision; // UI reads fresh state, but nothing is written to disk.
        }
        return workspace::status();
    }
    if (cmd == "release") {
        if(flag(msg,"check"))updates::start(true);
        else if(flag(msg,"open"))updates::requestStartup();
        return updates::status();
    }
    if (cmd == "exit")
        return J{{"ok", true}};
    if (cmd == "trayStatus")
        return J{{"available", trayInstalled}};
    if(cmd=="organizerStart"){
        if(safe)throw std::runtime_error("Leave safe mode before enabling organization");
        organizer::ensureStartable();
        // Restore only icons previously managed by Ouzen, before handing control to PecoFence.
        shell::icons(false,0);
        organizer::start();
        refresh(true);
    }else if(cmd=="organizerStop"){
        organizer::requestStop();
    }
    if (cmd == "shortcut") {
        shell::shortcut(msg);
        return J{{"ok", true}};
    }
    if (cmd == "livePreview")return panels::thumbnail(msg);
    if(cmd=="widgetDiagnostics"){
        auto targets=panels::diagnosticTargets();
        if(targets.empty() || safe || closing)
            throw std::runtime_error(ar?"أظهر ويدجت واحداً على الأقل على سطح المكتب قبل القياس.":"Show at least one widget on the desktop before measuring.");
        if(!panels::widget_diagnostics::open(targets))
            throw std::runtime_error(ar?"تعذّر فتح قياس الويدجت.":"Could not open the widget sample.");
        return J{{"ok",true}};
    }
    if(cmd=="smartPerformanceStatus")return panels::smartPerformanceStatus();
    if (cmd == "status") {
        J reply={{"revision", revision}, {"warning", lastError}, {"active", policy.profile}, {"safe", safe},
                 {"adaptivePressure",ctx.adaptivePressure},{"autoBatteryActive",ctx.autoBatteryActive}};
        // Only the organizer page requests this lifecycle read. It is independent
        // of persisted settings revisions and does not rebuild native surfaces.
        if(flag(msg,"includeOrganizer"))reply["organizer"]=organizer::status();
        return reply;
    }
    if (cmd == "idle") {
        KillTimer(host, 6);
        lastUI = 0;
        updateTimers();
        return J{{"ok", true}};
    }
    if (cmd == "metrics") {
        SetTimer(host, 6, 35000, nullptr);
        lastUI = ticks();
        environment();
        metrics.collect(true);
        updateTimers();
        return J{{"metrics", stats},     {"active", policy.profile}, {"paused", policy.pause},
                 {"revision", revision}, {"warning", lastError},     {"safe", safe}};
    }
    if (cmd == "save" || cmd == "reset" || cmd == "restore" || cmd == "safe") {
        if (num(msg, "revision", -1, 0, INT_MAX) != revision)
            throw std::runtime_error(ar ? "تغيّرت الإعدادات من سطح المكتب. حدّث الصفحة ثم أعد المحاولة."
                                        : "Settings changed on the desktop. Refresh and try again.");
        if (cmd == "save")
            commit(get(msg, "state"),flag(msg,"applyWallpaper"));
        if (cmd == "reset") {
            organizer::requestStop();
            safe = false;
            commit(initial());
            walls::restore();
            shell::appearance(true);
        }
        if (cmd == "restore") {
            organizer::requestStop();
            auto s = state;
            s["walls"] = J::object();
            s["interval"] = 0;
            s["changeStartup"] = false;
            s["cursor"] = "";
            s["iconSize"] = 0;
            s["hideIcons"] = false;
            s["organizerStartup"] = false;
            s["automatic"] = false;
            s["profile"] = "desktop";
            commit(s);
            walls::restore();
            shell::appearance(true);
        }
        if (cmd == "safe") {
            safe = flag(msg, "value");
            lastError.clear();
            refresh(true);
            ++revision;
        }
    } else if (cmd == "snapshot")
        return J{{"positions", shell::layout()}};
    else if (cmd == "arrange") {
        if(organizer::active())throw std::runtime_error("Stop the organizer before restoring a legacy icon layout.");
        auto &layout = get(msg, "positions");
        if (!layout.is_object())
            throw std::runtime_error("Layout");
        shell::layout(&layout);
    } else if (cmd == "undoLayout") {
        if(organizer::active())throw std::runtime_error("Stop the organizer before restoring a legacy icon layout.");
        J v = readJson(local / L"layout-undo.json");
        if (!v.is_object())
            throw std::runtime_error("No layout backup");
        shell::layout(&v);
    } else if (cmd == "reload") {
        lastError.clear();
        walls::monitors();
        refresh(true);
    } else if (cmd != "get" && cmd!="organizerStart" && cmd!="organizerStop")
        throw std::runtime_error("Unknown command");
    return J{{"revision", revision},
             {"state", state},
             {"safe", safe},
             {"active", policy.profile},
             {"displays", walls::monitorList()},
             {"trayAvailable", trayInstalled},
             {"organizer", organizer::status()},
             {"warning", lastError}};
}
void menu() {
    if (modal)
        return;
    modal = true;
    HMENU m = CreatePopupMenu(), profiles = CreatePopupMenu();
    auto add = [&](int id, const wchar_t *en, const wchar_t *arabic, bool checked = false) {
        AppendMenuW(m, MF_STRING | (checked ? MF_CHECKED : 0), id, tr(en, arabic));
    };
    add(1, L"Open Ouzen Desktop", L"فتح Ouzen Desktop");
    SetMenuDefaultItem(m, 1, FALSE);
    add(2, L"Change wallpaper", L"تغيير الخلفية");
    if (!get(state, "playlist").empty())
        add(3, L"Next wallpaper", L"الخلفية التالية");
    AppendMenuW(m, MF_SEPARATOR, 0, nullptr);
    add(4, L"Pause wallpapers", L"إيقاف الخلفيات المتحركة", flag(state, "pause"));
    add(5, L"Pause widgets", L"إيقاف الويدجت", flag(state, "pauseWidgets"));
    add(6, L"Hide Nexus Dock", L"إخفاء نيكسوس دوك", flag(state, "hideDock"));
    add(7, L"Hide desktop icons", L"إخفاء أيقونات سطح المكتب", flag(state, "hideIcons"));
    vector<string> names = {"desktop", "gaming", "work", "night", "anime", "minimal", "battery"};
    vector<wstring> labels =
        ar ? vector<wstring>{L"سطح المكتب", L"الألعاب", L"العمل", L"الليل", L"أنمي", L"البسيط", L"توفير البطارية"}
           : vector<wstring>{L"Desktop", L"Gaming", L"Work", L"Night", L"Anime", L"Minimal", L"Battery saver"};
    for (auto &c : get(state, "custom")) {
        names.push_back(str(c, "name"));
        labels.push_back(wide(c, "name"));
    }
    for (size_t i = 0; i < names.size(); i++)
        AppendMenuW(profiles, MF_STRING | (names[i] == policy.profile ? MF_CHECKED : 0), 100 + i,
                    labels[i].c_str());
    AppendMenuW(m, MF_POPUP, (UINT_PTR)profiles, tr(L"Profile", L"الوضع"));
    add(8, L"Automatic profiles", L"التبديل التلقائي", flag(state, "automatic", true));
    add(9, L"Safe mode", L"الوضع الآمن", safe);
    AppendMenuW(m, MF_SEPARATOR, 0, nullptr);
    add(10, L"Settings", L"الإعدادات");
    if(updates::enabled()&&updates::available()){
        const auto label=ws(updates::version(updates::newest))+tr(L" update available",L" تحديث متوفر");
        AppendMenuW(m,MF_STRING,13,label.c_str());
    }
    add(12, L"Temporary clean desktop", L"سطح مكتب نظيف مؤقتاً", workspace::clean);
    add(11, L"Exit Ouzen", L"خروج من أوزن");
    trayStyle::prepare(m,profiles,host,str(state,"appearance")=="light");
    POINT p{};
    GetCursorPos(&p);
    SetForegroundWindow(host);
    int id =
        TrackPopupMenu(m, TPM_RIGHTBUTTON | TPM_RETURNCMD | (ar ? TPM_LAYOUTRTL : 0), p.x, p.y, 0, host, nullptr);
    DestroyMenu(m);
    trayStyle::entries.clear();
    PostMessageW(host, WM_NULL, 0, 0);
    modal = false;
    if (id == 1 || id == 2 || id == 10 || id == 13)
        launchUI(id == 2 ? L"walls" : id == 10 || id == 13 ? L"settings" : L"");
    if (id == 3)
        walls::advance();
    if (id >= 4 && id <= 8) {
        auto s = state;
        string key = vector<string>{"pause", "pauseWidgets", "hideDock", "hideIcons", "automatic"}[id - 4];
        s[key] = !flag(s, key, id == 8);
        commit(s);
    }
    if (id == 9) {
        safe = !safe;
        refresh(true);
        ++revision;
    }
    if (id == 11 &&
        (!flag(state, "confirmExit", true) ||
         MessageBoxW(host, tr(L"Exit Ouzen? Still wallpapers will remain. Live wallpapers and temporary desktop changes will stop.",
                        L"الخروج من أوزن؟ ستبقى الخلفيات الثابتة، وتتوقف الخلفيات المتحركة وتُستعاد تغييرات سطح المكتب المؤقتة."),
                     L"Ouzen Desktop", MB_YESNO | MB_ICONQUESTION) == IDYES))
        PostMessageW(host, WM_CLOSE, 0, 0);
    if(id==12){
        workspace::clean=!workspace::clean;
        refresh(true);
        ++revision;
    }
    if (id >= 100 && id - 100 < (int)names.size()) {
        auto s = state;
        s["profile"] = names[id - 100];
        s["automatic"] = false;
        commit(s);
    }
}
inline void shutdownApp() {
    if (closing)
        return;
    closing = true;
    workspace::unregisterKeys();
    updates::stop();
    ipc::finish();
    organizer::stopForExit();
    walls::cancelRetry();
    panels::clear();
    nexus::clear();
    // Still pictures are installed through Windows IDesktopWallpaper. Keep
    // that system-owned wallpaper (and our original-wallpaper backup) across
    // both explicit exit and WM_ENDSESSION. Only destroy live media surfaces.
    // The separate Restore/Reset commands still call walls::restore().
    try {
        walls::clear();
    } catch (std::exception &e) {
        logError(e.what());
    }
    shell::appearance(true);
    metrics.close();
    walls::desktop.Reset();
    KillTimer(host, TrayRetryTimer);
    Shell_NotifyIconW(NIM_DELETE, &tray);
    trayInstalled = false;
    WTSUnRegisterSessionNotification(host);
    DeleteFileW((local / L"running.lock").c_str());
    // Ask only this installation's UI to close when exiting via the tray.
    auto simple = FindWindowW(L"Ouzen.Desktop.Quick", nullptr);
    if (simple) {
        DWORD pid = 0;
        GetWindowThreadProcessId(simple, &pid);
        if (ipc::peer(pid, L"OuzenDesktop.exe"))
            PostMessageW(simple, WM_APP + 18, 0, 0);
    }
    HWND ui = FindWindowW(nullptr, L"Ouzen Desktop");
    if (ui) {
        DWORD id;
        GetWindowThreadProcessId(ui, &id);
        HANDLE p = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, FALSE, id);
        if (p) {
            wchar_t path[32768];
            DWORD n = 32768;
            if (QueryFullProcessImageNameW(p, 0, path, &n) &&
                !_wcsicmp(path, (folder / L"Ouzen.Desktop.UI.exe").c_str()))
                PostMessageW(ui, WM_CLOSE, 0, 0);
            CloseHandle(p);
        }
    }
}
LRESULT CALLBACK hostProc(HWND hwnd, UINT msg, WPARAM wp, LPARAM lp) {
    try {
        if (explorerMessage && msg == explorerMessage) {
            trayInstalled = false;
            installTray();
            SetTimer(hwnd, 3, 1100, nullptr);
            return 0;
        }
        switch (msg) {
        case WM_DRAWITEM:
            if (trayStyle::paint(reinterpret_cast<DRAWITEMSTRUCT*>(lp))) return TRUE;
            break;
        case WM_MEASUREITEM:
            if (trayStyle::measure(reinterpret_cast<MEASUREITEMSTRUCT*>(lp))) return TRUE;
            break;
        case WM_APP+733:
            menu();
            return 0;
        case TrayMsg:
            if(lp==NIN_BALLOONUSERCLICK && updates::enabled() && updates::available()) {
                launchUI(L"settings");
                return 0;
            }
            if (lp == WM_RBUTTONUP || lp == WM_CONTEXTMENU)
                menu();
            else if (lp == WM_LBUTTONDBLCLK)
                launchUI();
            return 0;
        case CmdMsg:
            ipc::dispatch(response);
            return 0;
        case WM_HOTKEY:
            if (nexus::handleHotkey(wp))
                return 0;
            if(workspace::registered && !ctx.locked && !safe &&
                (wp==workspace::PrevHotkey || wp==workspace::NextHotkey)){
                auto next=state;
                next["profile"]=workspace::adjacentProfile(state,policy.profile,wp==workspace::NextHotkey);
                next["automatic"]=false;
                commit(next);
            }
            return 0;
        case ReloadMsg:
            refresh();
            return 0;
        case WM_TIMER:
            if (wp == TrayRetryTimer) {
                installTray();
                return 0;
            }
            if(wp==organizer::PollTimer && organizer::poll())refresh(true);
            if(wp==86)panels::animate();
            if(wp==nexus::AnimTimerId)nexus::animate();
            if(wp==nexus::PollTimerId)nexus::tick();
            if(wp==71)updates::timer();
            if(wp==72)updates::finish(tray,trayInstalled);
            if (wp == 1)
                heartbeatTick();
            if (wp == 2)
                walls::render();
            if(wp==walls::RetryTimer)walls::retry();
            if(wp==panels::InitialWidgetTimer)panels::retryInitialWidgets();
            if (wp == 3) {
                KillTimer(host, 3);
                walls::monitors();
                refresh(true);
            }
            if (wp == 4) {
                KillTimer(host, 4);
                panels::rebuild(true);
            }
            if (wp == 6) {
                KillTimer(host, 6);
                lastUI = 0;
                updateTimers();
            }
            if (wp == 5)
                panels::tick(true);
            return 0;
        case WM_WTSSESSION_CHANGE:
            if (wp == WTS_SESSION_LOCK || wp == WTS_SESSION_UNLOCK) {
                ctx.locked = wp == WTS_SESSION_LOCK;
                refresh();
            }
            return 0;
        case WM_DISPLAYCHANGE:
        case WM_DPICHANGED:
            SetTimer(hwnd, 3, 800, nullptr);
            return 0;
        case WM_SETTINGCHANGE:
            if (wp == SPI_SETWORKAREA)
                SetTimer(hwnd, 3, 500, nullptr);
            else
                panels::refreshWidgetTheme();
            return 0;
        case WM_THEMECHANGED:
        case WM_SYSCOLORCHANGE:
            panels::refreshWidgetTheme();
            return 0;
        case WM_POWERBROADCAST:
            if (wp == PBT_APMSUSPEND) {
                ctx.locked = true;
                refresh();
            }
            if (wp == PBT_APMRESUMEAUTOMATIC || wp == PBT_APMRESUMESUSPEND) {
                wakeUntil = ticks() + 60000;
                ctx.locked = false;
                SetTimer(hwnd, 3, 900, nullptr);
            }
            if (wp == PBT_APMPOWERSTATUSCHANGE)
                refresh();
            return TRUE;
        case WM_QUERYENDSESSION:
            return TRUE;
        case WM_ENDSESSION:
            if (!wp)
                return 0;
            [[fallthrough]];
        case WM_CLOSE:
            if (panels::menuDepth || modal) {
                EndMenu();
                PostMessageW(hwnd, WM_CLOSE, 0, 0);
                return 0;
            }
            shutdownApp();
            DestroyWindow(hwnd);
            return 0;
        case WM_DESTROY:
            PostQuitMessage(0);
            return 0;
        }
    } catch (const std::exception &e) {
        logError(e.what());
    }
    return DefWindowProcW(hwnd, msg, wp, lp);
}
int run(PWSTR args) {
    loadState();
    safe = safe || existsFile((local / L"running.lock").wstring()) || wcsstr(args, L"--safe");
    writeJson(local / L"running.lock", J{{"pid", GetCurrentProcessId()}});
    WNDCLASSW c{};
    c.hInstance = instance;
    c.hCursor = LoadCursorW(nullptr, IDC_ARROW);
    c.lpszClassName = L"OuzenPanel";
    c.lpfnWndProc = panels::proc;
    RegisterClassW(&c);
    c.lpfnWndProc = hostProc;
    c.lpszClassName = L"Ouzen.Desktop.Engine";
    RegisterClassW(&c);
    host = CreateWindowExW(WS_EX_TOOLWINDOW, c.lpszClassName, L"Ouzen Engine", WS_POPUP, 0, 0, 1, 1, nullptr,
                           nullptr, instance, nullptr);
    if (!host)
        throw std::runtime_error("Engine window");
    explorerMessage = RegisterWindowMessageW(L"TaskbarCreated");
    WTSRegisterSessionNotification(host, NOTIFY_FOR_THIS_SESSION);
    installTray();
    walls::monitors();
    if(!safe&&flag(state,"organizerStartup")){
        try{
            organizer::ensureStartable();
            shell::icons(false,0);
            organizer::start(false);
        }catch(const std::exception& e){logError(e.what());}
    }
    SYSTEMTIME startupClock{};GetLocalTime(&startupClock);
    if (!safe && flag(state, "changeStartup") && wcsstr(args, L"--startup") &&
        walls::schedulePicture(startupClock.wHour*60+startupClock.wMinute).empty())
        walls::advance();
    refresh(true);
    updates::init();
    ipc::start();
    // No hidden login engine without a usable notification icon. Retry
    // registration while Explorer starts, and expose the interface meanwhile.
    if (!wcsstr(args, L"--background") && (!wcsstr(args, L"--startup") || !flag(state, "minimized", true) || !trayInstalled))
        launchUI();
    MSG msg{};
    while (GetMessageW(&msg, nullptr, 0, 0) > 0) {
        if (panels::quickedit::dispatch(msg)||panels::widget_diagnostics::dispatch(msg)) continue;
        TranslateMessage(&msg);
        DispatchMessageW(&msg);
    }
    shutdownApp();
    return 0;
}
} // namespace ouzen
int WINAPI wWinMain(HINSTANCE h, HINSTANCE, PWSTR args, int) {
    using namespace ouzen;
    instance = h;
    SetDefaultDllDirectories(LOAD_LIBRARY_SEARCH_SYSTEM32 | LOAD_LIBRARY_SEARCH_APPLICATION_DIR);
    if(!wcscmp(args,L"--release-check")) {
        try{return static_cast<int>(updates::query());}catch(...){return 1;}
    }
    SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
    if (FAILED(CoInitializeEx(nullptr, COINIT_APARTMENTTHREADED)))
        return 2;
    int result = 0;
    try {
        auto mutexName = L"Local\\" + ipc::name();
        auto mutex = CreateMutexW(nullptr, TRUE, mutexName.c_str());
        if (!mutex)
            throw std::runtime_error("Engine lock");
        if (GetLastError() == ERROR_ALREADY_EXISTS) {
            if(wcsstr(args,L"--safe"))MessageBoxW(nullptr,L"Exit Ouzen completely from its tray icon, then start Safe mode again.\nأغلق أوزن بالكامل من أيقونته بجوار الساعة ثم أعد فتح الوضع الآمن.",L"Ouzen Desktop",MB_ICONINFORMATION);
            if (mutex)
                CloseHandle(mutex);
            CoUninitialize();
            return 0;
        }
        result = run(args);
        ReleaseMutex(mutex);
        CloseHandle(mutex);
    } catch (const std::exception &e) {
        if (!local.empty())
            logError(e.what());
        if (host)
            shutdownApp();
        if (!wcsstr(args, L"--background"))
            MessageBoxW(nullptr, ws(e.what()).c_str(), L"Ouzen Desktop", MB_ICONERROR);
        result = 3;
    }
    CoUninitialize();
    return result;
}
