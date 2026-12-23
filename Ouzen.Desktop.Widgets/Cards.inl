// Part of Panel. Positions and hit targets are measured in the same device pixels.
int shift=0;
bool alternate=false;
float pointerAngle=0;
bool dots() const{return str(item,"face")=="dots";}
bool card() const{return !dock&&!group && (item.contains("face")||str(item,"style","modern")=="modern");}
void matrix(Canvas &c,float left,float up,float width,float height,int count,int cols,float portion,int ink){
    if(!c.rt||width<5||height<5)return;
    float dx=width/cols,dy=height/((count+cols-1)/cols);
    float r=.321f*std::min(dx,dy);
    for(int i=0;i<count;++i)
        c.rt->FillEllipse(D2D1::Ellipse(D2D1::Point2F(left+(i%cols+.5f)*dx,up+(i/cols+.5f)*dy),r,r),c.color(ink,i<count*portion?1.f:.16f));
}
bool drawCard(Canvas& c,int top,int pad,int ink,int accent,int bg){
    SYSTEMTIME now{};GetLocalTime(&now);
    float H=h-top, W=w;
    int mark=dots()?ink:accent;
    int size=num(item,"size",24,10,128);
    auto family=wide(item,"font","Harmattan");
    auto text=[&](wstring str,float left,float up,float width,float height,float pt,int color){
        c.label(str,left,up,width,height,pt,color,family);
    };
    // Fixed-width 5x7 digits with a compact colon. Keep a text fallback for GDI.
    auto dial=[&](const wstring& value,float cy,float height,float maxWidth,int font){
        if(!dots()||!c.rt||value.empty()){
            text(value,0,cy-height/2,W,height,font,ink);
            return;
        }
        static constexpr unsigned char rows[]={14,17,17,17,17,17,14,4,12,4,4,4,4,14,14,17,1,2,4,8,31,30,1,1,14,1,1,30,2,6,10,18,31,2,2,31,16,16,30,1,1,30,14,16,16,30,17,17,14,31,1,2,4,8,8,8,14,17,17,14,17,17,14,14,17,17,15,1,1,14,0,0,4,0,4,0,0};
        int units=-1;
        for(auto ch:value)units+=ch==L':'?3:6;
        float pitch=std::min({maxWidth/units,height/8.f,scale*font/5.f});
        float x=(W-(units-1)*pitch)/2;
        float r=.362f*pitch;
        auto brush=c.color(ink);
        for(auto ch:value){
            int d=(ch>=L'0'&&ch<=L'9')?ch-L'0':10;
            for(int j=0;j<7;j++)for(int i=0;i<5;i++){
                if(!(rows[d*7+j]&(16>>i)))continue;
                auto center=D2D1::Point2F(x+(i-(d==10?1:0))*pitch,cy+(j-3)*pitch);
                c.rt->FillEllipse(D2D1::Ellipse(center,r,r),brush);
            }
            x+=pitch*(d==10?3:6);
        }
    };
    auto symbol=[&](const wchar_t *s,float cx,float cy,int n,bool highlight){
        auto r=float(px(n));
        actionPlate(c,cx-r,cy-r,r*2,r*2,r,highlight?mark:ink,highlight?1.f:.1f);
        const bool outline=str(item,"controlStyle")=="outline";
        c.label(s,cx-r,cy-r,r*2,r*2,n*.92f,highlight?(outline?mark:(dots()?bg:0xffffff)):ink,L"Segoe MDL2 Assets");
    };
    if(type=="vertical"){
        dial(two(now.wHour),h*.185f,h*.30f,W*.78f,36);
        matrix(c,W*.35f,h*.34f,W*.3f,h*.06f,3,3,1,mark);
        dial(two(now.wMinute),h*.55f,h*.32f,W*.78f,36);
        text(alternate?two(now.wSecond):dateString(now,L"ddd"),0,h*.72f,W,h*.25f,18,mark);
    }else if(type=="compass"){
        float r=.42f*std::min(W,H),cx=W/2,cy=top+H/2;
        text(L"N",cx-r*.22f,cy-r,r*.44f,r*.37f,16,0xf25053);
        text(L"S",cx-r*.22f,cy+r*.63f,r*.44f,r*.37f,16,ink);
        text(L"W",cx-r,cy-r*.2f,r*.4f,r*.4f,16,ink);
        text(L"E",cx+r*.6f,cy-r*.2f,r*.4f,r*.4f,16,ink);
        if(c.rt)for(int i=-4;i<=4;i++)for(int j=-2;j<=2;j++){
            if(j!=0 && i+std::abs(j)!=4)continue;
            float dx=i*std::sin(pointerAngle)+j*std::cos(pointerAngle);
            float dy=-i*std::cos(pointerAngle)+j*std::sin(pointerAngle);
            c.rt->FillEllipse(D2D1::Ellipse(D2D1::Point2F(cx+dx*r*.14f,cy+dy*r*.14f),r*.059f,r*.059f),c.color(i==4?0xf25053:mark));
        }
    }else if(type=="dayprogress"||type=="yearprogress"){
        bool day=(type=="dayprogress")!=alternate;
        auto tm=time(nullptr);std::tm localNow{};localtime_s(&localNow,&tm);
        int yr=now.wYear;int days=365+(yr%4==0&&(yr%100!=0||yr%400==0));
        float part=(now.wHour*60+now.wMinute)/1440.f;
        if(!day)part=(localNow.tm_yday+part)/days;
        text(day?tr(L"Day",L"اليوم"):tr(L"Year",L"السنة"),0,0,W*.55f,h*.28f,19,ink);
        text(to_wstring(int(part*100))+L"%",W*.55f,0,W*.45f,h*.28f,19,ink);
        matrix(c,pad,h*.29f,W-2*pad,h*.64f,day?24:100,day?6:10,part,mark);
    }else if(type=="steps"){
        int steps=num(item,"count",0,0,999999);
        dial(to_wstring(steps),top+H*.27f,H*.5f,W*.82f,33);
        matrix(c,pad,top+H*.53f,W-pad*2,H*.11f,20,20,steps/float(num(item,"goal",10000,1,999999)),mark);
        text(L"−100",0,top+H*.64f,W/2,H*.36f,16,ink);
        text(L"+100",W/2,top+H*.64f,W/2,H*.36f,16,mark);
    }else if(type=="calendar"||type=="week"||type=="planner"){
        SYSTEMTIME day=now;FILETIME ft{};
        bool week=type=="week";
        if(week){
            SystemTimeToFileTime(&day,&ft);
            ULARGE_INTEGER ticks{};ticks.LowPart=ft.dwLowDateTime;ticks.HighPart=ft.dwHighDateTime;
            ticks.QuadPart+=(int64_t(shift)*7-day.wDayOfWeek)*864000000000LL;
            ft={ticks.LowPart,ticks.HighPart};FileTimeToSystemTime(&ft,&day);
        }else{
            int months=now.wYear*12+now.wMonth-1+shift;
            day.wDay=1;day.wYear=months/12;day.wMonth=months%12+1;
            SystemTimeToFileTime(&day,&ft);FileTimeToSystemTime(&ft,&day);
        }
        float left=type=="planner"?W*.35f:0;
        if(left){
            text(dateString(now,L"dddd"),0,0,left,h*.4f,17,ink);
            text(two(now.wDay),0,h*.28f,left,h*.65f,40,ink);
        }
        float width=W-left,dy=H/(week?3.f:8.f),dx=(width-2*pad)/7;
        text(L"‹",left,top,width*.2f,dy,21,ink);text(L"›",left+width*.8f,top,width*.2f,dy,21,ink);
        text(dateString(day,L"MMMM yyyy"),left+width*.18f,top,width*.64f,dy,15,ink);
        const wchar_t* weekdays[]={L"Su",L"Mo",L"Tu",L"We",L"Th",L"Fr",L"Sa"};
        for(int i=0;i<7;i++)text(ar?wstring(1,L"حنثرخجس"[i]):weekdays[i],left+pad+i*dx,top+dy,dx,dy,13,ink);
        int offset=day.wDayOfWeek;
        for(int i=0;i<(week?7:31);i++){
            if(!week){day.wDay=i+1;if(!SystemTimeToFileTime(&day,&ft))break;}
            float x=left+pad+(i+offset)%7*dx,y=top+(2+(i+offset)/7)*dy;
            bool today=day.wYear==now.wYear&&day.wMonth==now.wMonth&&day.wDay==now.wDay;
            float r=.48f*std::min(dx,dy);
            if(today&&c.rt)c.rt->FillEllipse(D2D1::Ellipse(D2D1::Point2F(x+dx/2,y+dy/2),r,r),c.color(mark));
            text(to_wstring(day.wDay),x,y,dx,dy,week?19:14,today?(dots()?bg:0xffffff):ink);
            if(week){
                ULARGE_INTEGER ticks{};ticks.LowPart=ft.dwLowDateTime;ticks.HighPart=ft.dwHighDateTime;
                ticks.QuadPart+=864000000000LL;ft={ticks.LowPart,ticks.HighPart};FileTimeToSystemTime(&ft,&day);
            }
        }
    }else if(type=="weather"||type=="forecast"){
        auto data=wide(item,"text");auto n=data.find(L'·');
        int code=num(item,"code",-1);
        c.label(code==0?L"\uE706":code>=51?L"\uE9C4":L"\uE753",0,top,W*.36f,H*.56f,29,mark,L"Segoe MDL2 Assets");
        text(data.substr(0,n),W*.34f,top,W*.66f,H*.56f,25,ink);
        bool expanded=(type=="forecast")!=alternate;
        text(expanded?wide(item,"hours"):n==wstring::npos?data:data.substr(n+1),pad,top+H*.51f,W-pad*2,H*.46f,14,ink);
    }else if(type=="media"||type=="actions"){
        const wchar_t* icons=type=="media"?L"\uE892\uE768\uE893":L"\uE72E\uE713\uE8B7";
        for(int i=0;i<3;i++)symbol(wstring(1,icons[i]).c_str(),W*(i+.5f)/3,top+H/2,std::clamp(int(std::min(H/scale*.35f,W/scale*.13f)),9,23),i==1||hover==i);
    }else if(type=="agenda"){
        auto lines=wide(item,"text");int i=0;
        for(size_t pos=0;pos<lines.size()&&top+(i+1)*px(36)<=h;){
            auto next=lines.find(L'\n',pos);auto s=lines.substr(pos,next-pos);
            bool done=s.starts_with(L"[x] ");
            if(done)s.erase(0,4);
            float y=top+i*px(36);
            symbol(done?L"\uE73E":L"\uE823",px(23),y+px(18),11,done);
            text(s,px(40),y,W-px(52),px(36),16,ink);
            if(next==wstring::npos)break;
            pos=next+1;++i;
        }
    }else if(type=="date"){
        text(dateString(now,alternate?L"dddd":L"ddd MMM"),0,top,W,H*.34f,17,ink);
        dial(alternate?to_wstring(now.wYear):two(now.wDay),top+H*.60f,H*.63f,W*.82f,50);
    }else if(type=="clock"||type=="world"){
        auto s=content(item);previousText=s;
        dial(s,top+H*(type=="world"?.42f:.31f),H*.58f,W*.86f,size);
        if(type=="clock")text(dateString(now,L"dddd، d MMMM"),0,top+H*.55f,W,H*.28f,15,ink);
        matrix(c,pad,top+H*.85f,W-2*pad,px(9),30,30,(type=="world"?now.wSecond:now.wMinute)/60.f,mark);
    }else if(contains({"cpu","gpu","battery","ram"},type)){
        previousText=content(item);const auto percent=num(stats,type,-1);
        const auto now=ticks();counterMotion.set(percent<0?-1.f:percent/100.f,now,motionAllowed(),220);
        text(previousText,0,top,W,H*.55f,29,ink);
        if(percent>=0)matrix(c,pad,top+H*.53f,W-2*pad,H*.4f,60,20,counterMotion.value(now),mark);
    }else if(type=="pomodoro"||type=="stopwatch"||type=="countdown"||type=="meeting"){
        text(content(item),0,top,W,H*.6f,24,ink);
        if(type=="meeting"||type=="countdown")text(wide(item,"text"),pad,top+H*.57f,W-2*pad,H*.38f,16,mark);
        else symbol(clocks[id].started?L"\uE769":L"\uE768",W/2,top+H*.76f,14,true);
    }else return false;
    return true;
}
