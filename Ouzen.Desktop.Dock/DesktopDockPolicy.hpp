#pragma once
#include "../Ouzen.Desktop.Profiles/Rules.hpp"
#include <optional>
#include "ControlStrip.hpp"
#include <map>
#include <string_view>
namespace ouzen::desktop_dock {
inline bool onlyDesktop(const J& dock){return flag(dock,"desktopOnly",true);}
inline bool replacementRequested(const J& dock){return flag(dock,"replaceBar")&&!onlyDesktop(dock);}
enum class Foreground { unavailable, desktop, desktopDrag, taskbar, ordinary, ownEditor };
constexpr bool shouldShow(bool desktopOnly,Foreground fg,bool locked,bool shellAvailable){
    return !locked&&(!desktopOnly||(shellAvailable&&(fg==Foreground::desktop||fg==Foreground::desktopDrag)));
}
constexpr bool isShellDesktopClass(std::wstring_view name){return name==L"Progman"||name==L"WorkerW";}
constexpr bool isTaskbarClass(std::wstring_view name){return name==L"Shell_TrayWnd"||name==L"Shell_SecondaryTrayWnd";}
inline std::wstring clockText(int hour,int minute,bool twelve,bool rtl){
    auto two=[](int n){return(n<10?L"0":L"")+std::to_wstring(n);};
    hour=std::clamp(hour,0,23);minute=std::clamp(minute,0,59);
    int h=twelve?(hour%12==0?12:hour%12):hour;
    return two(h)+L":"+two(minute)+(twelve?(hour<12?(rtl?L" ص":L" AM"):(rtl?L" م":L" PM")):L"");
}
inline std::optional<size_t> find(const J& state,const string& id){
    if(id.empty())return {};
    auto& all=get(state,"docks");
    if(!all.is_array())return {};
    std::optional<size_t> match;
    for(size_t i=0;i<all.size();++i) if(str(all[i],"id")==id){
        if(match||str(all[i],"type")!="dock")return {};
        match=i;
    }
    return match;
}
inline bool color(const string& s){return s.empty()||(s.size()==7&&s[0]=='#'&&s.find_first_not_of("0123456789abcdefABCDEF",1)==string::npos);}
inline bool merge(J& state,const string& id,const J& changes){
    auto match=find(state,id);if(!match||!changes.is_object())return false;
    auto& prior=state["docks"][*match];if(!flag(prior,"enabled",true))return false;
    J next=prior;
    static const std::set<string> checks{"desktopOnly","capsule","border","shadow","zoom","running","groupRunning","indicator","labels","autohide","showClock","clock12","windowPreview","thumbnailPreview","separateRunning","quickSearch","showProgress","reorderDrag"};
    static const std::map<string,std::pair<int,int>> limits{{"icon",{16,128}},{"spacing",{4,48}},{"edge",{0,300}},{"radius",{0,90}},{"opacity",{12,100}}};
    for(auto it=changes.begin();it!=changes.end();++it){
        const auto& k=it.key();const auto& v=it.value();
        if(checks.count(k)){if(!v.is_boolean())return false;}
        else if(auto n=limits.find(k);n!=limits.end()){
            if(!v.is_number_integer()||v<n->second.first||v>n->second.second)return false;
        }else if(k=="style"){
            if(!v.is_string()||!contains({"modern","macOS","minimal","floating","transparent","glass","compact","rounded","classic","borderless","keycaps","ember","prism"},v.get<string>()))return false;
        }else if(k=="controlStrip"){
            if(!v.is_string()||!control_strip::valid(v.get<string>()))return false;
        }else if(k=="labelMode"){
            if(!v.is_string()||!contains({"always","hover","hidden"},v.get<string>()))return false;
        }else if(k=="side"){
            if(!v.is_string()||!contains({"bottom","top","left","right"},v.get<string>()))return false;
        }else if(k=="bg"||k=="fg"){
            if(!v.is_string()||!color(v.get<string>()))return false;
        }else return false; // no replacement activation, paths or unrelated state
        if((k=="bg"||k=="fg")&&v.get<string>().empty())next.erase(k);
        else next[k]=v;
    }
    // Direct native style selection receives the same preset as the main
    // gallery, unless the user also edited the independent color fields.
    auto requestedStyle=str(next,"style","modern");
    auto selectedFace=control_strip::face(requestedStyle);
    if(changes.contains("style")&&requestedStyle!=str(prior,"style","modern")&&selectedFace!=control_strip::Face::original){
        auto p=control_strip::palette(selectedFace);
        auto hex=[](int rgb){const char digits[]="0123456789ABCDEF";string out="#000000";for(int i=6;i>=1;--i){out[i]=digits[rgb&15];rgb>>=4;}return out;};
        if(!changes.contains("bg"))next["bg"]=hex(p.background);
        if(!changes.contains("fg"))next["fg"]=hex(p.foreground);
    }
    if(onlyDesktop(next))next["replaceBar"]=false;
    prior=std::move(next);return true;
}
// A shortcut may only be an ordinary local executable or local shell-link.
// Actual file attributes and non-resolving shell-link target are checked at
// the Windows boundary, never in this pure model.
inline bool pathCandidate(const string& path){
    if(!localPath(path)||path.find_first_of("\r\n\t")!=string::npos||
       !contains({".exe",".lnk"},extension(path)))return false;
    size_t start=3;
    for(size_t i=3;i<=path.size();++i)if(i==path.size()||path[i]=='\\'||path[i]=='/'){
        auto part=path.substr(start,i-start);start=i+1;
        if(part.empty()||part=="."||part==".."||part.back()==' '||part.back()=='.')return false;
    }
    return true;
}
template<class Equal> inline bool hasPath(const J& items,const string& path,Equal equal){
    if(path.empty()||!items.is_array())return false;
    for(auto& x:items)if(x.is_string()&&equal(x.get<string>(),path))return true;
    return false;
}
template<class Equal> inline void hidePath(J& dock,const string& path,Equal equal){
    if(!pathCandidate(path))return;
    auto& list=dock["excludedApps"];if(!list.is_array())list=J::array();
    if(list.size()<80&&!hasPath(list,path,equal))list.push_back(path);
}
template<class Equal> inline void unhide(J& dock,const string& path,const string& target,Equal equal){
    if(!pathCandidate(path))return;
    auto& list=dock["excludedApps"];if(!list.is_array())return;
    auto end=std::remove_if(list.begin(),list.end(),[&](const J& v){return v.is_string()&&
        (equal(v.get<string>(),path)||(!target.empty()&&equal(v.get<string>(),target)));});
    list.erase(end,list.end());
}
template<class Equal,class Resolve> inline bool addShortcut(J& dock,const string& path,const string& target,Equal equal,Resolve resolve){
    if(!pathCandidate(path)||!pathCandidate(target)||extension(target)!=".exe")return false;
    auto& items=dock["items"];if(!items.is_array())return false;
    bool duplicate=hasPath(items,path,equal);
    for(auto& x:items)if(!duplicate&&x.is_string()){
        auto existing=resolve(x.get<string>());if(!existing.empty()&&equal(existing,target))duplicate=true;
    }
    if(duplicate||items.size()>=80)return false;
    items.push_back(path);unhide(dock,path,target,equal);return true;
}
template<class Equal> inline bool removeShortcut(J& dock,int index,const string& observed,const string& target,Equal equal){
    auto& items=dock["items"];if(!items.is_array()||index<0||size_t(index)>=items.size()||!items[size_t(index)].is_string()||
        !equal(items[size_t(index)].get<string>(),observed))return false;
    items.erase(items.begin()+index);hidePath(dock,observed,equal);hidePath(dock,target,equal);return true;
}
} // namespace
