#pragma once
#include <algorithm>
#include <cstdint>
#include <map>
#include <string>
#include <vector>

namespace ouzen::widget_render_stats {
struct Target {std::string id,name,type;int x=0,y=0;};
struct Row {Target target;uint32_t frames=0;uint64_t totalUs=0,maxUs=0;};
class Sample {
    std::map<std::string,Row> rows;
    bool enabled=false;
public:
    static constexpr size_t maxWidgets=128;
    static constexpr uint32_t maxFrames=20000;
    void start(const std::vector<Target>& widgets){
        rows.clear();
        for(const auto& t:widgets){
            if(rows.size()>=maxWidgets)break;
            if(!t.id.empty()) rows.try_emplace(t.id,Row{t});
        }
        enabled=true;
    }
    bool active() const {return enabled;}
    void stop(){enabled=false;}
    bool watching(const std::string& id)const {return enabled && rows.count(id)!=0;}
    void record(const std::string& id,uint64_t elapsedUs){
        if(!enabled)return;
        auto found=rows.find(id);
        if(found==rows.end() || found->second.frames>=maxFrames)return;
        auto& v=found->second;
        // Bounded, saturated sample: durations should be far below 60 seconds.
        elapsedUs=std::min<uint64_t>(elapsedUs,60000000ULL);
        ++v.frames;v.totalUs+=elapsedUs;v.maxUs=std::max(v.maxUs,elapsedUs);
    }
    std::vector<Row> ranked() const {
        std::vector<Row> result;
        for(const auto& entry:rows)result.push_back(entry.second);
        std::stable_sort(result.begin(),result.end(),[](const Row& a,const Row& b){return a.totalUs>b.totalUs;});
        return result;
    }
};
} // namespace ouzen::widget_render_stats
