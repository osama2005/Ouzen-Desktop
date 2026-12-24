#pragma once

// This is a view of Ouzen-controlled windows only. No enumeration of other
// applications' HWNDs and no shell/Explorer mutations.
namespace ouzen::desktop_map {
inline J rect(RECT r) {
    return {{"x",r.left},{"y",r.top},{"w",r.right-r.left},{"h",r.bottom-r.top}};
}
inline J topology() {
    J value=J::array();
    for(const auto& d:displays)
        value.push_back({{"id",d.id},{"primary",d.primary},{"dpi",d.dpi},
                         {"bounds",rect(d.bounds)},{"work",rect(d.work)}});
    return value;
}
// Check real work areas and DPI before a layout transaction. Windows queues
// display notifications; a just-disconnected screen must not silently remap
// a user's panel to the primary screen during that delay.
inline bool topologyCurrent() {
    struct Scan { size_t count=0; bool match=true; } scan;
    if(!EnumDisplayMonitors(nullptr,nullptr,[](HMONITOR monitor,HDC,LPRECT,LPARAM raw)->BOOL {
        auto& s=*reinterpret_cast<Scan*>(raw);
        ++s.count;
        MONITORINFO info{};info.cbSize=sizeof(info);
        UINT dpiX=96,dpiY=96;
        if(!GetMonitorInfoW(monitor,&info)){s.match=false;return FALSE;}
        GetDpiForMonitor(monitor,MDT_EFFECTIVE_DPI,&dpiX,&dpiY);
        bool found=std::any_of(displays.begin(),displays.end(),[&](const auto& d){
            return EqualRect(&d.bounds,&info.rcMonitor)&&EqualRect(&d.work,&info.rcWork)&&
                d.primary==bool(info.dwFlags&MONITORINFOF_PRIMARY)&&d.dpi==int(dpiX);
        });
        if(!found){s.match=false;return FALSE;}
        return TRUE;
    },reinterpret_cast<LPARAM>(&scan)))return false;
    return scan.match && scan.count==displays.size() && scan.count>0;
}
inline vector<string> keys(const string& kind) {
    if(kind=="docks")return {"screen","side","edge"};
    if(kind=="widgets")return {"screen","x","y","autoGrid"};
    return {"screen","x","y"};
}
inline J fields(const J& item,const string& kind) {
    J selected=J::object();
    for(auto& key:keys(kind))if(item.contains(key))selected[key]=item[key];
    return selected;
}
inline bool manageable(const panels::Panel& p) {
    if(p.index<0||p.id.empty()||p.drag||p.gridSlide||p.hidden||!p.window||!IsWindowVisible(p.window))return false;
    if(!state.contains(p.kind)||!state[p.kind].is_array()||p.index>=int(state[p.kind].size()))return false;
    const auto& item=state[p.kind][p.index];
    if(str(item,"id")!=p.id||flag(item,"locked")||flag(item,"replaceBar")||flag(item,"adaptiveDock"))return false;
    auto savedScreen=str(item,"screen");
    if(!savedScreen.empty()&&std::none_of(displays.begin(),displays.end(),[&](auto& d){return d.id==savedScreen;}))return false;
    return std::count_if(state[p.kind].begin(),state[p.kind].end(),[&](const auto& v) {
        return str(v,"id")==p.id;
    })==1;
}
inline J snapshot() {
    const auto screens=topology();
    J items=J::array();
    for(const auto& p:panels::all){
        if(p->hidden||!p->window||!IsWindowVisible(p->window))continue;
        RECT r{};if(!GetWindowRect(p->window,&r)||r.right<=r.left||r.bottom<=r.top)continue;
        if(items.size()>=256)throw std::runtime_error("Too many visible desktop panels for a safe layout preview");
        const bool editable=manageable(*p);
        auto d=screen(str(p->item,"screen"));
        J panel={{"kind",p->kind},{"id",p->id},{"type",p->type},{"name",str(p->item,"name",p->type)},
                 {"screen",d.id},{"dpi",d.dpi},{"rect",rect(r)},{"editable",editable}};
        if(editable){
            const auto& v=state[p->kind][p->index];
            panel["placement"]=fields(v,p->kind);
            panel["widthDip"]=num(v,"width",260,96,1600);
            panel["heightDip"]=num(v,"height",p->group?260:120,52,1600);
            panel["folded"]=p->folded;
            panel["iconDip"]=num(v,"icon",38,16,128);
            panel["spacingDip"]=num(v,"spacing",14,4,48);
            panel["labels"]=flag(v,"labels");
            panel["linkCount"]=std::min(4096,int(p->links.size()));
        }
        items.push_back(std::move(panel));
    }
    return {{"revision",revision},{"topology",screens},{"items",items},
            {"current",topologyCurrent()},{"safe",safe},{"organizerReady",organizer::control()!=nullptr&&!organizer::stopping}};
}
inline bool validPlacement(const J& value,const string& kind) {
    if(!value.is_object())return false;
    const auto allowed=keys(kind);
    for(auto it=value.begin();it!=value.end();++it){
        if(std::find(allowed.begin(),allowed.end(),it.key())==allowed.end())return false;
        if(it.key()=="screen"){
            if(!it.value().is_string())return false;
            auto id=it.value().get<string>();
            if(!id.empty()&&std::none_of(displays.begin(),displays.end(),[&](auto& d){return d.id==id;}))return false;
        }else if(it.key()=="side"){
            if(!it.value().is_string()||!contains({"top","bottom","left","right"},it.value().get<string>()))return false;
        }else if(it.key()=="autoGrid"){
            if(!it.value().is_boolean())return false;
        }else {
            if(!it.value().is_number_integer())return false;
            auto n=it.value().get<int64_t>();
            if(it.key()=="edge"?n<0||n>300:n<-100000||n>100000)return false;
        }
    }
    return true;
}
inline J patch(const J& message) {
    if(safe||!topologyCurrent()||get(message,"topology")!=topology()||
       num(message,"revision",-1,0,INT_MAX)!=revision)
        throw std::runtime_error(ar?"تغيرت الشاشات أو الإعدادات. افتح المعاينة من جديد.":"Displays or settings changed. Reopen the layout preview.");
    const auto& changes=get(message,"changes");
    if(!changes.is_array()||changes.empty()||changes.size()>256)
        throw std::runtime_error("Invalid desktop layout changes");
    J next=state;
    std::set<std::pair<string,string>> seen;
    for(auto& change:changes){
        auto kind=str(change,"kind"),id=str(change,"id");
        if(!contains({"widgets","docks","groups"},kind)||id.empty()||
           !seen.emplace(kind,id).second)throw std::runtime_error("Invalid desktop panel identity");
        auto matches=std::count_if(panels::all.begin(),panels::all.end(),[&](auto& p){return p->kind==kind&&p->id==id;});
        auto panel=std::find_if(panels::all.begin(),panels::all.end(),[&](auto& p){return p->kind==kind&&p->id==id;});
        if(matches!=1||panel==panels::all.end()||!manageable(**panel))
            throw std::runtime_error(ar?"تغيّرت حالة عنصر؛ لم يطبّق التخطيط.":"A panel is no longer movable. No layout applied.");
        auto& item=next[kind][(*panel)->index];
        const auto& before=get(change,"before");const auto& after=get(change,"after");
        if(fields(item,kind)!=before||!validPlacement(after,kind))
            throw std::runtime_error(ar?"تغيّر موضع عنصر؛ أعد فتح المعاينة.":"A panel placement changed. Reopen the preview.");
        for(auto& key:keys(kind)){
            if(after.contains(key))item[key]=after[key];else item.erase(key);
        }
    }
    return next;
}
}
