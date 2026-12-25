#include "../Ouzen.Desktop.Widgets/PrayerTimes.hpp"
#include <iostream>
#include <stdexcept>
using namespace ouzen::prayer;
int main(){
    int n=0;
    auto check=[&](bool ok,const char* msg){
        if(!ok)throw std::runtime_error(msg);
        ++n;std::cout<<"PASS "<<msg<<"\n";
    };
    auto near=[&](std::optional<int> actual,int expected,const char* msg){
        check(actual&&std::abs(*actual-expected)<=2,msg);
    };
    // Independent Timeanddate astronomical calculation tables, not prayer
    // timetables; 18-degree dawn/dusk agree with the Karachi convention.
    // Fixed reference location/date and actual table values, 2-minute
    // tolerance for small coordinate/refraction/model differences:
    // https://www.timeanddate.com/sun/uk/london?month=3&year=2025
    // March 20: dawn 04:09, rise 06:02, transit 12:07, set 18:13, dusk 20:07.
    const auto london=calculate({2025,3,20},51.5074,-0.1278,0,Method::Karachi);
    check(complete(london),"London equinox ordinary day complete");
    near(london.fajr,249,"London independent astronomical dawn");
    near(london.sunrise,362,"London independent sunrise");
    near(london.dhuhr,727,"London independent solar transit");
    near(london.maghrib,1093,"London independent sunset");
    near(london.isha,1207,"London independent astronomical dusk");
    // https://www.timeanddate.com/sun/australia/sydney?month=12
    // 2026 Dec 21: 03:56 / 05:40 / 12:53 / 20:05 / 21:49 (UTC+11)
    const auto sydney=calculate({2026,12,21},-33.8688,151.2093,660,Method::Karachi);
    check(complete(sydney),"Southern hemisphere summer-solstice schedule complete");
    near(sydney.fajr,236,"Sydney independent astronomical dawn");
    near(sydney.sunrise,340,"Sydney independent sunrise");
    near(sydney.dhuhr,773,"Sydney independent solar transit");
    near(sydney.maghrib,1205,"Sydney independent sunset");
    near(sydney.isha,1309,"Sydney independent astronomical dusk");
    // https://www.timeanddate.com/sun/egypt/cairo
    // 2026 Dec 21: 05:21 / 06:46 / 11:53 / 16:59 / 18:25 (UTC+2).
    const Date d{2026,12,21};
    const auto cairo=calculate(d,30.0444,31.2357,120,Method::Karachi);
    check(complete(cairo),"Cairo winter-solstice schedule complete");
    near(cairo.fajr,321,"Cairo independent astronomical dawn");
    near(cairo.sunrise,406,"Cairo independent sunrise");
    near(cairo.dhuhr,713,"Cairo independent solar transit");
    near(cairo.maghrib,1019,"Cairo independent sunset");
    near(cairo.isha,1105,"Cairo independent astronomical dusk");
    const auto mwl=calculate(d,30.0444,31.2357,120,Method::MWL);
    const auto egypt=calculate(d,30.0444,31.2357,120,Method::Egyptian);
    const auto isna=calculate(d,30.0444,31.2357,120,Method::ISNA);
    const auto hanafi=calculate(d,30.0444,31.2357,120,Method::MWL,AsrSchool::Hanafi);
    check(complete(mwl)&&complete(egypt)&&complete(isna)&&complete(hanafi),"All supported conventions complete on ordinary location");
    check(*egypt.fajr<*mwl.fajr&&*mwl.fajr<*isna.fajr,"Wider dawn angle produces earlier Fajr");
    check(*isna.isha<*mwl.isha&&*mwl.isha<*egypt.isha&&*egypt.isha<*cairo.isha,"Wider dusk angle produces later Isha");
    check(egypt.dhuhr==mwl.dhuhr&&isna.sunrise==mwl.sunrise&&cairo.maghrib==mwl.maghrib,"Method affects twilight, not transit or sunset");
    check(*hanafi.asr>*mwl.asr&&*hanafi.asr<*hanafi.maghrib,"Hanafi shadow factor yields later Asr before sunset");
    // Independent check of noon shadow-angle geometry from the published
    // formula with equatorial, near-equinox reference: factor 1 ~3 hours
    // and factor 2 ~4h 14m after noon (declination is close to zero).
    const auto equator=calculate({2025,3,20},0,0,0);
    const auto eqH=calculate({2025,3,20},0,0,0,Method::MWL,AsrSchool::Hanafi);
    check(complete(equator)&&complete(eqH),"Equator equinox valid");
    check(std::abs((*equator.asr-*equator.dhuhr)-180)<=2,"Standard equatorial equinox shadow test");
    check(std::abs((*eqH.asr-*eqH.dhuhr)-254)<=2,"Hanafi equatorial equinox shadow test");
    const auto offset=calculate(d,30.0444,31.2357,180,Method::MWL);
    check(complete(offset)&&*offset.fajr==*mwl.fajr+60&&*offset.isha==*mwl.isha+60&&*offset.dhuhr==*mwl.dhuhr+60,"Explicit UTC offset moves identical physical events exactly");
    const auto half=calculate(d,30.0444,31.2357,330,Method::MWL);
    check(complete(half)&&*half.asr==*mwl.asr+210,"Fractional-hour offset supported in integer minutes");
    const auto dateLine=calculate({2024,12,31},-17.7134,178.065,780,Method::MWL);
    check(complete(dateLine)&&*dateLine.sunrise>=0&&*dateLine.dhuhr>600&&*dateLine.dhuhr<900,"Date-line location and east UTC offset on year boundary");
    const auto shifted=calculate(d,30.0444,150,-60,Method::MWL);
    check(complete(shifted)&&dayOffset(*shifted.fajr)==-1&&clockMinute(*shifted.fajr)>0,"Unusual fixed offset preserves previous-day Fajr instead of silently wrapping");
    const auto late=calculate(d,30.0444,-30,600,Method::MWL);
    check(complete(late)&&dayOffset(*late.isha)==1&&clockMinute(*late.isha)<1000,"Unusual fixed offset preserves next-day Isha");
    check(clockMinute(-1)==1439&&dayOffset(-1)==-1&&clockMinute(1440)==0&&dayOffset(1440)==1&&dayOffset(-1440)==-1,"Signed minute normalization");
    const auto high=calculate({2026,6,21},51.5074,-0.1278,60,Method::Karachi);
    check(high.valid&&high.sunrise&&high.maghrib&&high.dhuhr&&high.asr&&!high.fajr&&!high.isha,"Persistent high-latitude twilight unavailable, ordinary daytime retained");
    const auto polar=calculate({2026,6,21},78.2232,15.6469,120);
    check(polar.valid&&!polar.fajr&&!polar.sunrise&&!polar.dhuhr&&!polar.asr&&!polar.maghrib&&!polar.isha,"Midnight sun has no fabricated ordinary schedule");
    const auto polarNight=calculate({2026,12,21},78.2232,15.6469,60);
    check(polarNight.valid&&!polarNight.sunrise&&!polarNight.isha,"Polar night unavailable without inferred adjustment");
    check(!calculate(d,std::numeric_limits<double>::quiet_NaN(),0,0).valid&&!calculate(d,90,0,0).valid&&!calculate(d,0,181,0).valid,"Invalid and nonfinite coordinates rejected");
    check(!calculate(d,0,0,-721).valid&&!calculate(d,0,0,841).valid,"Unsupported UTC offsets rejected");
    check(!calculate({2026,2,29},0,0,0).valid&&!calculate({1899,12,31},0,0,0).valid&&!calculate({2101,1,1},0,0,0).valid,"Invalid and out-of-range dates rejected");
    check(!calculate(d,0,0,0,static_cast<Method>(99)).valid&&!calculate(d,0,0,0,Method::MWL,static_cast<AsrSchool>(99)).valid,"Unknown rule methods rejected");
    check(validDate({2000,2,29})&&!validDate({1900,2,29})&&!validDate({2100,2,29}),"Gregorian century leap rules");
    const auto leapDay=shiftDate({2024,2,28},1);
    check(leapDay&&leapDay->month==2&&leapDay->day==29,"Date shift to leap day");
    const auto nextYear=shiftDate({2026,12,31},1),priorYear=shiftDate({2027,1,1},-1);
    check(nextYear&&nextYear->year==2027&&nextYear->month==1&&nextYear->day==1&&priorYear&&priorYear->year==2026&&priorYear->month==12&&priorYear->day==31,"Date shifts across years in both directions");
    check(!shiftDate({2100,12,31},1)&&!shiftDate({1900,1,1},-1),"Do not extrapolate beyond published date range");
    const auto previous=calculate({2026,12,20},30.0444,31.2357,120);
    const auto tomorrow=calculate({2026,12,22},30.0444,31.2357,120);
    const auto beforeFajr=nextPrayer(previous,mwl,tomorrow,0);
    check(beforeFajr&&beforeFajr->name==Name::Fajr&&beforeFajr->minutes==*mwl.fajr,"Next Fajr from local midnight");
    const auto atFajr=nextPrayer(previous,mwl,tomorrow,*mwl.fajr);
    check(atFajr&&atFajr->name==Name::Fajr&&atFajr->minutes==0,"Prayer due now yields zero");
    const auto pastFajr=nextPrayer(previous,mwl,tomorrow,*mwl.fajr+1);
    check(pastFajr&&pastFajr->name==Name::Dhuhr&&pastFajr->minutes==*mwl.dhuhr-*mwl.fajr-1,"Sunrise is not labeled a prayer");
    const auto afterLast=nextPrayer(previous,mwl,tomorrow,1439);
    check(afterLast&&afterLast->name==Name::Fajr&&afterLast->minutes==*tomorrow.fajr+1,"Next prayer after Isha uses tomorrow's actual calculated Fajr");
    const Times prevCross{true,200,300,760,950,1300,1460};
    const Times nowCross{true,-30,60,450,700,950,1100};
    const Times futureCross{true,-32,58,448,698,948,1098};
    const auto cross=nextPrayer(prevCross,nowCross,futureCross,0);
    check(cross&&cross->name==Name::Isha&&cross->minutes==20,"Previous-day schedule may contain actual next civil-day Isha");
    check(!nextPrayer(previous,high,tomorrow,0)&&!nextPrayer(previous,mwl,tomorrow,1440),"Missing times or invalid now refuse false next claim");
    std::cout<<n<<" checks passed\n";
}
