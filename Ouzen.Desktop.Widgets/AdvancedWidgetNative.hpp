#pragma once
#include "AdvancedWidgetRules.hpp"
#include <powrprof.h>
#include <cstdio>

namespace ouzen::panels {
inline bool advancedType(const string& type){
    return contains({"weeklyweather","appointments","worldcities","powerdetail","launchergroup"},type);
}
inline vector<wstring> boundedRows(wstring text,size_t maxRows,size_t maxChars=4096){
    vector<wstring> rows;
    if(text.size()>maxChars)return rows;
    size_t pos=0;
    while(pos<text.size()&&rows.size()<maxRows){
        auto end=text.find(L'\n',pos);
        auto row=text.substr(pos,end==wstring::npos?wstring::npos:end-pos);
        if(!row.empty()&&row.back()==L'\r')row.pop_back();
        if(!row.empty())rows.push_back(row);
        if(end==wstring::npos)break;
        pos=end+1;
    }
    return rows;
}
inline bool advancedTarget(const string& file){
    return localPath(file)&&contains({".exe",".lnk"},extension(file))&&
        file.find('"')==string::npos&&file.find('\n')==string::npos&&file.find('\r')==string::npos;
}
inline vector<wstring> advancedTargets(const J& item){
    vector<wstring> rows;
    auto& items=get(item,"items");if(!items.is_array())return rows;
    for(auto& v:items){
        if(rows.size()>=8)break;
        if(v.is_string()&&advancedTarget(v.get<string>()))rows.push_back(ws(v.get<string>()));
    }
    return rows;
}
inline wstring advancedLocalMinute(SYSTEMTIME s){
    wchar_t temp[24]{};
    swprintf_s(temp,L"%04u-%02u-%02u %02u:%02u",unsigned(s.wYear),unsigned(s.wMonth),unsigned(s.wDay),unsigned(s.wHour),unsigned(s.wMinute));
    return temp;
}
inline vector<wstring> appointmentRows(const J& item,SYSTEMTIME now){
    vector<wstring> result;
    const auto stamp=advancedLocalMinute(now);
    for(auto& row:boundedRows(wide(item,"appointments"),12)){
        if(row.size()<20||row.size()>104||row.substr(16,3)!=L" | ")continue;
        const auto date=row.substr(0,16);
        if(date<stamp)continue;
        result.push_back(row);
    }
    std::sort(result.begin(),result.end());
    if(result.size()>5)result.resize(5);
    return result;
}
inline const std::map<wstring,DYNAMIC_TIME_ZONE_INFORMATION>& installedZones(){
    // Windows provides authoritative zone keys and historical DST rules.
    // Enumerate once, lazily on first clock, never poll the registry each paint.
    static const auto zones=[](){
        std::map<wstring,DYNAMIC_TIME_ZONE_INFORMATION> result;
        for(DWORD i=0;i<1024;i++){
            DYNAMIC_TIME_ZONE_INFORMATION z{};
            if(EnumDynamicTimeZoneInformation(i,&z)!=ERROR_SUCCESS)break;
            if(*z.TimeZoneKeyName)result.emplace(z.TimeZoneKeyName,z);
        }
        return result;
    }();
    return zones;
}
inline vector<wstring> worldRows(const J& item){
    SYSTEMTIME utc{};GetSystemTime(&utc);
    vector<wstring> result;
    const auto& zones=installedZones();
    for(auto& id:boundedRows(wide(item,"cityZones"),6,1024)){
        auto found=zones.find(id);
        SYSTEMTIME time{};
        if(found==zones.end())result.push_back(id+L"   —");
        else {
            auto zone=found->second;
            if(SystemTimeToTzSpecificLocalTimeEx(&zone,&utc,&time)){
                auto title=wstring(zone.StandardName);
                if(title.empty())title=id;
                result.push_back(title+L"   "+two(time.wHour)+L":"+two(time.wMinute)+L"  "+two(time.wDay)+L"/"+two(time.wMonth));
            }else result.push_back(id+L"   —");
        }
    }
    return result;
}
inline wstring actualBatteryWatts(){
    // The Win32 SystemBatteryState Rate is a signed milli-watt reading.
    // Load only the System32 library; no dependency installation, no process
    // inspection, no battery state changes. Aggregate system battery only.
    using Fn=LONG(WINAPI*)(POWER_INFORMATION_LEVEL,PVOID,ULONG,PVOID,ULONG);
    static HMODULE module=LoadLibraryExW(L"powrprof.dll",nullptr,LOAD_LIBRARY_SEARCH_SYSTEM32);
    static Fn fn=module?reinterpret_cast<Fn>(GetProcAddress(module,"CallNtPowerInformation")):nullptr;
    static ULONGLONG sampled=0;
    static wstring result=L"—";
    auto now=GetTickCount64();if(sampled&&now-sampled<5000)return result;sampled=now;
    SYSTEM_BATTERY_STATE reading{};
    result=L"—";
    if(!fn||fn(SystemBatteryState,nullptr,0,&reading,sizeof(reading))!=0)return result;
    auto rate=static_cast<LONG>(reading.Rate);
    if(!advanced_widget::eligibleRate(reading.BatteryPresent!=FALSE,reading.Charging!=FALSE,reading.Discharging!=FALSE,rate))return result;
    wchar_t text[48]{};
    swprintf_s(text,L"%+.1f W",double(rate)/1000.0);
    return result=text;
}
inline vector<wstring> powerRows(){
    const int presence=num(stats,"batteryPresence",-1,-1,1);
    if(presence==0)return {tr(L"No battery detected",L"لا توجد بطارية")};
    const int source=num(stats,"powerSource",-1,-1,1);
    wstring state=source<0?tr(L"Source unknown",L"مصدر الطاقة غير معروف"):
        source==1?tr(L"Plugged in",L"متصل بالكهرباء"):tr(L"On battery",L"على البطارية");
    if(stats.contains("charging")&&flag(stats,"charging"))state+=tr(L" · Charging",L" · يشحن");
    int seconds=num(stats,"seconds",-1,-1,INT_MAX);
    return {value("battery",L"%")+L" · "+state,
            tr(L"Battery rate (reported): ",L"معدل البطارية (مُبلّغ): ")+actualBatteryWatts(),
            tr(L"Time left (OS estimate): ",L"المتبقي (تقدير النظام): ")+(seconds>=0&&source==0?duration(seconds):L"—")};
}
inline vector<wstring> advancedWidgetRows(const J& item,const string& type){
    if(type=="weeklyweather"){
        auto rows=boundedRows(wide(item,"weeklyLines"),7,1024);
        auto stamp=wide(item,"weeklyFetched");
        if(rows.empty()||stamp.size()!=20)return {tr(L"No saved forecast",L"لا توجد توقعات محفوظة"),tr(L"Fetch from widget settings",L"اجلب من إعدادات الويدجت")};
        rows.insert(rows.begin(),tr(L"Saved · Open-Meteo",L"محفوظ · Open-Meteo"));
        rows.push_back(stamp);
        return rows;
    }
    if(type=="appointments"){
        SYSTEMTIME now{};GetLocalTime(&now);
        auto rows=appointmentRows(item,now);
        if(rows.empty())rows={tr(L"No upcoming appointments",L"لا مواعيد قادمة"),tr(L"Edit local calendar",L"حرّر التقويم المحلي")};
        rows.insert(rows.begin(),dateString(now,L"dddd, d MMMM yyyy"));
        return rows;
    }
    if(type=="worldcities"){
        auto rows=worldRows(item);
        if(rows.empty())return {tr(L"Choose up to six time zones",L"اختر حتى ست مناطق زمنية")};
        return rows;
    }
    if(type=="powerdetail")return powerRows();
    if(type=="launchergroup"){
        vector<wstring> rows;
        for(auto& target:advancedTargets(item)) rows.push_back(fs::path(target).stem().wstring());
        return rows;
    }
    return {};
}
}
