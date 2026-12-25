// Original native faces based on the eight visual references. All metrics,
// elapsed time, weather text and audio samples come from local real sources.
void drawCollection(Canvas& c,int ink,int bg,int accent,bool preview,const SYSTEMTIME& now){
    using namespace collection_faces;
    const auto face=collection_faces::kind(type);
    const float W=float(w),H=float(h),S=std::min(W,H);
    const bool dark=widgetDark(true);
    const int muted=dark?0xa0a3ad:0x626773, red=dark?0xff514f:0xb62630,
        blue=dark?0x49b9ff:0x166ab6, lime=dark?0xc2f95c:0x477c00,
        lilac=dark?0xb9a1ff:0x6340ad, pink=dark?0xfa6cae:0xaa235e,
        orange=dark?0xffb052:0xaa4f08, cyan=dark?0x55e2dd:0x006f7a;
    const bool custom=item.contains("accent");
    auto tone=[&](int color){return custom?accent:color;};
    auto fg=[&](int col){return (((col>>16)&255)*299+((col>>8)&255)*587+(col&255)*114)>140000?0x101216:0xffffff;};
    const auto family=wide(item,"font","Harmattan");
    const float textScale=float(num(item,"size",21,9,136))/21.f;
    auto label=[&](wstring s,float x,float y,float width,float height,float size,int col,wstring font=L""){
        if(width<=0||height<=0)return;
        // Design text scales with the shorter dimension and bounded user size.
        size*=std::clamp(textScale,.75f,1.25f);
        c.label(s,W*x,H*y,W*width,H*height,size*S/c.scale,col,font.empty()?family:font);
    };
    auto rect=[&](float x,float y,float width,float height,float r,int color,float alpha=1.f){
        if(width<=0||height<=0)return;
        auto shape=D2D1::RoundedRect(D2D1::RectF(W*x,H*y,W*(x+width),H*(y+height)),r*S,r*S);
        if(c.rt)c.rt->FillRoundedRectangle(shape,c.color(color,alpha));
        else if(alpha>.3f)c.fill({long(W*x),long(H*y),long(W*(x+width)),long(H*(y+height))},color);
    };
    auto at=[&](float x,float y){return D2D1::Point2F(W*x,H*y);};
    auto dot=[&](float x,float y,float radius,int col,float alpha=1.f){
        if(c.rt)c.rt->FillEllipse(D2D1::Ellipse(at(x,y),S*radius,S*radius),c.color(col,alpha));
    };
    auto line=[&](float x,float y,float x2,float y2,float weight,int color,float alpha=1.f){
        if(c.rt)c.rt->DrawLine(at(x,y),at(x2,y2),c.color(color,alpha),std::max(1.f,weight*S));
    };
    auto polar=[&](float cx,float cy,float r,float units,float div){
        const float a=units*6.28318530718f/div;
        return at(cx+std::sin(a)*r*S/W,cy-std::cos(a)*r*S/H);
    };
    auto stroke=[&](D2D1_POINT_2F a,D2D1_POINT_2F b,float weight,int color,float alpha=1.f){
        if(c.rt)c.rt->DrawLine(a,b,c.color(color,alpha),std::max(1.f,S*weight));
    };
    auto arc=[&](float cx,float cy,float radius,float fraction,int color,float weight=.027f,int steps=48){
        for(int i=0;i<steps;++i)
            stroke(polar(cx,cy,radius,float(i),float(steps)),polar(cx,cy,radius,float(i+1),float(steps)),
                   weight,color,i<float(steps)*std::clamp(fraction,0.f,1.f)?1.f:.14f);
    };
    auto hands=[&](float cx,float cy,float r,int mark,bool ticksEnabled=true){
        if(ticksEnabled)for(int i=0;i<12;++i)
            stroke(polar(cx,cy,r*.93f,float(i),12),polar(cx,cy,r*.76f,float(i),12),.018f,ink,.68f);
        auto center=at(cx,cy);
        stroke(center,polar(cx,cy,r*.48f,float(now.wHour%12)+now.wMinute/60.f,12),.027f,ink);
        stroke(center,polar(cx,cy,r*.72f,float(now.wMinute),60),.016f,ink);
        stroke(center,polar(cx,cy,r*.86f,float(now.wSecond),60),.008f,mark);
        dot(cx,cy,.025f,mark);
    };
    auto rail=[&](float x,float y,float width,float height,float fraction,int mark){
        rect(x,y,width,height,.028f,ink,.12f);
        if(fraction>=0)rect(x,y,width*std::clamp(fraction,0.f,1.f),height,.028f,mark,.9f);
    };
    auto cells=[&](float x,float y,float width,float height,int cols,int rows,int fill,int a,int b,bool round=false){
        for(int i=0;i<cols*rows;i++){
            const float left=x+(i%cols)*width/cols,top=y+(i/cols)*height/rows;
            const float cw=width/cols*.76f,ch=height/rows*.73f;
            auto color=i<fill?(i<cols*rows/2?a:b):ink;
            if(round)dot(left+cw/2,top+ch/2,std::min(cw*W,ch*H)*.44f/S,color,i<fill?.94f:.13f);
            else rect(left,top,cw,ch,.015f,color,i<fill?.94f:.12f);
        }
    };
    auto button=[&](float x,float y,float width,float height,wstring text,int mark,bool glyph=false){
        actionPlate(c,W*x,H*y,W*width,H*height,S*.10f,mark,.23f);
        label(text,x+.02f,y,width-.04f,height,glyph?.18f:.097f,ink,glyph?L"Segoe MDL2 Assets":L"");
    };
    auto fullDate=dateString(now,L"ddd d MMM");
    const bool twelve=flag(item,"clock12")!=alternate;
    int hour=twelve?reference_faces::hour12(now.wHour):now.wHour;
    const wstring hm=two(hour)+L":"+two(now.wMinute);
    const wstring period=twelve?(now.wHour<12?tr(L"AM",L"ص"):tr(L"PM",L"م")):tr(L"LOCAL",L"محلي");
    auto percent=[&](const string& key){return value(key,L"%");};
    auto tmText=[&](unsigned seconds){return seconds>=6000?duration(seconds):two(int(seconds/60))+L":"+two(int(seconds%60));};
    auto clockFor=[&]()->Clock&{ static Clock blank; if(preview){blank={};return blank;}return clocks[id]; };
    auto timerButtons=[&](Clock& clock,int mark,bool wide){
        if(wide){
            button(.65f,.52f,.13f,.39f,clock.started?L"\uE769":L"\uE768",mark,true);
            button(.80f,.52f,.13f,.39f,L"\uE72C",ink,true);
        }else{
            button(.08f,.70f,.39f,.24f,clock.started?tr(L"Pause",L"إيقاف"):tr(L"Start",L"ابدأ"),mark);
            button(.53f,.70f,.39f,.24f,tr(L"Reset",L"تصفير"),ink);
        }
    };
    auto dotsTime=[&](wstring digits,float x,float y,float width,float height,int mark){
        // Seven fixed columns per two digits, plus separator. All glyphs
        // represent actual numeric clock/timer state.
        const int n=int(digits.size());const float unit=width/std::max(1,n*4);
        for(int d=0;d<n;++d){
            if(digits[d]==L':'){
                dot(x+(d*4+1.3f)*unit,y+.30f*height,.015f,mark);
                dot(x+(d*4+1.3f)*unit,y+.70f*height,.015f,mark);continue;
            }
            for(int row=0;row<5;++row)for(int col=0;col<3;++col){
                const bool lit=reference_faces::dot(digits[d]-L'0',row,col);
                const float radius=std::min(unit*W,(height*.2f)*H)*.40f/S;
                dot(x+(d*4+col+.5f)*unit,y+(row+.5f)*height/5,radius,mark,lit?1.f:.12f);
            }
        }
        if(!c.rt)label(digits,x,y,width,height,.25f,mark,L"Consolas");
    };
    auto graph=[&](const string& key,float x,float y,float width,float height,float max,int color){
        if(!stats.contains(key)||!stats[key].is_number()||stats[key].get<double>()<0)return false;
        auto it=traces.find(key);if(it==traces.end()||it->second.size()<2||max<=0)return false;
        const auto& s=it->second;
        for(size_t i=1;i<s.size();++i){
            if(!std::isfinite(s[i-1])||!std::isfinite(s[i])||s[i-1]<0||s[i]<0)continue;
            auto fx=[&](size_t index){return x+width*float(index)/float(s.size()-1);};
            auto fy=[&](float value){return y+height*(1.f-std::clamp(value/max,0.f,1.f));};
            line(fx(i-1),fy(s[i-1]),fx(i),fy(s[i]),.013f,color);
        }
        return true;
    };
    switch(face){
    case Kind::monoDate:{
        label(alternate?dateString(now,L"MMMM"):dateString(now,L"dddd"),.06f,.06f,.88f,.17f,.105f,muted);
        label(two(now.wDay),.045f,.205f,.91f,.57f,.45f,ink,L"Georgia");
        dot(.5f,.815f,.027f,tone(red));
        label(alternate?to_wstring(now.wYear):dateString(now,L"MMM yyyy"),.06f,.85f,.88f,.12f,.080f,muted);
        break;
    }
    case Kind::splitClock:{
        // Soft number modules and a contrasting red date tab.
        rect(.065f,.06f,.87f,.41f,.11f,ink,.07f);rect(.065f,.49f,.87f,.32f,.11f,ink,.09f);
        label(two(hour),.08f,.06f,.84f,.40f,.32f,ink,L"Segoe UI");
        label(two(now.wMinute),.08f,.49f,.84f,.32f,.28f,tone(red),L"Segoe UI");
        label(period+L"  ·  "+fullDate,.07f,.84f,.86f,.13f,.075f,muted);
        break;
    }
    case Kind::monoModular:{
        rect(.035f,.06f,.38f,.88f,.13f,ink,.08f);
        hands(.225f,.50f,.36f,tone(red),false);
        label(hm,.435f,.14f,.52f,.42f,.33f,ink,L"Segoe UI");
        label(fullDate+L"  ·  "+period,.44f,.54f,.51f,.20f,.12f,muted);
        rail(.45f,.81f,.48f,.075f,(now.wHour*60+now.wMinute)/1440.f,tone(red));
        break;
    }
    case Kind::blockDial:{
        for(int i=0;i<12;++i){
            const int col=i==int(now.wHour%12)?tone(red):ink;
            stroke(polar(.50f,.45f,.40f,float(i),12),polar(.50f,.45f,i%3?.35f:.30f,float(i),12),i%3?.032f:.048f,col,.92f);
        }
        hands(.50f,.45f,.31f,tone(red),false);
        label(hm+L"  "+period,.10f,.86f,.80f,.11f,.09f,muted,L"Segoe UI");
        break;
    }
    case Kind::beadClock:{
        const int digits[]={hour/10,hour%10,now.wMinute/10,now.wMinute%10};
        for(int d=0;d<4;++d){
            float x=.10f+(d%2)*.46f,y=.08f+(d/2)*.41f;
            for(int i=0;i<10;++i)
                dot(x+(i%5)*.073f,y+(i/5)*.088f,.032f,d<2?tone(red):ink,i<digits[d]?1.f:.14f);
            label(to_wstring(digits[d]),x-.015f,y+.17f,.34f,.13f,.115f,ink,L"Segoe UI");
        }
        label(period+L"  ·  "+fullDate,.06f,.89f,.88f,.10f,.07f,muted);
        break;
    }
    case Kind::typeClock:{
        rect(.075f,.07f,.85f,.025f,.01f,tone(red));
        label(dateString(now,L"ddd"),.07f,.10f,.86f,.15f,.13f,muted,L"Segoe UI");
        label(two(now.wDay),.07f,.24f,.86f,.27f,.24f,ink,L"Segoe UI");
        label(hm,.045f,.49f,.91f,.33f,.245f,tone(red),L"Segoe UI");
        label(period,.05f,.84f,.90f,.12f,.095f,muted);
        break;
    }
    case Kind::neonFocus:
    case Kind::lcdTimer:
    case Kind::islandFocus:
    case Kind::focusBlocks:
    case Kind::timerIsland:{
        auto& clock=clockFor();auto view=timerView(clock.ms(),num(item,"minutes",defaultMinutes(face),1,180));
        if(!preview&&clock.started&&view.complete)clock={0,uint64_t(view.total)*1000};
        const auto text=tmText(view.remaining);
        const int mark=tone(face==Kind::neonFocus?blue:face==Kind::lcdTimer?orange:face==Kind::islandFocus?pink:face==Kind::timerIsland?orange:cyan);
        const auto title=view.complete?tr(L"Done",L"انتهى الوقت"):tr(L"Focus",L"تركيز");
        if(face==Kind::neonFocus){
            dot(.50f,.385f,.335f,mark,.12f);
            arc(.50f,.385f,.30f,1.f-view.part,mark,.045f,60);
            arc(.50f,.385f,.26f,1.f-view.part,mark,.014f,60);
            label(title,.16f,.21f,.68f,.14f,.10f,muted);
            label(text,.10f,.32f,.80f,.18f,.24f,ink,L"Segoe UI");
        }else if(face==Kind::lcdTimer){
            rect(.07f,.075f,.86f,.58f,.115f,mark,.24f);
            rect(.12f,.13f,.76f,.42f,.070f,dark?0x253522:0xbcceaf);
            label(tr(L"COUNTDOWN",L"العد التنازلي"),.14f,.145f,.72f,.12f,.085f,dark?0xcbe6b7:0x2e432d);
            label(text,.15f,.26f,.70f,.25f,.235f,dark?0xd9ffbf:0x1e321b,L"Consolas");
            rail(.15f,.58f,.70f,.04f,1.f-view.part,mark);
        }else if(face==Kind::focusBlocks){
            label(title,.035f,.08f,.42f,.19f,.145f,mark);
            label(text,.04f,.25f,.42f,.32f,.25f,ink,L"Segoe UI");
            cells(.49f,.09f,.48f,.53f,14,4,cellFill(view.elapsed,view.total,56),mark,tone(blue));
            label(tr(L"This focus session",L"جلسة التركيز الحالية"),.49f,.61f,.48f,.085f,.075f,muted);
        }else if(face==Kind::timerIsland){
            label(tr(L"Timer",L"مؤقت"),.06f,.10f,.56f,.19f,.145f,mark);
            label(text,.06f,.32f,.56f,.41f,.32f,ink,L"Segoe UI");
            for(int i=0;i<22;++i){
                float h=.055f;
                rect(.073f+i*.023f,.85f-h,.014f,h,.009f,mark,i<22*(1.f-view.part)?1.f:.16f);
            }
        }else{
            label(title,.07f,.11f,.55f,.18f,.13f,mark);
            label(text,.06f,.33f,.56f,.40f,.31f,ink,L"Segoe UI");
            rail(.10f,.82f,.47f,.065f,1.f-view.part,mark);
        }
        timerButtons(clock,mark,island(face));break;
    }
    case Kind::dotStopwatch:{
        auto& clock=clockFor();unsigned seconds=elapsedSeconds(clock.ms());
        const int mark=tone(lime);
        label(tr(L"Stopwatch",L"ساعة إيقاف"),.07f,.06f,.86f,.15f,.105f,muted);
        if(seconds<6000)dotsTime(tmText(seconds),.085f,.24f,.84f,.29f,mark);
        else label(duration(seconds),.045f,.23f,.91f,.29f,.19f,mark,L"Consolas");
        cells(.12f,.55f,.76f,.065f,20,1,int(seconds%60)*20/60,mark,mark,true);
        timerButtons(clock,mark,false);break;
    }
    case Kind::waterColor:{
        int amount=num(item,"amount",0,0,20000),goal=num(item,"goal",2000,250,20000);
        const int mark=tone(pink);
        rect(.065f,.055f,.87f,.585f,.115f,mark,.23f);
        label(tr(L"Water · manual",L"الماء · إدخال يدوي"),.08f,.085f,.84f,.15f,.12f,ink);
        label(to_wstring(amount)+L" ml",.07f,.25f,.86f,.25f,.23f,ink,L"Segoe UI");
        label(tr(L"Goal ",L"الهدف ")+to_wstring(goal)+L" ml",.10f,.51f,.80f,.10f,.08f,muted);
        rail(.13f,.63f,.74f,.045f,float(amount)/goal,mark);
        button(.08f,.70f,.39f,.24f,L"− 250",mark);
        button(.53f,.70f,.39f,.24f,L"+ 250",mark);break;
    }
    case Kind::weatherColor:{
        const int mark=tone(blue);
        rect(.045f,.045f,.91f,.91f,.13f,mark,.21f);
        label(tr(L"Weather · saved",L"الطقس · قراءة محفوظة"),.07f,.08f,.86f,.15f,.11f,ink);
        auto text=wide(item,"text").substr(0,160);auto pos=text.find(L"·");
        if(text.empty()||pos==wstring::npos){
            label(L"—",.09f,.27f,.82f,.32f,.29f,ink);
            label(tr(L"No saved reading",L"لا توجد قراءة محفوظة"),.08f,.65f,.84f,.21f,.105f,muted);break;
        }
        auto reading=text.substr(0,pos);auto stamp=text.substr(pos+1);auto next=stamp.find(L'\n');if(next!=wstring::npos)stamp.resize(next);
        int code=num(item,"code",-1);
        label(reading,.045f,.24f,.65f,.27f,.235f,ink,L"Segoe UI");
        if(code>=0&&code<=3){dot(.78f,.40f,.10f,tone(orange));if(code>0){dot(.81f,.43f,.075f,ink,.8f);dot(.71f,.46f,.075f,ink,.65f);}}
        else if(code>=45&&code<=99){
            dot(.75f,.40f,.09f,ink,.72f);dot(.84f,.43f,.07f,ink,.65f);dot(.68f,.45f,.065f,ink,.58f);
            if(code>=51)for(int i=0;i<3;++i)line(.68f+.065f*i,.51f,.65f+.065f*i,.60f,.012f,mark);
        }
        label(stamp,.07f,.64f,.86f,.16f,.085f,ink);
        label(L"Open-Meteo",.11f,.81f,.78f,.10f,.075f,muted);break;
    }
    case Kind::breatheSquare:{
        auto& clock=clockFor();auto info=breath(clock.ms());const int mark=tone(orange);
        const float corners[][2]={{.15f,.13f},{.85f,.13f},{.85f,.59f},{.15f,.59f}};
        for(unsigned i=0;i<4;++i){
            const auto& a=corners[i];const auto& b=corners[(i+1)%4];
            line(a[0],a[1],b[0],b[1],.018f,mark,i==info.phase?.9f:.20f);
            dot(a[0],a[1],.032f,mark,i==info.phase?1.f:.32f);
            if(i==info.phase){
                float fraction=float(info.step)/4;
                line(a[0],a[1],a[0]+(b[0]-a[0])*fraction,a[1]+(b[1]-a[1])*fraction,.036f,mark);
            }
        }
        const wchar_t* en[]={L"Inhale",L"Hold",L"Exhale",L"Rest"};
        const wchar_t* arWords[]={L"شهيق",L"ثبات",L"زفير",L"راحة"};
        label(ar?arWords[info.phase]:en[info.phase],.15f,.25f,.70f,.16f,.14f,ink);
        label(to_wstring(info.remaining)+L" s",.19f,.42f,.62f,.14f,.12f,mark,L"Segoe UI");
        timerButtons(clock,mark,false);break;
    }
    case Kind::islandCpu:{
        const int mark=tone(cyan);
        label(alternate?L"RAM":L"CPU",.06f,.10f,.30f,.22f,.17f,mark,L"Segoe UI");
        string key=alternate?"ram":"cpu";
        label(percent(key),.055f,.40f,.32f,.42f,.31f,ink,L"Segoe UI");
        for(int i=0;i<3;++i)line(.42f,.30f+.20f*i,.94f,.30f+.20f*i,.005f,muted,.20f);
        if(!graph(key,.42f,.23f,.50f,.52f,100,mark))label(L"—",.45f,.29f,.46f,.42f,.22f,muted);
        break;
    }
    case Kind::islandMedia:
    case Kind::audioIsland:{
        const int mark=tone(face==Kind::audioIsland?orange:blue);
        label(!output.available?tr(L"Audio unavailable",L"الصوت غير متاح"):output.raw<.01f?tr(L"Quiet",L"صامت"):tr(L"System audio",L"صوت النظام"),.06f,.08f,.34f,.36f,.105f,ink);
        if(output.available){
            const int count=face==Kind::audioIsland?34:16;
            for(int i=0;i<count;++i){
                float sample=std::clamp(output.trail[size_t(i)*33/std::max(1,count-1)],0.f,1.f);
                float ht=.035f+sample*.36f;
                rect(.44f+i*.48f/count,.29f-ht/2,.34f/count,ht,.007f,mark,.88f);
            }
        }else label(L"—",.44f,.13f,.48f,.29f,.17f,muted);
        for(int i=0;i<3;++i){
            const float x=i==0?.06f:i==1?.385f:.71f;
            button(x,.55f,.23f,.37f,i==0?L"\uE892":i==1?L"\uE768":L"\uE893",i==1?mark:ink,true);
        }
        break;
    }
    case Kind::weekRibbon:{
        auto today=arabic_faces::Date{now.wYear,now.wMonth,now.wDay};
        auto dates=week(today,shift);
        const int mark=tone(lilac);
        for(int i=0;i<7;++i){
            auto d=dates[i];int index=ar?6-i:i;float x=.022f+index*.137f,ww=.13f;
            bool current=d==today;
            if(current)rect(x,.105f,ww,.79f,.095f,mark);
            const int day=arabic_faces::weekday(d);
            const wchar_t* days[]={L"SUN",L"MON",L"TUE",L"WED",L"THU",L"FRI",L"SAT"};
            int col=current?fg(mark):day==0||day==6?tone(red):ink;
            label(ar?arabic_faces::weekdayName(day):days[day],x,.20f,ww,.27f,.095f,col);
            label(two(d.day),x,.48f,ww,.31f,.17f,col,L"Segoe UI");
        }
        break;
    }
    case Kind::ramGrid:{
        const int mark=tone(lilac),second=tone(blue);
        label(L"RAM",.07f,.05f,.86f,.15f,.12f,muted,L"Segoe UI");
        label(percent("ram"),.06f,.20f,.88f,.26f,.23f,ink,L"Segoe UI");
        cells(.08f,.50f,.84f,.33f,12,5,cellFill(num(stats,"ram",-1),100,60),mark,second);
        label(value("used")+L" / "+value("total",L" GB"),.06f,.84f,.88f,.12f,.075f,muted,L"Segoe UI");
        break;
    }
    case Kind::netGrid:{
        const int down=tone(cyan),up=tone(lilac);
        label(L"↓ "+rate("down"),.035f,.04f,.46f,.24f,.135f,down,L"Segoe UI");
        label(L"↑ "+rate("up"),.50f,.04f,.46f,.24f,.135f,up,L"Segoe UI");
        float max=1.f;
        for(const auto& key:{"down","up"})if(auto i=traces.find(key);i!=traces.end())
            for(float v:i->second)if(std::isfinite(v)&&v>max)max=v;
        for(int i=0;i<4;++i)line(.06f,.32f+.15f*i,.94f,.32f+.15f*i,.004f,muted,.17f);
        auto d=graph("down",.07f,.29f,.86f,.60f,max,down);
        auto u=graph("up",.07f,.29f,.86f,.60f,max,up);
        if(!d&&!u)label(L"—",.08f,.42f,.84f,.32f,.20f,muted);
        break;
    }
    case Kind::batteryIsland:{
        const int mark=tone(lime);int battery=num(stats,"battery",-1);
        int supply=num(stats,"powerSource",-1),remaining=num(stats,"seconds",-1);
        label(tr(L"Battery",L"البطارية"),.08f,.07f,.46f,.24f,.14f,muted);
        label(alternate&&remaining>=0&&battery>=0?duration(remaining):percent("battery"),.06f,.35f,.49f,.49f,.27f,ink,L"Segoe UI");
        cells(.58f,.14f,.36f,.48f,8,3,cellFill(battery,100,24),mark,mark,true);
        label(battery<0?tr(L"Unavailable",L"غير متاحة"):supply==1?tr(L"AC power",L"طاقة الشاحن"):supply==0?tr(L"Battery power",L"طاقة البطارية"):tr(L"Source unknown",L"المصدر غير معروف"),.54f,.66f,.43f,.22f,.10f,muted);
        break;
    }
    case Kind::softWeatherBlob:
    case Kind::softWeatherTile:
    case Kind::softWeatherPill:{
        // A saved genuine reading only. No default city, weather or invented
        // condition. Pastel soft shapes use the explicit per-widget accent.
        const int mark=tone(dark?0xd8b4fe:0x8755ad),sun=tone(dark?0xffdd86:0x9e6800);
        const bool pill=face==Kind::softWeatherPill,blob=face==Kind::softWeatherBlob;
        if(blob){
            dot(.50f,.49f,.43f,mark,.26f);
            dot(.35f,.36f,.27f,mark,.28f);dot(.67f,.38f,.28f,mark,.24f);
            dot(.62f,.65f,.29f,mark,.19f);
        }else rect(.04f,.055f,.92f,.89f,pill?.40f:.19f,mark,dark?.20f:.14f);
        const auto text=wide(item,"text").substr(0,160);const auto pos=text.find(L"·");
        const bool saved=!text.empty()&&pos!=wstring::npos;
        const int code=num(item,"code",-1);
        auto icon=[&](float x,float y){
            if(!saved||code<0)return;
            if(code<=3){
                dot(x,y,.090f,sun);
                if(code>0){dot(x+.065f,y+.035f,.072f,ink,.90f);dot(x-.035f,y+.065f,.081f,ink,.86f);}
            }else if(code>=45&&code<=99){
                dot(x-.07f,y+.018f,.066f,ink,.79f);dot(x,y-.012f,.093f,ink,.90f);
                dot(x+.07f,y+.035f,.073f,ink,.84f);
                if(code>=51)for(int i=0;i<3;++i)line(x-.06f+i*.06f,y+.11f,x-.09f+i*.06f,y+.20f,.013f,mark);
            }
        };
        if(!saved){
            label(tr(L"Weather · saved",L"الطقس · محفوظ"),.07f,.11f,.86f,.16f,.105f,ink);
            label(L"—",.09f,.27f,.82f,.37f,.34f,ink,L"Segoe UI");
            label(tr(L"No saved reading",L"لا توجد قراءة محفوظة"),.08f,.66f,.84f,.18f,.105f,muted);break;
        }
        auto stamp=text.substr(pos+1);auto next=stamp.find(L'\n');if(next!=wstring::npos)stamp.resize(next);
        const auto reading=text.substr(0,pos);
        if(pill){
            icon(.20f,.42f);
            label(reading,.34f,.08f,.59f,.46f,.37f,ink,L"Segoe UI");
            label(stamp,.30f,.57f,.64f,.19f,.12f,muted);
            label(L"Open-Meteo",.35f,.79f,.55f,.12f,.085f,muted);
        }else{
            icon(.50f,.24f);
            label(reading,.065f,.34f,.87f,.30f,.30f,ink,L"Segoe UI");
            label(stamp,.09f,.68f,.82f,.14f,.088f,muted);
            label(L"Open-Meteo",.12f,.82f,.76f,.10f,.075f,muted);
        }
        break;
    }
    case Kind::softScallopClock:
    case Kind::softClockCard:{
        const bool compact=face==Kind::softClockCard;
        const int mark=tone(dark?0xd8adff:0x754597);
        const int second=dark?0xffb7a8:0xa8474b;
        const float cx=.50f,cy=compact?.33f:.44f,radius=compact?.22f:.31f;
        if(compact)rect(.045f,.045f,.91f,.91f,.18f,mark,.18f);
        // Original scalloped medallion (overlapping lobes + center).
        for(int i=0;i<12;++i){
            auto p=polar(cx,cy,radius*.78f,float(i),12);
            dot(p.x/W,p.y/H,radius*.28f,mark);
        }
        dot(cx,cy,radius*.80f,mark);
        const int hand=fg(mark);
        auto center=at(cx,cy);
        auto hourTip=polar(cx,cy,radius*.52f,float(now.wHour%12)+now.wMinute/60.f,12);
        auto minuteTip=polar(cx,cy,radius*.72f,float(now.wMinute),60);
        stroke(center,hourTip,.042f,second);dot(hourTip.x/W,hourTip.y/H,.021f,second);
        stroke(center,minuteTip,.038f,hand);dot(minuteTip.x/W,minuteTip.y/H,.019f,hand);
        dot(cx,cy,.030f,hand);
        if(compact){
            label(hm,.06f,.61f,.88f,.19f,.19f,ink,L"Segoe UI");
            label(fullDate+L" · "+period,.06f,.81f,.88f,.12f,.075f,muted);
        }else label(hm+L" "+period,.06f,.83f,.88f,.13f,.115f,ink,L"Segoe UI");
        break;
    }
    case Kind::softBatteryPill:{
        const int mark=tone(dark?0xb9e6ae:0x477845);
        const int battery=num(stats,"battery",-1),supply=num(stats,"powerSource",-1),remaining=num(stats,"seconds",-1);
        rect(.045f,.07f,.91f,.86f,.40f,mark,dark?.20f:.16f);
        const int fill=cellFill(battery,100,100);
        rect(.08f,.24f,.50f,.48f,.15f,ink,.12f);
        rect(.59f,.38f,.025f,.20f,.025f,ink,.50f);
        rail(.11f,.60f,.44f,.055f,fill<0?-1.f:fill/100.f,mark);
        label(alternate&&remaining>=0&&battery>=0?duration(remaining):percent("battery"),.07f,.23f,.53f,.34f,.26f,ink,L"Segoe UI");
        label(tr(L"Battery",L"البطارية"),.64f,.19f,.28f,.24f,.15f,ink);
        label(battery<0?tr(L"Unavailable",L"غير متاحة"):supply==1?tr(L"Plugged in",L"متصلة بالشاحن"):supply==0?tr(L"On battery",L"على البطارية"):tr(L"Unknown source",L"مصدر غير معروف"),.62f,.48f,.32f,.32f,.11f,muted);
        break;
    }
    case Kind::softMediaTile:{
        const int mark=tone(dark?0xd7b4ff:0x8054b4);
        rect(.04f,.05f,.92f,.90f,.16f,mark,dark?.16f:.12f);
        label(tr(L"System media",L"وسائط النظام"),.07f,.07f,.86f,.15f,.13f,ink);
        // The audio output meter is not a track timeline or metadata.
        label(!output.available?tr(L"Audio unavailable",L"الصوت غير متاح"):output.raw<.01f?tr(L"Quiet",L"صامت"):tr(L"System audio level",L"مستوى صوت النظام"),.08f,.25f,.38f,.22f,.10f,muted);
        if(output.available){
            for(int i=0;i<18;++i){
                const float sample=std::clamp(output.trail[size_t(i)*33/17],0.f,1.f);
                const float ht=.035f+sample*.20f;
                rect(.49f+i*.023f,.37f-ht/2,.014f,ht,.011f,mark,.93f);
            }
        }else label(L"—",.49f,.23f,.40f,.24f,.18f,muted);
        for(int i=0;i<3;++i){
            const float x=i==0?.06f:i==1?.385f:.71f;
            const int fill=i==1?mark:ink;
            actionPlate(c,W*x,H*.55f,W*.23f,H*.37f,S*(i==1?.14f:.18f),fill,i==1?1.f:.10f);
            label(i==0?L"\uE892":i==1?L"\uE768":L"\uE893",x,.55f,.23f,.37f,.19f,i==1&&str(item,"controlStyle")!="outline"?fg(mark):ink,L"Segoe MDL2 Assets");
        }
        break;
    }
    case Kind::softResourceDial:{
        const int mark=tone(dark?0x9ad9c8:0x25796b);
        const string key=unitIndex==0?"cpu":unitIndex==1?"ram":"gpu";
        const int amount=num(stats,key,-1);
        dot(.50f,.48f,.405f,mark,.11f);
        arc(.50f,.48f,.355f,amount<0?0.f:float(amount)/100.f,mark,.038f,60);
        for(int i=0;i<12;++i)dot(polar(.50f,.48f,.29f,float(i),12).x/W,polar(.50f,.48f,.29f,float(i),12).y/H,.010f,ink,.45f);
        label(unitIndex==0?L"CPU":unitIndex==1?L"RAM":L"GPU",.12f,.20f,.76f,.18f,.13f,muted,L"Segoe UI");
        label(percent(key),.12f,.39f,.76f,.22f,.27f,ink,L"Segoe UI");
        label(tr(L"Click to switch",L"انقر للتبديل"),.10f,.84f,.80f,.11f,.075f,muted);
        break;
    }
    case Kind::softShortcuts:{
        const int mark=tone(dark?0xb9e5ad:0x4e834a);
        rect(.035f,.055f,.93f,.89f,.40f,mark,dark?.16f:.12f);
        const wchar_t* glyphs[]={L"\uECA5",L"\uE713",L"\uE8B7"};
        const wchar_t* names[]={tr(L"Widgets",L"الويدجت"),tr(L"Settings",L"الإعدادات"),tr(L"Files",L"الملفات")};
        for(int i=0;i<3;++i){
            const float x=i==0?.06f:i==1?.385f:.71f;
            actionPlate(c,W*x,H*.12f,W*.23f,H*.76f,S*.26f,i==1?mark:ink,i==1?1.f:.10f);
            const int fore=i==1&&str(item,"controlStyle")!="outline"?fg(mark):ink;
            label(glyphs[i],x,.17f,.23f,.35f,.23f,fore,L"Segoe MDL2 Assets");
            label(names[i],x,.53f,.23f,.25f,.10f,fore);
        }
        break;
    }
    case Kind::reactiveDisc:drawReactiveDisc(c,ink,bg,accent,preview);break;
    case Kind::liquidAudio:drawLiquidAudio(c,ink,bg,accent,preview);break;
    default:break;
    }
}
