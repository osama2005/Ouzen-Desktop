#pragma once
#include "Rules.hpp"
namespace ouzen::workspace {
// An ephemeral visibility mask, independent of the persisted profile. It deliberately
// leaves OS desktop icons, wallpaper and all automatic/manual policy preferences alone.
inline Policy visiblePolicy(Policy p, bool clean) {
    if (clean) {
        p.hideWidgets = true;
        p.hideDock = true;
    }
    return p;
}
inline vector<string> profiles(const J &s) {
    vector<string> names={"desktop","gaming","work","night","anime","minimal","battery"};
    for(const auto &entry:get(s,"custom")){
        auto name=str(entry,"name");
        if(!name.empty() && !contains(names,name))names.push_back(name);
    }
    return names;
}
inline string adjacentProfile(const J &s,const string &current,bool forward){
    auto names=profiles(s);
    auto pos=std::find(names.begin(),names.end(),current);
    if(pos==names.end())return names.front();
    auto i=static_cast<size_t>(pos-names.begin());
    return names[(i+(forward?1:names.size()-1))%names.size()];
}
inline string hotkeyScheme(const J &s) {
    auto k=str(s,"workspaceHotkeys");
    return k=="arrows"||k=="function"?k:"off";
}
}
