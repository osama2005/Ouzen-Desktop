#pragma once
#include "../Ouzen.Desktop.SystemMonitor/Metrics.hpp"
#include "../Ouzen.Desktop.Wallpapers/Live.hpp"
#include <mmsystem.h>
namespace ouzen::panels {
inline wstring two(int x) {
    return (x < 10 ? L"0" : L"") + to_wstring(x);
}
inline wstring duration(uint64_t seconds) {
    return two(int(seconds / 3600)) + L":" + two(seconds / 60 % 60) + L":" + two(seconds % 60);
}
inline wstring dateString(SYSTEMTIME s, const wchar_t *format) {
    wchar_t text[128]{};
    GetDateFormatEx(ar ? L"ar-EG" : L"en-US", 0, &s, format, text, 128, nullptr);
    return text;
}
inline wstring value(const string &key, const wstring &suffix = L"") {
    if (!stats.contains(key) || !stats[key].is_number() || stats[key].get<double>() < 0)
        return L"—";
    return ws(stats[key].dump()) + suffix;
}
inline wstring rate(const string &key) {
    if (!stats.contains(key))
        return L"—";
    auto n = stats[key].get<uint64_t>();
    return n < 1048576 ? to_wstring(n / 1024) + L" KB/s"
                       : to_wstring(n * 10 / 1048576 / 10) + L"." + to_wstring(n * 10 / 1048576 % 10) + L" MB/s";
}
inline ComPtr<IAudioEndpointVolume> volume() {
    ComPtr<IMMDeviceEnumerator> e;
    ComPtr<IMMDevice> dev;
    ComPtr<IAudioEndpointVolume> v;
    if (good(CoCreateInstance(__uuidof(MMDeviceEnumerator), nullptr, CLSCTX_INPROC_SERVER, IID_PPV_ARGS(&e))) &&
        good(e->GetDefaultAudioEndpoint(eRender, eMultimedia, &dev)))
        dev->Activate(__uuidof(IAudioEndpointVolume), CLSCTX_INPROC_SERVER, nullptr, (void **)v.GetAddressOf());
    return v;
}
inline wstring calendar(SYSTEMTIME s) {
    auto month = dateString(s, L"MMMM yyyy");
    s.wDay = 1;
    FILETIME ft;
    SystemTimeToFileTime(&s, &ft);
    FileTimeToSystemTime(&ft, &s);
    wstring out = month + L"\n" + tr(L"Su Mo Tu We Th Fr Sa", L"ح  ن  ث  ر  خ  ج  س") + L"\n";
    int offset = s.wDayOfWeek;
    out.append(offset * 3, L' ');
    for (int i = 1; i <= 31; i++) {
        s.wDay = i;
        if (!SystemTimeToFileTime(&s, &ft))
            break;
        out += two(i);
        out += (i + offset) % 7 ? L" " : L"\n";
    }
    return out;
}
struct Clock {
    uint64_t started = 0, elapsed = 0;
    uint64_t ms() {
        return elapsed + (started ? ticks() - started : 0);
    }
    void toggle() {
        if (started) {
            elapsed = ms();
            started = 0;
        } else
            started = ticks();
    }
};
inline std::map<string, Clock> clocks;
inline wstring content(const J &item) {
    auto type = str(item, "type"), id = str(item, "id");
    SYSTEMTIME s{};
    GetLocalTime(&s);
    if (type == "world") {
        FILETIME ft;
        GetSystemTimeAsFileTime(&ft);
        ULARGE_INTEGER t{};
        t.LowPart = ft.dwLowDateTime;
        t.HighPart = ft.dwHighDateTime;
        t.QuadPart += int64_t(num(item, "offset", 0, -720, 840)) * 600000000LL;
        ft.dwLowDateTime = t.LowPart;
        ft.dwHighDateTime = t.HighPart;
        FileTimeToSystemTime(&ft, &s);
    }
    if (type == "clock" || type == "world")
        return two(s.wHour) + L":" + two(s.wMinute) + (flag(item, "seconds", true) ? L":" + two(s.wSecond) : L"");
    if (type == "date")
        return dateString(s, L"dddd, d MMMM yyyy");
    if (type == "calendar")
        return calendar(s);
    if (type == "cpu" || type == "gpu" || type == "ram" || type == "battery")
        return value(type, L"%");
    if (type == "network")
        return L"↓ " + rate("down") + L"\n↑ " + rate("up");
    if (type == "disk")
        return L"R  " + rate("read") + L"\nW  " + rate("write");
    if (type == "storage") {
        wstring result;
        for (auto &d : get(stats, "drives"))
            result += wide(d, "drive") + L"  " + ws(d["free"].dump()) + L" / " + ws(d["size"].dump()) + L" GB\n";
        return result;
    }
    if (type == "uptime")
        return duration(ticks() / 1000);
    if (type == "temperature" || type == "fps")
        return tr(L"No sensor", L"المصدر غير متاح");
    if (type == "media")
        return L"\uE892       \uE768       \uE893";
    if (type == "actions")
        return L"\uE72E       \uE713       \uE8B7";
    if (type == "music") {
        wchar_t result[128]{};
        mciSendStringW(L"status ouzenSong mode", result, 128, nullptr);
        return (wstring(result) == L"playing" ? L"II   " : L"▷   ") +
               fs::path(wide(item, "file")).stem().wstring();
    }
    if (type == "stopwatch" || type == "pomodoro") {
        auto &c = clocks[id];
        auto elapsed = c.ms() / 1000;
        if (type == "pomodoro") {
            auto length = num(item, "minutes", 25, 1, 180) * 60u;
            if (elapsed >= length) {
                if (c.started) {
                    c = {0, length * 1000ull};
                    MessageBeep(MB_OK);
                }
                return tr(L"Done", L"انتهى الوقت");
            }
            elapsed = length - elapsed;
        }
        return duration(elapsed);
    }
    if (type == "countdown" || type=="meeting") {
        int64_t t = _wtoi64(wide(item, "until").c_str());
        return duration(std::max<int64_t>(0, t - time(nullptr)));
    }
    if (type == "volume") {
        auto v = volume();
        float level = 0;
        if (v && good(v->GetMasterVolumeLevelScalar(&level)))
            return L"−     " + to_wstring(int(round(level * 100))) + L"%     +";
        return L"—";
    }
    if (type == "clipboard") {
        wstring text;
        if (OpenClipboard(host)) {
            HANDLE h = GetClipboardData(CF_UNICODETEXT);
            if (h) {
                auto p = (wchar_t *)GlobalLock(h);
                if (p) {
                    text.assign(p, wcsnlen(p, std::min<size_t>(GlobalSize(h) / 2, 160)));
                    GlobalUnlock(h);
                }
            }
            CloseClipboard();
        }
        return text;
    }
    if (type == "recycle") {
        SHQUERYRBINFO info{sizeof(info)};
        return good(SHQueryRecycleBinW(nullptr, &info))
                   ? to_wstring(info.i64NumItems) + L"   •   " + to_wstring(info.i64Size / 1048576) + L" MB"
                   : L"—";
    }
    if (type == "todo" || type == "notes" || type == "text" || type == "weather")
        return wide(item, "text");
    if (type == "launcher")
        return fs::path(wide(item, "file")).stem().wstring();
    return L"";
}
inline void press(J &item, int column, int line) {
    auto type = str(item, "type");
    if (type == "media") {
        int commands[] = {APPCOMMAND_MEDIA_PREVIOUSTRACK, APPCOMMAND_MEDIA_PLAY_PAUSE, APPCOMMAND_MEDIA_NEXTTRACK};
        DWORD_PTR unused;
        SendMessageTimeoutW(GetShellWindow(), WM_APPCOMMAND, (WPARAM)host, MAKELPARAM(0, commands[column]),
                            SMTO_ABORTIFHUNG, 300, &unused);
    } else if (type == "actions") {
        if (column == 0)
            LockWorkStation();
        else
            ShellExecuteW(nullptr, L"open", column == 1 ? L"ms-settings:" : L"explorer.exe", nullptr, nullptr,
                          SW_SHOW);
    } else if (type == "music") {
        auto file = str(item, "file");
        if (!localPath(file) || file.find('"') != string::npos || !contains({".wav", ".mp3"}, extension(file)))
            return;
        wchar_t result[128]{};
        mciSendStringW(L"status ouzenSong mode", result, 128, nullptr);
        static string current;
        if (file == current && wstring(result) == L"playing")
            mciSendStringW(L"pause ouzenSong", nullptr, 0, nullptr);
        else if (file == current && wstring(result) == L"paused")
            mciSendStringW(L"resume ouzenSong", nullptr, 0, nullptr);
        else {
            mciSendStringW(L"close ouzenSong", nullptr, 0, nullptr);
            if (mciSendStringW((L"open \"" + ws(file) + L"\" alias ouzenSong").c_str(), nullptr, 0, nullptr) ||
                mciSendStringW(L"play ouzenSong", nullptr, 0, nullptr))
                logError("MCI cannot play this file");
            current = file;
        }
    } else if (type == "volume") {
        auto v = volume();
        float level = 0;
        if (v && good(v->GetMasterVolumeLevelScalar(&level)))
            v->SetMasterVolumeLevelScalar(std::clamp(level + (column == 0 ? -.05f : .05f), 0.f, 1.f), nullptr);
    } else if (type == "launcher" || type == "photo")
        launch(wide(item, "file"));
    else if (type == "pomodoro" || type == "stopwatch")
        clocks[str(item, "id")].toggle();
    else if (type == "recycle")
        ShellExecuteW(nullptr, L"open", L"shell:RecycleBinFolder", nullptr, nullptr, SW_SHOW);
    else if (type == "todo" || type=="agenda") {
        string text = str(item, "text");
        size_t p = 0;
        for (int n = 0; n < line; n++) {
            p = text.find('\n', p);
            if (p == string::npos)
                return;
            ++p;
        }
        if (p >= text.size())
            return;
        if (text.compare(p, 4, "[x] ") == 0)
            text.erase(p, 4);
        else
            text.insert(p, "[x] ");
        item["text"] = text;
    } else if (type == "notes")
        launchUI(L"--full widgets");
}
} // namespace ouzen::panels
