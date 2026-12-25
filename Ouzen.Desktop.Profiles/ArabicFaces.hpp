#pragma once
#include <array>
#include <algorithm>
#include <string>
#include <string_view>
#include <utility>
#include <cstdint>

namespace ouzen::arabic_faces {
enum class Kind { none, weekday, clock, date, dualDate, month, prayer };
struct Design {std::string_view id;Kind kind;int width,height;};
constexpr std::array<Design,6> designs{{
    {"arabic_weekday",Kind::weekday,320,136},
    {"arabic_clock",Kind::clock,320,136},
    {"arabic_date",Kind::date,208,208},
    {"arabic_dualdate",Kind::dualDate,320,136},
    {"arabic_month",Kind::month,208,208},
    {"arabic_prayer",Kind::prayer,320,208}
}};
constexpr Kind kind(std::string_view id){
    for(auto design:designs)if(design.id==id)return design.kind;
    return Kind::none;
}
constexpr std::pair<int,int> dimensions(std::string_view id){
    for(auto design:designs)if(design.id==id)return {design.width,design.height};
    return {0,0};
}
constexpr bool clock(Kind kind){return kind==Kind::clock||kind==Kind::weekday;}
struct Date{int year,month,day;};
constexpr bool operator==(Date a,Date b){return a.year==b.year&&a.month==b.month&&a.day==b.day;}
constexpr bool leap(int y){return y%4==0&&(y%100!=0||y%400==0);}
constexpr int monthDays(int y,int m){
    constexpr int lengths[]={31,28,31,30,31,30,31,31,30,31,30,31};
    return m>=1&&m<=12?lengths[m-1]+(m==2&&leap(y)):0;
}
constexpr bool valid(Date d){return d.year>=1&&d.year<=9999&&d.month>=1&&d.month<=12&&d.day>=1&&d.day<=monthDays(d.year,d.month);}
constexpr int64_t jdn(Date date){
    int a=(14-date.month)/12,y=date.year+4800-a,m=date.month+12*a-3;
    return date.day+(153*m+2)/5+365LL*y+y/4-y/100+y/400-32045;
}
constexpr int weekday(Date d){return int((jdn(d)+1)%7);} // Sunday = 0
constexpr int64_t civilEpoch=1948440; // 1 Muharram 1 AH, tabular civil Islamic calendar.
constexpr int64_t civilMonthStart(int y,int m){return civilEpoch+354LL*(y-1)+(3LL+11LL*y)/30+29LL*(m-1)+m/2;}
constexpr Date civilHijri(Date gregorian){
    if(!valid(gregorian)||jdn(gregorian)<civilEpoch)return {0,0,0};
    int64_t jd=jdn(gregorian),days=jd-civilEpoch;
    int y=int((30*days+10646)/10631);
    while(civilMonthStart(y+1,1)<=jd)++y;
    while(y>1&&civilMonthStart(y,1)>jd)--y;
    int m=1;while(m<12&&civilMonthStart(y,m+1)<=jd)++m;
    return {y,m,int(jd-civilMonthStart(y,m)+1)};
}
constexpr Date shiftMonth(Date d,int shift){
    int absolute=std::clamp((d.year-1)*12+d.month-1+shift,0,9999*12-1);
    return {absolute/12+1,absolute%12+1,1};
}
inline std::wstring weekdayName(int day){
    static constexpr const wchar_t* words[]={L"الأحد",L"الاثنين",L"الثلاثاء",L"الأربعاء",L"الخميس",L"الجمعة",L"السبت"};
    return day>=0&&day<7?words[day]:L"";
}
inline std::wstring monthName(int month,bool hijri=false){
    static constexpr const wchar_t* gregorian[]={L"يناير",L"فبراير",L"مارس",L"أبريل",L"مايو",L"يونيو",L"يوليو",L"أغسطس",L"سبتمبر",L"أكتوبر",L"نوفمبر",L"ديسمبر"};
    static constexpr const wchar_t* civil[]={L"محرم",L"صفر",L"ربيع الأول",L"ربيع الآخر",L"جمادى الأولى",L"جمادى الآخرة",L"رجب",L"شعبان",L"رمضان",L"شوال",L"ذو القعدة",L"ذو الحجة"};
    return month>=1&&month<=12?(hijri?civil:gregorian)[month-1]:L"";
}
inline std::wstring number(int value,bool arabic,int minWidth=1){
    auto text=std::to_wstring(value);
    if(value>=0&&text.size()<size_t(minWidth))text.insert(0,minWidth-text.size(),L'0');
    if(arabic)for(auto& c:text)if(c>=L'0'&&c<=L'9')c=wchar_t(0x660+c-L'0');
    return text;
}
inline std::wstring time(int hour,int minute,int second,bool twelve,bool seconds,bool arabic){
    int display=twelve?(hour%12==0?12:hour%12):hour;
    auto s=number(display,arabic,2)+L":"+number(minute,arabic,2);
    if(seconds)s+=L":"+number(second,arabic,2);
    return s;
}
} // namespace ouzen::arabic_faces
