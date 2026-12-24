#pragma once
#include <algorithm>
#include <cstdint>
#include <cwctype>
#include <string>
#include <vector>

namespace ouzen::dock_intelligence {
struct Running {
    std::uintptr_t handle=0;
    std::uint32_t pid=0;
    std::wstring exe,title,appLabel;
    bool active=false;
    std::uint32_t thread=0;
    std::uint64_t processStart=0;
    bool operator==(const Running&) const=default;
};
struct Slot {
    std::wstring file,label,matchExe;
    int favoriteIndex=-1;
    bool imported=false;
    std::vector<Running> windows;
    std::vector<Slot> members{};
    std::string folderId{};
    int progress=-1;std::string progressState{};
    bool operator==(const Slot&) const=default;
};
inline std::wstring fold(std::wstring s){
    for(auto& c:s)c=std::towlower(c);
    return s;
}
inline bool same(const std::wstring& a,const std::wstring& b){
    return !a.empty()&&!b.empty()&&fold(a)==fold(b);
}
// Favorites keep their exact order; discovered applications have a stable
// executable/handle order rather than changing order when foreground changes.
// Ungrouping adds each extra window separately; if running apps are hidden,
// favorites still retain matching window indicators and choices.
inline std::vector<Slot> makeSlots(std::vector<Slot> favorites,std::vector<Running> running,bool showRunning,bool group,size_t limit=80){
    std::sort(running.begin(),running.end(),[](const Running& a,const Running& b){
        auto x=fold(a.exe),y=fold(b.exe);
        if(x!=y)return x<y;
        if(a.handle!=b.handle)return a.handle<b.handle;
        if(a.pid!=b.pid)return a.pid<b.pid;
        if(a.active!=b.active)return a.active>b.active;
        return a.title<b.title;
    });
    std::vector<std::uintptr_t> seen;
    for(const auto& w:running){
        if(!w.handle||!w.pid||w.exe.empty()||std::find(seen.begin(),seen.end(),w.handle)!=seen.end())continue;
        seen.push_back(w.handle);
        auto slot=std::find_if(favorites.begin(),favorites.end(),[&](const Slot& s){
            return same(s.matchExe,w.exe)&&(group||!showRunning||s.windows.empty());
        });
        if(slot!=favorites.end()){
            slot->windows.push_back(w);
        }else if(showRunning&&favorites.size()<limit){
            favorites.push_back({w.exe,group?w.appLabel:w.title,w.exe,-1,false,{w}});
        }
    }
    return favorites;
}
inline std::wstring safeMenuLabel(std::wstring input){
    if(input.empty())input=L"—";
    if(input.size()>128){input.resize(128);input+=L"…";}
    std::wstring result;
    for(wchar_t c:input){
        if(c==L'&')result+=L"&&";
        else if(c==L'\r'||c==L'\n'||c==L'\t')result+=L' ';
        else result+=c;
    }
    return result;
}
inline int preferredWindow(const Slot& s){
    for(size_t i=0;i<s.windows.size();++i)if(s.windows[i].active)return int(i);
    return s.windows.empty()?-1:0;
}
} // namespace ouzen::dock_intelligence
