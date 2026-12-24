#pragma once
#include "DesktopDockPolicy.hpp"
#include "DockIntelligence.hpp"
namespace ouzen::dock_features {
inline string labelMode(const J& dock){
    auto v=str(dock,"labelMode");return contains({"always","hover","hidden"},v)?v:flag(dock,"labels")?"always":"hidden";
}
inline bool reserveLabels(const J& dock){return labelMode(dock)!="hidden";}
inline bool showLabel(const J& dock,bool hot){auto v=labelMode(dock);return v=="always"||(v=="hover"&&hot);}
inline bool appPin(const string& p){return desktop_dock::pathCandidate(p)||p.starts_with("shell:AppsFolder\\");}
struct Folder {string id,name;vector<string> paths;};
template<class Equal> inline vector<Folder> folders(const J& dock,Equal equal){
    vector<Folder> result;vector<string> used;std::set<string> ids;
    const auto& entries=get(dock,"appFolders");const auto& pins=get(dock,"items");
    if(!entries.is_array()||!pins.is_array())return result;
    for(const auto& f:entries){
        if(result.size()>=12)break;
        const auto id=str(f,"id"),name=str(f,"name");
        if(id.empty()||id.size()>100||id.find_first_not_of("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-_")!=string::npos||name.empty()||name.size()>160||!ids.insert(id).second)continue;
        Folder v{id,name,{}};const auto& paths=get(f,"items");if(!paths.is_array())continue;
        for(const auto& p:paths){if(v.paths.size()>=20)break;if(!p.is_string())continue;auto path=p.get<string>();
            if(!appPin(path)||!desktop_dock::hasPath(pins,path,equal)||std::any_of(used.begin(),used.end(),[&](const auto& a){return equal(a,path);})||std::any_of(v.paths.begin(),v.paths.end(),[&](const auto& a){return equal(a,path);}))continue;
            v.paths.push_back(path);
        }
        if(v.paths.size()<2)continue;
        used.insert(used.end(),v.paths.begin(),v.paths.end());
        result.push_back(std::move(v));
    }
    return result;
}
// Drag reorder changes saved Ouzen favorites only. Preserve every unrelated
// shortcut and reject stale/ambiguous source snapshots; never edit Windows pins.
template<class Equal> inline bool reorder(J& current,const J& observed,int from,int to,Equal equal){
    auto& a=current["items"];
    if(!a.is_array()||!observed.is_array()||a!=observed||from<0||to<0||from==to||size_t(from)>=a.size()||size_t(to)>=a.size()||!a[from].is_string()||!a[to].is_string())return false;
    const auto moving=a[from].get<string>();if(std::count_if(a.begin(),a.end(),[&](const J& j){return j.is_string()&&equal(j.get<string>(),moving);})!=1)return false;
    J value=a[from];a.erase(a.begin()+from);a.insert(a.begin()+to,value);return true;
}
// A folder's members move as one block, preserving their saved order.
template<class Equal> inline bool reorderBlock(J& current,const J& observed,vector<int> from,int to,Equal equal){
    if(from.size()==1)return reorder(current,observed,from.front(),to,equal);
    auto& a=current["items"];
    if(!a.is_array()||!observed.is_array()||a!=observed||from.empty()||from.size()>20||to<0||size_t(to)>=a.size()||!a[to].is_string())return false;
    std::sort(from.begin(),from.end());if(std::adjacent_find(from.begin(),from.end())!=from.end()||from.front()<0||size_t(from.back())>=a.size()||std::binary_search(from.begin(),from.end(),to))return false;
    J moving=J::array(),rest=J::array();int insert=-1;for(size_t i=0;i<a.size();++i){
        if(std::binary_search(from.begin(),from.end(),int(i))){if(!a[i].is_string())return false;
            auto path=a[i].get<string>();if(std::count_if(a.begin(),a.end(),[&](const J& v){return v.is_string()&&equal(v.get<string>(),path);})!=1)return false;
            moving.push_back(a[i]);continue;}
        if(int(i)==to)insert=int(rest.size())+(from.front()<to?1:0);
        rest.push_back(a[i]);
    }
    if(insert<0)return false;
    for(auto& v:moving)rest.insert(rest.begin()+insert++,v);
    if(rest==a)return false;
    a=std::move(rest);
    return true;
}
inline bool transient(const dock_intelligence::Slot& slot){return slot.favoriteIndex<0&&!slot.imported&&slot.members.empty();}
inline bool matches(const std::wstring& text,const std::wstring& query){return query.empty()||dock_intelligence::fold(text).find(dock_intelligence::fold(query))!=std::wstring::npos;}
struct Progress {int percent=-1;string state;bool operator==(const Progress&)const=default;};
inline Progress progress(const J& data,uint32_t pid,uint64_t started,uint64_t fileAgeMilliseconds){
    if(fileAgeMilliseconds>15000||!data.is_object()||str(data,"operation")!="download"||!pid||!started)return {};
    const auto& p=get(data,"pid"),&s=get(data,"processStart"),&v=get(data,"percent");
    if(!p.is_number_unsigned()||!s.is_number_unsigned()||!v.is_number_integer()||p.get<uint64_t>()!=pid||s.get<uint64_t>()!=started||v<0||v>100)return {};
    auto state=str(data,"state","normal");if(!contains({"normal","paused","error"},state))return {};
    return {v.get<int>(),state};
}
}
