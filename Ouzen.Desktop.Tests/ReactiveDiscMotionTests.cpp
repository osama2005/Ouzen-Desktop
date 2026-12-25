#include "../Ouzen.Desktop.Widgets/ReactiveDiscMotion.hpp"
#include "../Ouzen.Desktop.Widgets/Envelope.hpp"
#include <cassert>
#include <cmath>
#include <iostream>
#include <limits>
int main(){
    using namespace reactive_disc;
    Motion silent;
    assert(silent.update(100,true,0,0,true)==0.f);
    assert(silent.update(500,true,.009f,.8f,true)==0.f);
    assert(!loud(false,1.f)&&!loud(true,std::numeric_limits<float>::quiet_NaN()));
    assert(unit(-1.f)==0.f&&unit(2.f)==1.f);
    Motion move;
    assert(move.update(100,true,.2f,.4f,true)==0.f);
    float first=move.update(150,true,.2f,.4f,true);
    assert(first>0.f&&first<.1f);
    Motion low,high;
    low.update(100,true,.02f,.10f,true);high.update(100,true,.80f,.9f,true);
    assert(high.update(150,true,.8f,.9f,true)>low.update(150,true,.02f,.1f,true));
    float frozen=move.update(200,true,0.f,.3f,true);
    assert(frozen==first&&move.update(240,true,0,.1f,true)==first);
    assert(move.update(10000,true,.3f,.45f,true)==first); // no resume jump
    float resumed=move.update(10050,true,.3f,.45f,true);
    assert(resumed>first);
    assert(move.update(10100,true,.9f,.9f,false)==resumed);
    assert(move.update(11000,true,.9f,.9f,false)==resumed);
    assert(move.update(11100,false,1,1,true)==resumed);
    assert(move.update(11200,true,.9f,.9f,true)==resumed);
    float bounded=move.update(200000,true,.9f,.9f,true);
    assert(bounded-resumed<.18f); // bounded stale interval
    for(std::uint64_t i=200050;i<300000;i+=50){
        float n=move.update(i,true,1.f,1.f,true);assert(n>=0.f&&n<1.f);
    }
    ouzen::PlaybackHistory source;
    source.push(100,true,.25f); Motion actual;
    actual.update(100,source.available,source.raw,source.level,true);
    source.push(150,true,.25f);float turned=actual.update(150,source.available,source.raw,source.level,true);
    assert(turned>0.f);
    source.push(200,true,0.f);
    assert(source.level>0.f&&actual.update(200,source.available,source.raw,source.level,true)==turned);
    source.push(250,false,1.f);
    assert(actual.update(250,source.available,source.raw,source.level,true)==turned);
    assert(liquidAction(.2f,.85f)==0&&liquidAction(.5f,.85f)==1&&liquidAction(.8f,.85f)==2);
    assert(liquidAction(.35f,.85f)==-1&&liquidAction(.5f,.79f)==-1&&liquidAction(.5f,.97f)==-1);
    assert(liquidAction(std::numeric_limits<float>::quiet_NaN(),.85f)==-1);
    for(int i=0;i<64;++i){
       float angle=float(i)*.1f;
       assert(liquidRadius(angle,.2f,1.f,false)==1.f);
       assert(liquidRadius(angle,.2f,0.f,true)==1.f);
       float responsive=liquidRadius(angle,.2f,1.f,true);
       assert(responsive>=.911f&&responsive<=1.089f);
    }
    assert(std::abs(liquidRadius(.3f,.2f,.8f,true)-liquidRadius(.3f,.4f,.8f,true))>.001f);
    std::cout<<"PASS reactive disc peak envelope, loudness, quiet freeze, recovery, reduced motion, bounded phase/wrap\n";
}
