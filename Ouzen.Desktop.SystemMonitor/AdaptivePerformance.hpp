#pragma once
#include <algorithm>
#include <cstdint>
namespace ouzen::adaptive_performance {
struct Pressure {
    bool reduced=false;
    unsigned high=0,low=0;
    std::uint64_t at=0;
    void reset(){*this={};}
    // Ignore bursts and noisy readings; require three separated, valid samples.
    void observe(std::uint64_t now,int utilization){
        if(at&&now>=at&&now-at<1500)return;
        if(at&&(now<at||now-at>15000)){high=low=0;reduced=false;}
        at=now;
        if(utilization<0||utilization>100){high=low=0;reduced=false;return;}
        if(utilization>=85){low=0;high=std::min(3u,high+1);if(high==3)reduced=true;}
        else if(utilization<=65){high=0;low=std::min(3u,low+1);if(low==3)reduced=false;}
        else {high=low=0;}
    }
};
inline int systemUtilization(std::uint64_t total,std::uint64_t idle,std::uint64_t prevTotal,std::uint64_t prevIdle){
    if(!prevTotal||total<=prevTotal||idle<prevIdle||idle-prevIdle>total-prevTotal)return -1;
    return int(100.0*(1.0-double(idle-prevIdle)/double(total-prevTotal))+.5);
}
inline bool batterySaver(bool enabled,int source,int presence){return enabled&&source==0&&presence==1;}
inline double processCpu(std::uint64_t elapsed100ns,std::uint64_t process100ns,unsigned cpus){
    if(!elapsed100ns||!cpus)return -1;
    return std::clamp(100.0*double(process100ns)/double(elapsed100ns)/cpus,0.0,100.0);
}
}
