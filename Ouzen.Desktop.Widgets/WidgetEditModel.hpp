#pragma once
#include "../Ouzen.Desktop.Profiles/Rules.hpp"
#include <optional>
#include <cstdint>
#include <string_view>
#include <utility>
#include <tuple>
#include <initializer_list>

namespace ouzen::widget_edit {
// Only the selected persistent widget may be edited. Transient profile widgets,
// stale identities and duplicates fail closed. No array index is trusted.
inline std::optional<size_t> find(const J& state, const string& id, const string& type) {
    if (id.empty() || type.empty()) return {};
    const auto& widgets = get(state, "widgets");
    if (!widgets.is_array()) return {};
    std::optional<size_t> result;
    for (size_t i = 0; i < widgets.size(); ++i) {
        if (str(widgets[i], "id") != id) continue;
        if (result || str(widgets[i], "type") != type) return {};
        result = i;
    }
    return result;
}
inline bool color(const string& s) {
    return s.empty() || (s.size() == 7 && s[0] == '#' &&
        s.find_first_not_of("0123456789abcdefABCDEF", 1) == string::npos);
}
inline std::optional<int> integer(std::wstring_view text, int lo, int hi) {
    size_t a = 0, b = text.size();
    while (a < b && (text[a] == L' ' || text[a] == L'\t')) ++a;
    while (b > a && (text[b-1] == L' ' || text[b-1] == L'\t')) --b;
    bool negative = a < b && (text[a] == L'-' || text[a] == L'\u2212');
    if (negative || (a < b && text[a] == L'+')) ++a;
    if (a == b) return {};
    int64_t n = 0;
    for (; a < b; ++a) {
        wchar_t c = text[a];
        int d = c >= L'0' && c <= L'9' ? c-L'0' :
                c >= 0x660 && c <= 0x669 ? c-0x660 :
                c >= 0x6f0 && c <= 0x6f9 ? c-0x6f0 : -1;
        if (d < 0) return {};
        n = n * 10 + d;
        if (n > 2147483648LL) return {};
    }
    n = negative ? -n : n;
    if (n < lo || n > hi) return {};
    return int(n);
}
// Apply explicit edits to the latest widget only. Colors may reset when the user explicitly changes the theme, but concurrent
// changes from the main app and untouched fields otherwise survive.
inline bool merge(J& state, const string& id, const string& type, const J& changes, const J& original) {
    auto match = find(state, id, type);
    if (!match || !changes.is_object()) return false;
    static const std::set<string> allowed{
        "widgetTheme","style","face","opacity","radius","island","title","border","shadow",
        "bg","fg","accent","name","width","height","x","y","locked","snap","autoGrid",
        "gridGap","gridMotion","smartSnap","controlStyle","menuStyle","arabicDigits","clock12","text","minutes","seconds","count","goal","amount","offset","until","font",
        "size","pad","refresh","screen","profile"
    };
    for (auto it = changes.begin(); it != changes.end(); ++it)
        if (!allowed.count(it.key())) return false;
    auto& widget = state["widgets"][*match];
    if (changes.contains("widgetTheme")) {
        const auto choice = str(changes,"widgetTheme");
        if (choice != "light" && choice != "dark" && choice != "system") return false;
    }
    for (const auto& bounds : std::initializer_list<std::tuple<const char*,int,int>>{
         {"opacity",12,100},{"radius",0,90},{"width",96,1600},{"height",52,1600},
         {"x",-8192,32768},{"y",-8192,32768},{"gridGap",0,64},{"minutes",1,180},
         {"count",0,999999},{"goal",1,999999},{"amount",0,20000},{"offset",-720,840},
         {"size",9,136},{"pad",0,50},{"refresh",1,3600}}) {
        auto [key, lo, hi] = bounds;
        if (changes.contains(key) && (!changes[key].is_number_integer() ||
              changes[key] < lo || changes[key] > hi)) return false;
    }
    if ((type == "water" || type=="ref_water_color") && changes.contains("goal") &&
        (changes["goal"] < 250 || changes["goal"] > 20000)) return false;
    for (auto key : {"island","title","border","shadow","locked","snap","autoGrid","gridMotion","smartSnap","seconds","arabicDigits","clock12"})
        if (changes.contains(key) && !changes[key].is_boolean()) return false;
    for (auto key : {"text","name","font","screen","profile","until"})
        if (changes.contains(key) && (!changes[key].is_string() ||
             str(changes,key).size() > (string(key) == "text" ? 64000u : 8192u))) return false;
    if (changes.contains("face") && !contains({"studio","dots","live"},str(changes,"face"))) return false;
    if(changes.contains("controlStyle")&&!contains({"original","round","soft","outline"},str(changes,"controlStyle")))return false;
    if(changes.contains("menuStyle")&&!contains({"full","compact","grouped"},str(changes,"menuStyle")))return false;
    if (changes.contains("style") && !contains({"minimal","classic","modern","transparent","glass","compact","outline","solid"},str(changes,"style"))) return false;
    for (auto k : {"bg","fg","accent"})
        if (changes.contains(k) && (!changes[k].is_string() || !color(str(changes,k)))) return false;
    J next = widget;
    if (changes.contains("widgetTheme")) {
        const auto choice = str(changes,"widgetTheme");
        if (choice != "system") next["night"] = choice == "dark";
        // A different theme resets old custom colors only if no other
        // editor has changed them since this editor was opened.
        for (auto key : {"bg","fg"})
            if (get(widget,key) == get(original,key)) next.erase(key);
    }
    for (auto it = changes.begin(); it != changes.end(); ++it) {
        if ((it.key() == "bg" || it.key() == "fg" || it.key() == "accent") && str(changes,it.key()).empty())
            next.erase(it.key());
        else
            next[it.key()] = it.value();
    }
    widget = std::move(next);
    return true;
}
} // namespace ouzen::widget_edit
