#pragma once
#include "../Ouzen.Desktop.Profiles/Rules.hpp"
#include <cstdint>
#include <utility>

namespace ouzen::adaptive_dock {
struct Look {
    string side;
    int icon, opacity;
    bool operator==(const Look&) const = default;
};
inline bool sideValid(const string& side) {
    return contains({"bottom","top","left","right"},side);
}
inline Look baseLook(const J& item) {
    auto side=str(item,"side","bottom");
    return {sideValid(side)?side:"bottom",num(item,"icon",38,16,128),num(item,"opacity",98,12,100)};
}
inline bool executable(const string& path) {
    return localPath(path)&&extension(path)==".exe"&&path.find_first_of("\r\n\t")==string::npos;
}
inline bool configured(const J& item) {
    // The replacement bar is required to remain opaque and at the original
    // primary taskbar edge. Never apply floating-dock overrides to it, even if
    // it fell back to a normal dock when Windows refused replacement.
    const auto& rules=get(item,"adaptiveRules");
    return flag(item,"adaptiveDock")&&!flag(item,"replaceBar")&&rules.is_array()&&!rules.empty()&&rules.size()<=12;
}
template<class Equal>
inline Look lookFor(const J& item,const string& foreground,Equal equal) {
    auto result=baseLook(item);
    if(!configured(item)||!executable(foreground))return result;
    for(const auto& rule:get(item,"adaptiveRules")){
        if(!rule.is_object())continue;
        const auto path=str(rule,"app");
        if(!flag(rule,"enabled",true)||!executable(path)||!equal(path,foreground))continue;
        auto side=str(rule,"side",result.side);
        return {sideValid(side)?side:result.side,
            num(rule,"icon",result.icon,16,128),num(rule,"opacity",result.opacity,12,100)};
    }
    return result;
}
// Two observations at least 240ms apart, with a bounded settling delay,
// so Alt+Tab and transitory shell menus do not cause repeated repositioning.
struct Foreground {
    string current, candidate;
    std::uint64_t changedAt=0;
    bool observe(string path,std::uint64_t now) {
        if(path!=candidate){candidate=std::move(path);changedAt=now;return false;}
        if(current==candidate||now<changedAt||now-changedAt<240)return false;
        current=candidate;return true;
    }
};
} // namespace ouzen::adaptive_dock
