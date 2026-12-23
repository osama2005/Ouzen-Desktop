#include "../Ouzen.Desktop.Profiles/ArabicFaces.hpp"
#include <cassert>
#include <iostream>
using namespace ouzen::arabic_faces;
int main(){
    for(const auto& d:designs){
        assert(kind(d.id)==d.kind);
        auto [w,h]=dimensions(d.id);assert(w==d.width&&h==d.height&&w<=320&&h<=208);
    }
    assert(kind("clock")==Kind::none&&kind("not-real")==Kind::none);
    assert((civilHijri({622,7,19})==Date{1,1,1}));
    assert((civilHijri({2023,7,19})==Date{1445,1,1}));
    assert((civilHijri({2024,3,11})==Date{1445,9,1}));
    assert((civilHijri({2024,3,12})==Date{1445,9,2}));
    assert((civilHijri({2000,2,30})==Date{0,0,0}));
    assert((civilHijri({2026,12,23})==Date{1448,7,13}));
    assert(weekday({2024,1,1})==1&&weekday({2026,12,23})==3);
    assert(monthDays(2024,2)==29&&monthDays(2100,2)==28&&monthDays(2000,2)==29);
    assert((shiftMonth({2024,12,15},1)==Date{2025,1,1}));
    assert((shiftMonth({2025,1,15},-1)==Date{2024,12,1}));
    assert(number(9,true,2)==L"٠٩" && number(25,false)==L"25");
    assert(time(0,7,9,true,false,true)==L"١٢:٠٧");
    assert(time(23,7,9,false,true,true)==L"٢٣:٠٧:٠٩");
    assert(time(13,40,0,true,false,false)==L"01:40");
    assert(weekdayName(3)==L"الأربعاء"&&monthName(9,true)==L"رمضان");
    int total=0;
    for(int year=1900;year<=2100;++year)for(int month=1;month<=12;++month)
        for(int day=1;day<=monthDays(year,month);++day){
            auto h=civilHijri({year,month,day});
            assert(h.year>0&&h.month>=1&&h.month<=12&&h.day>=1&&h.day<=30);
            assert(civilMonthStart(h.year,h.month)+h.day-1==jdn({year,month,day}));
            ++total;
        }
    std::cout<<"Arabic widget date/time, five face IDs and "<<total<<" civil-calendar dates passed.\n";
}
