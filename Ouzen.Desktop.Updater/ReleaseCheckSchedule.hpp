#pragma once
#include <algorithm>
#include <cstdint>

namespace ouzen::updates {
// All deadlines are UTC epoch seconds. This pure policy is tested with fake
// time; production owns a single child and a single Windows timer.
struct ReleaseCheckSchedule {
    static constexpr int64_t interval=20*60;
    static constexpr int64_t openDelay=8;
    static constexpr int64_t startupCooldown=5*60;
    static constexpr int64_t manualCooldown=2*60;
    static constexpr int64_t maxBackoff=24*60*60;
    int64_t lastAttempt=0,lastSuccess=0,next=0,throttleUntil=0;
    int failures=0;

    static constexpr int64_t backoff(int count) {
        constexpr int64_t delays[]={2*60,5*60,10*60,20*60,40*60,60*60};
        return delays[std::clamp(count,1,6)-1];
    }
    void sanitize(int64_t now) {
        if(lastAttempt<0 || lastAttempt>now)lastAttempt=0;
        if(lastSuccess<0 || lastSuccess>now || (!lastAttempt && lastSuccess>0))lastSuccess=0;
        failures=std::clamp(failures,0,6);
        // Do not trust implausible persisted future times or malformed counters.
        if(throttleUntil<0)throttleUntil=0;
        if(throttleUntil>now+maxBackoff)throttleUntil=now+maxBackoff;
        if(throttleUntil<=now)throttleUntil=0;
        if(next<0 || next>now+maxBackoff)next=0;
        if(!next && failures>0 && lastAttempt>0)next=lastAttempt+backoff(failures);
        if(throttleUntil)next=std::max(next,throttleUntil);
    }
    // Opening the app requests a check even between regular intervals,
    // but never interrupts offline/rate-limit backoff or rapid relaunch cooldown.
    void opened(int64_t now) {
        sanitize(now);
        if(throttleUntil>now || failures>0) {
            if(!next)next=now+openDelay;
            return;
        }
        auto desired=std::max(now+openDelay,lastAttempt+startupCooldown);
        if(!next || next>desired)next=desired;
        if(lastAttempt>0)next=std::max(next,lastAttempt+startupCooldown);
    }
    bool due(int64_t now) const {
        return next>0 && now>=next && now>=throttleUntil;
    }
    bool manualAllowed(int64_t now) const {
        return now>=throttleUntil && (!lastAttempt || now-lastAttempt>=manualCooldown);
    }
    void begin(int64_t now) {
        lastAttempt=now;
        // Persist a bounded fallback before starting the child. A crash or
        // device shutdown cannot cause a rapid automatic request on restart.
        next=now+interval;
    }
    void completed(int64_t now,bool success,int64_t rateLimit=0) {
        if(success) {
            lastSuccess=now;
            failures=0;throttleUntil=0;next=now+interval;
            return;
        }
        failures=std::min(failures+1,6);
        if(rateLimit>0) {
            throttleUntil=now+std::clamp<int64_t>(rateLimit,60*60,maxBackoff);
            next=throttleUntil;
        } else {
            next=std::max(now+backoff(failures),throttleUntil);
        }
    }
    bool fresh(int64_t now) const {
        return lastSuccess>0 && now>=lastSuccess && now-lastSuccess<=interval+60;
    }
    static bool shouldNotify(unsigned installed,unsigned latest,unsigned already) {
        // Monotonic high water mark: a rollback/reappearance must not cause
        // another automatic alert for a version already announced.
        return latest>installed && latest>already;
    }
};
}
