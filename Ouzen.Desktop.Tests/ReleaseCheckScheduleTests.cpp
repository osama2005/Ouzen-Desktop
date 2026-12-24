#include "../Ouzen.Desktop.Updater/ReleaseCheckSchedule.hpp"
#include "../Ouzen.Desktop.Updater/Version.hpp"
#include <iostream>
#include <stdexcept>
using namespace ouzen;
using namespace ouzen::updates;
int main(){
    int checks=0;
    auto expect=[&](bool ok,const char* label){
        if(!ok)throw std::runtime_error(label);
        std::cout<<"PASS "<<label<<"\n";++checks;
    };
    constexpr int64_t t=1800000000;
    ReleaseCheckSchedule p;
    p.opened(t);
    expect(p.next==t+8&&!p.due(t+7)&&p.due(t+8),"cold startup schedules one delayed check");
    p.begin(t+8);p.completed(t+11,true);p.sanitize(t+12);
    expect(p.lastAttempt==t+8&&p.lastSuccess==t+11&&p.fresh(t+12),"successful check retains completion time");
    expect(p.next==t+11+1200&&!p.due(p.next-1)&&p.due(p.next),"automatic checks every twenty minutes");
    expect(!p.manualAllowed(t+20)&&p.manualAllowed(t+128),"manual cooldown avoids repeated requests");
    p.opened(t+20);
    expect(p.next==t+8+300,"reopening pulls next check earlier but respects startup cooldown");
    p.opened(t+45);p.opened(t+100);
    expect(p.next==t+308,"repeated opens neither postpone nor duplicate the due check");
    auto restarted=p;restarted.sanitize(t+120);restarted.opened(t+120);
    expect(restarted.next==p.next&&!restarted.due(t+307),"restart preserves cooldown and pending deadline");
    p.begin(t+308);p.completed(t+310,false);
    expect(p.failures==1&&p.next==t+430,"offline failure schedules bounded retry");
    p.opened(t+320);
    expect(p.next==t+430,"opening during outage cannot bypass offline backoff");
    int64_t time=p.next;
    const int64_t expected[]={300,600,1200,2400,3600,3600};
    bool delays=true;
    for(auto delay:expected){
        p.begin(time);p.completed(time+2,false);
        delays&=p.next==time+2+delay;
        time=p.next;
    }
    expect(delays&&p.failures==6,"exponential retry slows to one hour");
    p.begin(time);p.completed(time+3,true);
    expect(!p.failures&&p.next==time+3+1200&&p.fresh(time+3),"success resets retry policy");
    p.begin(time+1203);p.completed(time+1205,false,4200);
    const auto limit=p.throttleUntil;
    p.opened(time+1300);
    expect(p.next==limit&&limit==time+1205+4200&&!p.manualAllowed(limit-1)&&p.manualAllowed(limit),"rate limiting honored on automatic and manual checks");
    auto resumed=p;resumed.sanitize(time+1300);resumed.opened(time+1300);
    expect(!resumed.due(time+1300)&&resumed.next==limit,"rate-limit deadline survives restarting");
    resumed.begin(limit);resumed.completed(limit+1,false,99999999);
    expect(resumed.next==limit+1+ReleaseCheckSchedule::maxBackoff,"server retry response is bounded");
    ReleaseCheckSchedule old;old.lastAttempt=t-60;old.opened(t);
    expect(!old.fresh(t)&&old.next==t+240,"legacy attempt cache is not a verified latest release");
    ReleaseCheckSchedule bad;bad.lastAttempt=t+100;bad.lastSuccess=t+100;bad.next=t+999999;bad.failures=-3;bad.sanitize(t);bad.opened(t);
    expect(bad.lastAttempt==0&&bad.lastSuccess==0&&bad.next==t+8&&bad.failures==0,"malformed future cache safely recovers");
    expect(ReleaseCheckSchedule::shouldNotify(installed,installed+1,0),"newer release eligible for one notification");
    expect(!ReleaseCheckSchedule::shouldNotify(installed,installed+1,installed+1)&&!ReleaseCheckSchedule::shouldNotify(installed,installed+1,installed+2),"same version or rollback never alerts again");
    expect(!ReleaseCheckSchedule::shouldNotify(installed,installed,0)&&!ReleaseCheckSchedule::shouldNotify(installed,installed-1,0),"current and older releases never alert");
    const auto v=installed+1;
    J release={{"tag_name","v"+version(v)},{"draft",false},{"prerelease",false}};
    expect(stable(release)==v,"canonical stable release");
    auto invalid=release;invalid["draft"]=true;
    expect(!stable(invalid),"draft rejected");
    invalid=release;invalid["prerelease"]=true;
    expect(!stable(invalid),"prerelease rejected");
    invalid=release;invalid["tag_name"]="v"+version(v)+"-preview";
    expect(!stable(invalid),"noncanonical release rejected");
    invalid=release;invalid["tag_name"]=version(v);
    expect(!stable(invalid),"noncanonical prefix rejected to match download contract");
    invalid=release;invalid.erase("draft");
    expect(!stable(invalid),"missing stability metadata rejected");
    expect(!installerReady(release,v),"unuploaded installer not announced as ready");
    const auto name="OuzenDesktop-"+version(v)+"-x64-Setup.exe";
    J asset={{"name",name},{"state","uploaded"},{"browser_download_url","https://github.com/osama2005/Ouzen-Desktop/releases/download/v"+version(v)+"/"+name},
        {"id",1234},{"size",70000000},{"digest","sha256:"+string(64,'a')}};
    release["assets"]=J::array({asset});
    expect(installerReady(release,v),"exact official uploaded installer metadata");
    invalid=release;invalid["assets"][0]["digest"]="sha256:invalid";
    expect(!installerReady(invalid,v),"invalid SHA-256 metadata rejected");
    invalid=release;invalid["assets"][0]["browser_download_url"]="https://example.org/"+name;
    expect(!installerReady(invalid,v),"foreign installer URL rejected");
    invalid=release;invalid["assets"][0]["state"]="new";
    expect(!installerReady(invalid,v),"pending asset rejected");
    invalid=release;invalid["assets"].push_back(asset);
    expect(!installerReady(invalid,v),"duplicate official asset rejected");
    invalid=release;invalid["assets"][0]["size"]=513ll*1024*1024;
    expect(!installerReady(invalid,v),"oversized installer rejected");
    invalid=release;invalid["assets"][0]["id"]=0;
    expect(!installerReady(invalid,v),"missing asset identity rejected");
    std::cout<<checks<<" release scheduling and stable metadata checks passed. All sample versions are synthetic fixtures.\n";
}
