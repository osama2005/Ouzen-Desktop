// Original Arabic typographic clock/date designs. Part of Panel.
// The native preview and live desktop use this same renderer.
void drawArabic(Canvas& c,int ink,int bg,int accent,const SYSTEMTIME& now){
    using arabic_faces::Kind;
    using arabic_faces::Date;
    const auto kind=arabic_faces::kind(type);
    const bool numerals=flag(item,"arabicDigits",true),twelve=flag(item,"clock12",false)!=alternate,seconds=flag(item,"seconds",false);
    const auto family=wide(item,"font","Harmattan");
    const float W=w,H=h;
    const auto date=Date{now.wYear,now.wMonth,now.wDay};
    const float sizeScale=std::clamp(num(item,"size",21,9,136)/21.f,.66f,1.18f);
    // Proportional layout keeps all text inside card even at small sizes.
    auto label=[&](const wstring& text,float x,float y,float width,float height,float pxSize,int color,bool arabic=true){
        float em=std::max(6.f,std::min({pxSize*sizeScale,height*.92f,width*.7f})/std::max(.5f,scale));
        c.label(text,x,y,width,height,em,color,family,false,arabic);
    };
    auto number=[&](int value,int pad=1){return arabic_faces::number(value,numerals,pad);};
    auto weekday=arabic_faces::weekdayName(now.wDayOfWeek);
    auto clockText=wstring(L"\u200e")+arabic_faces::time(now.wHour,now.wMinute,now.wSecond,twelve,seconds,numerals)+L"\u200e";
    auto line=[&](float x,float y,float X,float Y){
        if(c.rt)c.rt->DrawLine(D2D1::Point2F(x,y),D2D1::Point2F(X,Y),c.color(ink,.19f),std::max(1.f,scale));
    };
    const float pad=W*.065f;
    const int contrast=((accent>>16&255)*3+(accent>>8&255)*6+(accent&255))>1450?0x141619:0xffffff;
    if(kind==Kind::weekday){
        label(weekday,pad,H*.02f,W-pad*2,H*.59f,std::min(H*.50f,W*.20f),ink);
        line(W*.28f,H*.62f,W*.72f,H*.62f);
        const auto zone=twelve?(now.wHour<12?L" ص":L" م"):L"";
        label(clockText+zone, W*.30f,H*.64f,W*.40f,H*.31f,std::min(H*.27f,W*(seconds?.065f:.10f)),accent,false);
    }else if(kind==Kind::clock){
        label(clockText,pad,H*.035f,W-pad*2,H*.60f,std::min(H*.54f,W*(seconds?.16f:.25f)),ink,false);
        const auto period=twelve?(now.wHour<12?L"صباحًا":L"مساءً"):L"";
        label(period,W*.08f,H*.63f,W*.26f,H*.25f,H*.16f,accent);
        label(weekday+L"  ·  "+arabic_faces::monthName(now.wMonth),W*.31f,H*.63f,W*.61f,H*.25f,H*.18f,ink);
        const float left=W*.12f,right=W*.88f,y=H*.91f;
        if(c.rt){
            c.rt->DrawLine(D2D1::Point2F(left,y),D2D1::Point2F(right,y),c.color(ink,.14f),std::max(scale,1.f));
            c.rt->DrawLine(D2D1::Point2F(left,y),D2D1::Point2F(left+(right-left)*now.wMinute/60.f,y),c.color(accent),std::max(scale*2.f,1.f));
        }
    }else if(kind==Kind::date){
        label(weekday,pad,H*.025f,W-pad*2,H*.28f,std::min(H*.22f,W*.22f),ink);
        label(number(now.wDay),pad,H*.25f,W-pad*2,H*.49f,H*.47f,accent,false);
        line(W*.20f,H*.75f,W*.80f,H*.75f);
        label(arabic_faces::monthName(now.wMonth),pad,H*.76f,W-pad*2,H*.20f,H*.15f,ink);
    }else if(kind==Kind::dualDate){
        const auto hijri=arabic_faces::civilHijri(date);
        label(weekday,pad,H*.01f,W-pad*2,H*.22f,H*.21f,ink);
        line(W*.50f,H*.27f,W*.50f,H*.91f);
        const float col=W*.44f;
        label(arabic_faces::monthName(date.month),W*.54f,H*.24f,col,H*.22f,H*.17f,ink);
        label(number(date.day),W*.54f,H*.44f,col,H*.36f,H*.34f,accent,false);
        label(L"ميلادي  "+number(date.year),W*.54f,H*.80f,col,H*.17f,H*.13f,ink);
        if(hijri.year>0){
            label(arabic_faces::monthName(hijri.month,true),W*.02f,H*.24f,col,H*.22f,H*.17f,ink);
            label(number(hijri.day),W*.02f,H*.44f,col,H*.36f,H*.34f,ink,false);
            label(L"هجري حسابي  "+number(hijri.year),W*.02f,H*.80f,col,H*.17f,H*.13f,ink);
        }else label(L"غير متاح",W*.02f,H*.35f,col,H*.48f,H*.20f,ink);
    }else if(kind==Kind::month){
        auto shown=arabic_faces::shiftMonth(date,shift);
        label(arabic_faces::monthName(shown.month)+L"  "+number(shown.year),W*.12f,H*.02f,W*.76f,H*.17f,H*.135f,ink);
        label(L"‹",0,H*.02f,W*.12f,H*.17f,H*.13f,accent,false);
        label(L"›",W*.88f,H*.02f,W*.12f,H*.17f,H*.13f,accent,false);
        const float dx=(W-2*pad)/7,dy=H*.105f;
        constexpr const wchar_t* names[]={L"ح",L"ن",L"ث",L"ر",L"خ",L"ج",L"س"};
        for(int i=0;i<7;++i)
            label(names[i],pad+(6-i)*dx,H*.20f,dx,dy,H*.085f,accent);
        const int start=arabic_faces::weekday(shown);
        for(int day=1;day<=arabic_faces::monthDays(shown.year,shown.month);++day){
            const int slot=start+day-1;
            float x=pad+(6-slot%7)*dx,y=H*.31f+(slot/7)*dy;
            bool today=shown.year==date.year&&shown.month==date.month&&day==date.day;
            if(today){
                if(c.rt)c.rt->FillEllipse(D2D1::Ellipse(D2D1::Point2F(x+dx/2,y+dy/2),std::min(dx,dy)*.46f,std::min(dx,dy)*.46f),c.color(accent));
                else c.fill({int(x),int(y),int(x+dx),int(y+dy)},accent);
            }
            label(number(day),x,y,dx,dy,H*.09f,today?contrast:ink,false);
        }
    }
}
