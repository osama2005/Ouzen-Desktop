#pragma once
#include <algorithm>
#include <array>
#include <cmath>
#include <limits>
#include <numbers>
#include <optional>
#include <utility>

namespace ouzen::prayer {
// Original implementation of published solar-coordinate and altitude equations.
// US Naval Observatory, approximate solar coordinates (J2000, EqT, declination):
// https://aa.usno.navy.mil/faq/sun_approx
// NOAA GML, solar altitude geometry and conventional sunrise/sunset zenith:
// https://gml.noaa.gov/grad/solcalc/solareqns.PDF
// PrayTimes documentation, method parameters and shadow-factor interpretation:
// https://praytimes.org/docs/methods
// https://praytimes.org/docs/calculation
// No third-party program code copied. Approximate astronomical times, not an
// official local religious timetable; atmospheric/elevation differences matter.
// No high-latitude extrapolation, geolocation, network, or timezone database.

struct Date { int year,month,day; };
enum class Method { MWL, Egyptian, ISNA, Karachi };
enum class AsrSchool { Standard, Hanafi };
struct Times {
    // valid means inputs and civil-day transit are well formed; some or all
    // events can nevertheless be unavailable. Never substitute a clock time.
    bool valid=false;
    std::optional<int> fajr,sunrise,dhuhr,asr,maghrib,isha;
};
enum class Name { Fajr,Dhuhr,Asr,Maghrib,Isha };
struct Next { Name name; int minutes; };

inline constexpr bool leap(int y) noexcept { return y%4==0&&(y%100!=0||y%400==0); }
inline constexpr int monthLength(int y,int m) noexcept {
    constexpr std::array<int,12> lengths{31,28,31,30,31,30,31,31,30,31,30,31};
    return m>=1&&m<=12 ? lengths[static_cast<std::size_t>(m-1)]+(m==2&&leap(y)?1:0) : 0;
}
inline constexpr bool validDate(Date d) noexcept {
    return d.year>=1900&&d.year<=2100&&d.month>=1&&d.month<=12&&d.day>=1&&d.day<=monthLength(d.year,d.month);
}
inline std::optional<Date> shiftDate(Date d,int days) noexcept {
    if(!validDate(d)||days < -73415||days > 73415)return {};
    while(days>0){
        ++d.day;
        if(d.day>monthLength(d.year,d.month)){d.day=1;if(++d.month>12){d.month=1;++d.year;}}
        if(!validDate(d))return {};
        --days;
    }
    while(days<0){
        if(--d.day<1){if(--d.month<1){d.month=12;--d.year;}d.day=monthLength(d.year,d.month);}
        if(!validDate(d))return {};
        ++days;
    }
    return d;
}
// Values are signed minutes relative to the selected date's local midnight.
// Display a day marker whenever dayOffset is nonzero; never silently wrap.
inline constexpr int clockMinute(int minute) noexcept {const int m=minute%1440;return m<0?m+1440:m;}
inline constexpr int dayOffset(int minute) noexcept {return minute/1440-(minute%1440<0?1:0);}

namespace detail {
constexpr double pi=std::numbers::pi_v<double>;
constexpr double radians(double degrees) noexcept {return degrees*pi/180.0;}
constexpr double degrees(double r) noexcept {return r*180.0/pi;}
struct Solar { double equationMinutes,declination; };
struct Angles { double fajr,isha; };
inline std::optional<Angles> angles(Method m) noexcept {
    switch(m){
        case Method::MWL:return Angles{18.0,17.0};
        case Method::Egyptian:return Angles{19.5,17.5};
        case Method::ISNA:return Angles{15.0,15.0};
        case Method::Karachi:return Angles{18.0,18.0};
    }
    return {};
}
inline constexpr double julianMidnight(Date d) noexcept {
    // Gregorian Julian day number is an integer at noon; subtract half-day.
    const int a=(14-d.month)/12;
    const int y=d.year+4800-a,m=d.month+12*a-3;
    return static_cast<double>(d.day+(153*m+2)/5+365*y+y/4-y/100+y/400-32045)-0.5;
}
inline Solar solarAt(double jd) noexcept {
    const double t=jd-2451545.0;
    const double anomaly=radians(std::remainder(357.529+0.98560028*t,360.0));
    const double meanLon=std::remainder(280.459+0.98564736*t,360.0);
    const double ecliptic=radians(meanLon+1.915*std::sin(anomaly)+0.020*std::sin(2*anomaly));
    const double obliquity=radians(23.439-0.00000036*t);
    const double ra=degrees(std::atan2(std::sin(ecliptic)*std::cos(obliquity),std::cos(ecliptic)));
    // Difference is a small signed angle; remainder avoids the 24h RA wrap.
    return {4*std::remainder(meanLon-ra,360.0),std::asin(std::sin(obliquity)*std::sin(ecliptic))};
}
inline std::optional<double> hourAngle(double phi,double declination,double altitude) noexcept {
    const double denom=std::cos(phi)*std::cos(declination);
    if(!std::isfinite(denom)||denom<1e-12)return {};
    const double cosine=(std::sin(altitude)-std::sin(phi)*std::sin(declination))/denom;
    // No geometric crossing when cosine lies outside [-1,1]. Very near
    // tangency a unique minute is too unstable to claim from this model.
    if(!std::isfinite(cosine)||cosine<=-1+1e-10||cosine>=1-1e-10)return {};
    return degrees(std::acos(cosine));
}
inline std::optional<int> rounded(std::optional<double> minute) noexcept {
    if(!minute||!std::isfinite(*minute)||*minute < -720.1||*minute > 2160.1)return {};
    return static_cast<int>(std::lround(*minute));
}
} // namespace detail

inline Times calculate(Date date,double latitude,double longitude,int utcOffsetMinutes,
    Method method=Method::MWL,AsrSchool school=AsrSchool::Standard) noexcept {
    using namespace detail;
    Times result;
    const auto methodAngles=angles(method);
    if(!validDate(date)||!std::isfinite(latitude)||!std::isfinite(longitude)||
        std::abs(latitude)>=90.0||std::abs(longitude)>180.0||
        utcOffsetMinutes < -720||utcOffsetMinutes > 840||!methodAngles||
        (school!=AsrSchool::Standard&&school!=AsrSchool::Hanafi))return result;
    // The date is local to the selected location and *fixed* chosen offset.
    // Work in true continuous UTC for each iteration across date/year edges.
    const double utcMidnight=julianMidnight(date)-utcOffsetMinutes/1440.0;
    const auto atMinute=[&](double minute){return solarAt(utcMidnight+minute/1440.0);};
    const double nominalNoon=720.0+utcOffsetMinutes-4.0*longitude;
    // Find the actual transit lying inside this selected civil date. This
    // handles offsets crossing the international date line rather than
    // incorrectly clamping/wrapping an event from another astronomical day.
    std::optional<double> noon;
    double base=0;
    for(int k=-2;k<=2;++k){
        const double cycle=nominalNoon+1440.0*k;
        double guess=cycle;
        for(int i=0;i<8;++i)guess=cycle-atMinute(guess).equationMinutes;
        if(guess>=0&&guess<1440){
            if(noon)return result; // rare ambiguous civil-day transit: refuse
            noon=guess;base=cycle;
        }
    }
    if(!noon)return result;
    result.valid=true;
    const double phi=radians(latitude);
    const auto crossing=[&](double altitude,bool before)->std::optional<double>{
        double guess=*noon;
        // Re-evaluate the Sun's position at the estimated actual event,
        // not the same declination at every prayer throughout the day.
        for(int i=0;i<24;++i){
            const Solar s=atMinute(guess);
            const auto h=hourAngle(phi,s.declination,altitude);
            if(!h)return {};
            const double next=base-s.equationMinutes+(before?-4.0:4.0)*(*h);
            if(!std::isfinite(next)||std::abs(next-*noon)>721.0)return {};
            if(std::abs(next-guess)<0.005){
                if(before?next>=*noon:next<=*noon)return {};
                return next;
            }
            guess=next;
        }
        // Nonconvergent solution near polar/tangent day: no invented time.
        return {};
    };
    const auto rise=crossing(radians(-0.833),true);
    const auto set=crossing(radians(-0.833),false);
    // No supported ordinary-prayer schedule if the apparent Sun does not
    // both rise and set. High-latitude jurisprudential estimates are not
    // inferred or selected automatically.
    if(!rise||!set)return result;
    result.sunrise=rounded(rise);result.maghrib=rounded(set);result.dhuhr=rounded(noon);
    const auto fajr=crossing(radians(-methodAngles->fajr),true);
    if(fajr&&*fajr<*rise)result.fajr=rounded(fajr);
    const auto isha=crossing(radians(-methodAngles->isha),false);
    if(isha&&*isha>*set)result.isha=rounded(isha);
    // Asr target altitude corresponds to noon shadow + selected factor.
    // Below-horizon solar noon does not support this shadow definition.
    const double delta=std::abs(phi-atMinute(*noon).declination);
    if(delta<pi/2){
        const double factor=school==AsrSchool::Hanafi?2.0:1.0;
        const double target=std::atan(1.0/(factor+std::tan(delta)));
        const auto asr=crossing(target,false);
        if(asr&&*asr<*set)result.asr=rounded(asr);
    }
    return result;
}

inline bool complete(const Times& t) noexcept {
    if(!t.valid)return false;
    const std::array<std::optional<int>,6> events{t.fajr,t.sunrise,t.dhuhr,t.asr,t.maghrib,t.isha};
    int previous=-721;
    for(const auto& event:events){
        if(!event||*event<previous||*event< -720||*event>2160)return false;
        previous=*event;
    }
    return true;
}
inline std::optional<Next> nextPrayer(const Times& yesterday,const Times& today,const Times& tomorrow,int nowMinute) noexcept {
    // Fixed offset across these three dates. A missing event could otherwise
    // be earlier than a known event, so don't advertise a false "next" time.
    if(nowMinute<0||nowMinute>=1440||!complete(yesterday)||!complete(today)||!complete(tomorrow))return {};
    std::optional<Next> best;
    const std::array<const Times*,3> schedules{&yesterday,&today,&tomorrow};
    for(int i=0;i<3;++i){
        const auto& t=*schedules[static_cast<std::size_t>(i)];
        const std::array<std::pair<Name,int>,5> events{{
            {Name::Fajr,*t.fajr},{Name::Dhuhr,*t.dhuhr},{Name::Asr,*t.asr},
            {Name::Maghrib,*t.maghrib},{Name::Isha,*t.isha}
        }};
        for(const auto& [name,minute]:events){
            const int remaining=minute+(i-1)*1440-nowMinute;
            if(remaining>=0&&(!best||remaining<best->minutes))best=Next{name,remaining};
        }
    }
    return best;
}
} // namespace ouzen::prayer
