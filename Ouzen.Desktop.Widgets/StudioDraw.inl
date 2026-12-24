// Part of Panel. Studio compositions use existing live sources, never a
// fabricated media title, battery percentage or live weather reading.
vector<studio_layout::Cell> studioCells() const {
    return studio_layout::cells(item,w,h,titleH(),std::min(w/6,px(num(item,"pad",12,0,50))),scale,ar);
}
std::optional<int> studioMediaHit(int x,int y) const {
    for(const auto& cell:studioCells())if(auto hit=studio_layout::mediaHit(cell,x,y,scale))return hit;
    return {};
}
void drawStudio(Canvas& c,int fg,int accent){
    auto cells=studioCells();
    auto font=wide(item,"font","Harmattan");
    if(cells.empty()){
        c.label(tr(L"No components selected",L"لم تُحدد عناصر"),0,titleH(),w,h-titleH(),14,fg,font);
        return;
    }
    SYSTEMTIME now{};GetLocalTime(&now);
    for(const auto& a:cells){
        if(a.w<px(35)||a.h<px(19))continue;
        float radius=std::min({px(14)*1.f,a.h*.22f,a.w*.12f});
        if(c.rt)c.rt->FillRoundedRectangle(D2D1::RoundedRect(D2D1::RectF(a.x,a.y,a.x+a.w,a.y+a.h),radius,radius),c.color(fg,.055f));
        auto label=[&](wstring text,float offset,float fraction,float point,int colour){
            c.label(text,a.x+2,a.y+a.h*offset,a.w-4,a.h*fraction,point,colour,font);
        };
        const float small=std::clamp(a.h/scale*.18f,9.f,14.f);
        const float large=std::clamp(std::min(a.h/scale*.37f,a.w/scale*.16f),12.f,30.f);
        if(a.part=="media"){
            label(tr(L"Media controls",L"التحكم بالوسائط"),0,.36f,small,fg);
            if(!studio_layout::largeMedia(a,scale)){
                label(tr(L"Enlarge widget",L"كبّر الويدجت"),.41f,.55f,small,fg);continue;
            }
            const float r=std::min({18.f*scale,a.w/9.f,a.h*.27f}), cy=a.y+a.h*.67f;
            const wchar_t* icons[]={L"\uE892",L"\uE768",L"\uE893"};
            for(int i=0;i<3;i++){
                const float cx=a.x+a.w*(i+.5f)/3.f;
                const bool active=i==hover;
                // Same exact square used by hit testing, with distinct pressed/hover tone.
                actionPlate(c,cx-r,cy-r,2*r,2*r,r,active?accent:fg,active?.27f:.11f);
                c.label(icons[i],cx-r,cy-r,2*r,2*r,std::min(15.f,r/scale),fg,L"Segoe MDL2 Assets");
            }
        }else if(a.part=="clock"){
            label(tr(L"Local time",L"الوقت المحلي"),0,.37f,small,fg);
            label(two(now.wHour)+L":"+two(now.wMinute),.37f,.61f,large,accent);
        }else if(a.part=="battery"){
            label(tr(L"Battery",L"البطارية"),0,.37f,small,fg);
            const int percent=num(stats,"battery",-1);
            label(percent<0||percent>100?L"—":to_wstring(percent)+L"%",.37f,.61f,large,accent);
        }else if(a.part=="weather"){
            const auto reading=str(item,"studioWeather");
            const bool present=reading.size()<=512&&reading.find("°C")!=string::npos&&reading.find("Open-Meteo")!=string::npos;
            label(tr(L"Weather · saved",L"الطقس · قراءة محفوظة"),0,.32f,small,fg);
            if(!present){label(tr(L"No saved reading",L"لا توجد قراءة محفوظة"),.35f,.62f,small,fg);continue;}
            const auto text=ws(reading);const auto point=text.find(L'·');
            if(point==wstring::npos){label(tr(L"No saved reading",L"لا توجد قراءة محفوظة"),.35f,.62f,small,fg);continue;}
            label(text.substr(0,point),.32f,.34f,large,accent);
            // Preserve the fetch timestamp and attribution from the original weather widget.
            label(text.substr(point+1),.67f,.31f,std::max(8.f,small*.78f),fg);
        }
    }
}
