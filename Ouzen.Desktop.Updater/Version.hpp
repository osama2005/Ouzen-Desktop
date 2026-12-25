#pragma once
#include "../Ouzen.Desktop.Profiles/Rules.hpp"
namespace ouzen::updates {
inline constexpr unsigned installed=1014000; // 1.14.0, each part in [0,999]
inline unsigned number(const string& tag) {
    size_t i=!tag.empty() && (tag[0]=='v'||tag[0]=='V') ? 1 : 0;
    unsigned result=0;
    for(int part=0;part<3;++part) {
        if(part && (i==tag.size() || tag[i++]!='.'))return 0;
        auto start=i;
        unsigned value=0;
        while(i<tag.size() && tag[i]>='0' && tag[i]<='9') {
            if(i-start>=3)return 0;
            value=value*10+tag[i++]-'0';
        }
        if(i==start || (i>start+1 && tag[start]=='0'))return 0;
        result=result*1000+value;
    }
    return i==tag.size()?result:0;
}
inline string version(unsigned n) {
    return std::to_string(n/1000000)+"."+std::to_string(n/1000%1000)+"."+std::to_string(n%1000);
}
inline unsigned stable(const J& j) {
    if(!j.is_object()||flag(j,"draft",true)||flag(j,"prerelease",true))return 0;
    const auto tag=str(j,"tag_name");
    const auto n=number(tag);
    return n && tag=="v"+version(n)?n:0;
}
// Do not announce a newer release before its exact official installer is
// uploaded and has the same metadata the consented download path validates.
inline bool installerReady(const J& j,unsigned n) {
    if(!n)return false;
    const auto name="OuzenDesktop-"+version(n)+"-x64-Setup.exe";
    const auto url="https://github.com/osama2005/Ouzen-Desktop/releases/download/v"+version(n)+"/"+name;
    const auto& assets=get(j,"assets");
    if(!assets.is_array())return false;
    bool found=false;
    for(const auto& asset:assets) {
        if(str(asset,"name")!=name)continue;
        const auto digest=str(asset,"digest");
        auto validHex=[](char ch){return (ch>='0'&&ch<='9')||(ch>='a'&&ch<='f')||(ch>='A'&&ch<='F');};
        if(found || str(asset,"state")!="uploaded" || str(asset,"browser_download_url")!=url ||
            !get(asset,"id").is_number_integer() || get(asset,"id").get<int64_t>()<=0 ||
            !get(asset,"size").is_number_integer() || get(asset,"size").get<int64_t>()<64 ||
            get(asset,"size").get<int64_t>()>512ll*1024*1024 ||
            digest.size()!=71 || digest.substr(0,7)!="sha256:" ||
            !std::all_of(digest.begin()+7,digest.end(),validHex))return false;
        found=true;
    }
    return found;
}
}
