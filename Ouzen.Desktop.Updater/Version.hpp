#pragma once
#include "../Ouzen.Desktop.Profiles/Rules.hpp"
namespace ouzen::updates {
inline constexpr unsigned installed=1003000; // 1.3.0, each part in [0,999]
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
    return j.is_object() && !flag(j,"draft",true) && !flag(j,"prerelease",true) ? number(str(j,"tag_name")):0;
}
}
