#pragma once
#include <nlohmann/json.hpp>
#include <algorithm>
#include <cctype>
#include <set>
#include <string>
#include <vector>
#include "ReferenceFaces.hpp"
#include "ArabicFaces.hpp"
#include "CollectionFaces.hpp"
#include "../Ouzen.Desktop.Widgets/StudioLayout.hpp"
#include "../Ouzen.Desktop.NexusDock/NexusModel.hpp"

namespace ouzen {
using J = nlohmann::json;
using std::string;
using std::vector;
inline string str(const J &v, const string &key, string fallback = "") {
    auto i = v.find(key);
    return i != v.end() && i->is_string() ? i->get<string>() : fallback;
}
inline int num(const J &v, const string &key, int fallback, int low = -100000, int high = 100000) {
    auto i = v.find(key);
    if (i == v.end() || !i->is_number())
        return fallback;
    return int(std::clamp(i->get<double>(), double(low), double(high)));
}
inline bool flag(const J &v, const string &key, bool fallback = false) {
    auto i = v.find(key);
    return i != v.end() && i->is_boolean() ? i->get<bool>() : fallback;
}
inline const J &get(const J &v, const string &key) {
    static const J empty = J::array();
    auto i = v.find(key);
    return i == v.end() ? empty : *i;
}
inline string lower(string s) {
    for (auto &c : s)
        if (c >= 'A' && c <= 'Z')
            c += 'a' - 'A';
    return s;
}
inline bool contains(const vector<string> &items, const string &item) {
    return std::find(items.begin(), items.end(), item) != items.end();
}
inline string extension(const string &file) {
    auto pos = file.find_last_of('.');
    return pos == string::npos ? "" : lower(file.substr(pos));
}
inline bool video(const string &file) {
    return contains({".mp4", ".mkv", ".webm"}, extension(file));
}
inline bool still(const string &file) {
    return contains({".jpg", ".jpeg", ".bmp", ".png", ".webp"}, extension(file));
}
inline bool media(const string &file) {
    return video(file) || still(file);
}
inline bool localPath(const string &p) {
    return p.size() >= 4 && p.size() < 32000 && std::isalpha((unsigned char)p[0]) && p[1] == ':' && p[2] == '\\' &&
           p.find(':', 2) == string::npos && p.find('\0') == string::npos;
}
inline bool valid(const J &s) {
    if (!s.is_object() || num(s, "schema", 0) != 1)
        return false;
    for (auto k : {"groups", "widgets", "rules", "docks", "custom", "playlist"}) {
        if (!s.contains(k))
            continue;
        if (!s[k].is_array())
            return false;
        for (const auto &a : s[k]) {
            if (string(k) == "playlist") {
                if (!a.is_string() || !media(a) || !localPath(a))
                    return false;
                continue;
            }
            if (!a.is_object())
                return false;
            if (a.contains("items")) {
                if (!a["items"].is_array())
                    return false;
                for (auto &i : a["items"])
                    if (!i.is_string())
                        return false;
            }
        }
    }
    if (s.contains("walls")) {
        if (!s["walls"].is_object())
            return false;
        for (auto &w : s["walls"]) {
            auto path = str(w, "path");
            if (!localPath(path) || !media(path))
                return false;
        }
    }
    if (s.contains("nexus") && !nexus::validConfig(s["nexus"]))
        return false;
    return true;
}
struct Context {
    bool full = false, battery = false, locked = false, resumed = false, game = false;
    int percent = -1, minute = 0;
    bool adaptivePressure=false, autoBatteryActive=false;
    std::set<string> apps;
};
inline bool matches(const J &rule, const Context &c) {
    if (!flag(rule, "enabled", true))
        return false;
    auto t = str(rule, "trigger");
    if (t == "fullscreen")
        return c.full;
    if (t == "game")
        return c.game;
    if (t == "battery")
        return c.battery;
    if (t == "ac")
        return !c.battery;
    if (t == "low")
        return c.battery && c.percent >= 0 && c.percent <= num(rule, "threshold", 20, 1, 100);
    if (t == "lock")
        return c.locked;
    if (t == "wake")
        return c.resumed;
    if (t == "app")
        return c.apps.count(lower(str(rule, "app")));
    if (t != "time")
        return false;
    int a = num(rule, "start", 1320, 0, 1439), b = num(rule, "end", 420, 0, 1439);
    return a <= b ? c.minute >= a && c.minute < b : c.minute >= a || c.minute < b;
}
inline string active(const J &state, const Context &c) {
    auto p = str(state, "profile", "desktop");
    int best = -1;
    if (!flag(state, "automatic", true))
        return p;
    for (auto &rule : get(state, "rules")) {
        int priority = num(rule, "priority", 50, 0, 999);
        if (priority > best && matches(rule, c)) {
            p = str(rule, "profile", "desktop");
            best = priority;
        }
    }
    return p;
}
struct Policy {
    string profile, base;
    bool pause, hideWidgets, hideDock, low, hideIcons;
    int frameLimit;
};
inline Policy compute(const J &s, const Context &c, bool safe) {
    auto profile = active(s, c), base = profile;
    for (auto &a : get(s, "custom"))
        if (str(a, "name") == profile)
            base = str(a, "base", "desktop");
    bool gaming = base == "gaming", low = base == "battery" || gaming || str(s, "quality") == "low" || c.autoBatteryActive;
    bool sleep = c.locked && flag(s, "pauseLock", true);
    return {profile,
            base,
            safe || sleep || gaming || base == "battery" || c.autoBatteryActive || flag(s, "pause") ||
                (c.full && flag(s, "pauseFull", true)) || (c.battery && flag(s, "pauseBattery", true)),
            safe || sleep || gaming || flag(s, "pauseWidgets"),
            safe || sleep || gaming || flag(s, "hideDock"),
            low,
            !safe && (flag(s, "hideIcons") || base == "minimal"),
            low               ? 15
            : base == "night" ? 24
                              : num(s, "limit", str(s, "quality") == "high" ? 60 : 30, 15, 60)};
}
// Timers are needed for changing data, user rules and time-based media only.
inline bool liveFace(const string &type){
    static const std::set<string> types={"rings","dial","trace","stream","flip","orbit","solar","focus","water","cells","waves","player"};
    return types.count(type)!=0 || reference_faces::kind(type) != reference_faces::Kind::none || arabic_faces::kind(type)!=arabic_faces::Kind::none || collection_faces::kind(type)!=collection_faces::Kind::none;
}
inline int animationPeriod(const Policy &p,bool reduced,bool battery,bool full,bool loud,bool audio,bool moving){
    if(p.hideWidgets||p.base=="minimal"||full||(!audio&&!moving))return 0;
    if(p.low||reduced)return audio?400:0;
    if(!moving&&!loud)return 160;
    return battery?83:p.frameLimit>=30?33:p.frameLimit>=24?42:67;
}
inline bool periodicPanel(const J &item) {
    const auto type = str(item, "type");
    if (type == "dock")
        return flag(item, "replaceBar") || flag(item, "showClock") || flag(item, "indicator", true) || flag(item, "running");
    if(contains({"time","ac"},str(item,"adaptiveWidget")))return true;
    if(type=="composition")return studio_layout::dynamic(item);
    if(auto face=collection_faces::kind(type);face!=collection_faces::Kind::none)return !collection_faces::fixed(face);
    static const std::set<string> fixed = {"zenplayer","water","compass","forecast","agenda","steps","group",    "text",    "notes", "todo", "photo",      "weather",
                                           "launcher", "actions", "media", "fps",  "temperature", "weeklyweather", "launchergroup"};
    return !fixed.count(type);
}
inline int timeAppearancePhase(const J &s,int minute,bool safe=false) {
    if(safe||minute<0||minute>1439||!flag(s,"automatic",true))return 0;
    const auto &schedule=get(s,"timeAppearance");
    if(!schedule.is_object()||!flag(schedule,"enabled")||!get(schedule,"start").is_number_integer()||
       !get(schedule,"end").is_number_integer())return 0;
    int a=num(schedule,"start",-1),b=num(schedule,"end",-1);
    if(a<0||a>1439||b<0||b>1439||a==b)return 0;
    return (a<b?minute>=a&&minute<b:minute>=a||minute<b)?2:1;
}
inline string timeAppearanceWallpaper(const J &s,int minute,bool safe=false) {
    int phase=timeAppearancePhase(s,minute,safe);
    if(!phase)return {};
    string path=str(get(get(s,"timeAppearance"),phase==2?"night":"day"),"wallpaper");
    return localPath(path)&&still(path)?path:string{};
}
inline int cadence(const J &s, const Policy &p, bool locked, bool animated, bool periodic, bool waking) {
    if (locked)
        return 0;
    const bool rules = flag(s, "automatic", true) && !get(s, "rules").empty();
    const bool slide = !p.pause && num(s, "interval", 0) > 0 && !get(s, "playlist").empty();
    if (!animated && !periodic && !rules && !slide && !waking)
        return flag(s,"adaptiveMotion")||flag(s,"autoBatterySaver")?2000:(timeAppearancePhase(s,0)?15000:0);
    return p.low ? 4000 : 1000;
}
inline int snap(int value, int unit) {
    return unit > 1 ? (value + (value < 0 ? -unit / 2 : unit / 2)) / unit * unit : value;
}
} // namespace ouzen
