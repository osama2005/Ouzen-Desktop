#include "../Ouzen.Desktop.SystemMonitor/AdaptivePerformance.hpp"
#include "../Ouzen.Desktop.Profiles/Rules.hpp"
#include <iostream>
#include <stdexcept>
using namespace ouzen;
int main(){
    int n=0;auto check=[&](bool x,const char* text){if(!x)throw std::runtime_error(text);++n;std::cout<<"PASS "<<text<<"\n";};
    using namespace adaptive_performance;
    Pressure p;
    p.observe(1000,100);p.observe(1200,100);check(!p.reduced&&p.high==1,"ignore rapid samples");
    p.observe(3000,90);check(!p.reduced,"two samples not sustained");
    p.observe(5000,87);check(p.reduced,"three high samples reduce motion");
    p.observe(7000,80);check(p.reduced,"hysteresis middle band");
    p.observe(9000,62);p.observe(11000,64);check(p.reduced,"two recovery samples not sufficient");
    p.observe(13000,65);check(!p.reduced,"sustained recovery restores motion");
    p.observe(15000,99);p.observe(17000,99);p.observe(19000,99);p.observe(37000,99);
    check(!p.reduced&&p.high==1,"long sampling gap invalidates prior sustained sample");
    p.observe(39000,-1);check(!p.reduced&&p.high==0,"unknown clears pressure");
    check(systemUtilization(1000,400,500,300)==80,"measured delta");
    check(systemUtilization(1000,400,0,0)==-1,"first sample unknown");
    check(systemUtilization(1000,800,900,300)==-1,"invalid delta unknown");
    check(batterySaver(true,0,1),"confirmed battery");
    check(!batterySaver(true,0,-1)&&!batterySaver(true,-1,1)&&!batterySaver(true,1,1)&&!batterySaver(false,0,1),"no uncertain or opted-out battery reduction");
    check(processCpu(100000,100000,4)==25,"normalized process CPU");
    check(processCpu(0,100000,4)<0,"unknown CPU interval");
    J s={{"profile","desktop"},{"quality","high"},{"limit",60},{"pauseBattery",false}};
    auto before=s;Context c;c.autoBatteryActive=true;
    auto low=compute(s,c,false);check(low.low&&low.pause&&low.frameLimit==15&&low.profile=="desktop","battery policy reduces resources without replacing profile");
    c.autoBatteryActive=false;auto regular=compute(s,c,false);check(!regular.low&&!regular.pause&&regular.frameLimit==60&&s==before,"normal mode resumes without rewriting preferences");
    s["adaptiveMotion"]=true;check(cadence(s,regular,false,false,false,false)>=1000,"idle sampling while opted in");
    check(cadence(s,regular,true,false,false,false)==0,"locked cadence off");
    std::cout<<n<<" checks passed\n";
}
