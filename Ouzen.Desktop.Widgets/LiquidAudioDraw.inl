// An original liquid-metal orb with actual endpoint controls. No fake
// transport, song title, artwork, favorite icon or playback source.
control_strip::Audio discLiquidAudio{};
uint64_t discLiquidReadAt=0;
void drawLiquidAudio(Canvas& c,int ink,int bg,int accent,bool preview){
    const bool dark=widgetDark(true);
    const bool available=!preview&&output.available;
    const float raw=available?reactive_disc::unit(output.raw):0.f;
    const float level=available?reactive_disc::unit(output.level):0.f;
    const bool motion=!preview&&motionAllowed()&&policy.base!="minimal"&&!ctx.battery;
    const float phase=preview?0.f:discMotion.update(ticks(),available,raw,level,motion);
    const auto now=ticks();
    if(!preview&&(!discLiquidReadAt||now-discLiquidReadAt>=1000)){
        discLiquidAudio=control_strip::readAudio();discLiquidReadAt=now;
    }
    const auto audio=preview?control_strip::Audio{}:discLiquidAudio;
    const float W=float(w),H=float(h),S=std::min(W,H);
    if(S<=0.f)return;
    const int outer=dark?0x2c3034:0xd8dcdf,well=dark?0x101317:0x8e9ba4,
        edge=dark?0x525a61:0x79848c,shadow=dark?0x181c20:0xa6afb6,
        face=dark?0x393f45:0xe6ebee,steel=dark?0x89939b:0x606b72,
        highlight=dark?0xe0e8ed:0xffffff,signal=item.contains("accent")?accent:(dark?0xe8ff39:0x385d00);
    const int statusInk=dark?0xf1f4f6:0x172127,muted=dark?0xabbbc5:0x45535e;
    const float cx=.5f*W,cy=.305f*H,radius=std::min(.33f*W,.211f*H);
    auto rect=[&](float x,float y,float ww,float hh){return D2D1::RectF(W*x,H*y,W*(x+ww),H*(y+hh));};
    auto point=[&](float x,float y){return D2D1::Point2F(x,y);};
    auto slab=[&](float x,float y,float ww,float hh,float rr,int color){
        if(c.rt)c.rt->FillRoundedRectangle(D2D1::RoundedRect(rect(x,y,ww,hh),S*rr,S*rr),c.color(color));
        else c.fill({long(W*x),long(H*y),long(W*(x+ww)),long(H*(y+hh))},color);
    };
    auto stroke=[&](float x,float y,float ww,float hh,float rr,int color,float weight=1.f){
        if(c.rt)c.rt->DrawRoundedRectangle(D2D1::RoundedRect(rect(x,y,ww,hh),S*rr,S*rr),c.color(color),std::max(1.f,weight*S/260.f));
    };
    auto ball=[&](float x,float y,float r,int color,float opacity=1.f){
        if(c.rt)c.rt->FillEllipse(D2D1::Ellipse(point(x,y),r,r),c.color(color,opacity));
        else if(opacity>=.5f){
            auto oldBrush=SelectObject(c.dc,GetStockObject(DC_BRUSH));auto oldPen=SelectObject(c.dc,GetStockObject(DC_PEN));
            SetDCBrushColor(c.dc,Canvas::bgr(color));SetDCPenColor(c.dc,Canvas::bgr(color));
            Ellipse(c.dc,int(x-r),int(y-r),int(x+r),int(y+r));
            SelectObject(c.dc,oldPen);SelectObject(c.dc,oldBrush);
        }
    };
    auto line=[&](D2D1_POINT_2F a,D2D1_POINT_2F b,int color,float weight,float alpha=1.f){
        if(c.rt)c.rt->DrawLine(a,b,c.color(color,alpha),std::max(1.f,S*weight/260.f));
    };
    auto label=[&](wstring s,float x,float y,float ww,float hh,float size,int color,wstring font=L"Segoe UI"){
        c.label(s,W*x,H*y,W*ww,H*hh,size*S/260.f/std::max(.01f,c.scale),color,font);
    };
    slab(.02f,.012f,.96f,.976f,.105f,outer);stroke(.02f,.012f,.96f,.976f,.105f,edge,1.5f);
    slab(.052f,.035f,.896f,.53f,.095f,well);stroke(.052f,.035f,.896f,.53f,.095f,shadow,2.f);
    // Hand-designed illuminated liquid-metal shape, with fixed cheap vector
    // primitives. Radial contour responds to the real shared envelope only.
    ball(cx,cy+radius*.08f,radius*1.09f,shadow,.63f);
    ball(cx,cy,radius,steel);
    ball(cx-radius*.15f,cy-radius*.19f,radius*.79f,highlight,.5f);
    ball(cx+radius*.16f,cy+radius*.22f,radius*.67f,well,.46f);
    constexpr float tau=6.28318530718f;
    auto polar=[&](float angle,float fraction){
        float rr=radius*fraction*reactive_disc::liquidRadius(angle,phase,level,motion);
        return point(cx+rr*std::cos(angle),cy+rr*std::sin(angle));
    };
    // Four silver ripple contours with an asymmetric highlight. Only the
    // observed envelope changes their extent; silent/reduced mode is static.
    for(int k=0;k<4;k++){
        float fraction=1.f-float(k)*.17f;
        for(int i=0;i<48;i++){
            float a=tau*float(i)/48.f,b=tau*float(i+1)/48.f;
            float brightness=.48f+.46f*std::cos(a+1.3f+phase*tau);
            line(polar(a,fraction),polar(b,fraction),k%2==0?highlight:well,k==0?1.7f:1.0f,
                 .30f+.60f*std::clamp(brightness,0.f,1.f));
        }
    }
    // Live level ring is an instrumentation indicator, not track progress.
    for(int i=0;i<24;i++){
        float a=-tau*.25f+tau*float(i)/24.f,b=a+.17f;
        line(polar(a,1.14f),polar(b,1.14f),signal,2.2f,
             available&&float(i)<24.f*level?.92f:.13f);
    }
    const auto font=wide(item,"font","Harmattan");
    label(tr(L"LIQUID AUDIO",L"كرة الصوت"),.08f,.58f,.84f,.055f,16,statusInk,font);
    const auto meter=preview?tr(L"Preview",L"معاينة"):!available?tr(L"Output unavailable",L"خرج الصوت غير متاح"):
        wstring(reactive_disc::loud(available,raw)?tr(L"Output",L"خرج الصوت"):tr(L"Quiet",L"صامت"))+L" \u00b7 "+to_wstring(int(std::lround(raw*100.f)))+L"%";
    label(meter,.08f,.64f,.84f,.055f,13,muted,font);
    label(audio.available?wstring(tr(L"Volume",L"المستوى"))+L" "+to_wstring(audio.percent)+L"%":
        preview?tr(L"Volume controls",L"أدوات المستوى"):tr(L"Volume unavailable",L"المستوى غير متاح"),
        .08f,.70f,.84f,.057f,15,statusInk,font);
    // Recessed rounded controls, exact geometry shared by liquidAction.
    slab(.052f,.786f,.896f,.184f,.065f,shadow);
    for(int i=0;i<3;i++){
        const float x=.07f+.30f*float(i);
        slab(x,.80f,.26f,.16f,.071f,audio.available?face:shadow);
        stroke(x,.80f,.26f,.16f,.071f,edge);
        const wstring text=i==0?L"\u2212":i==2?L"+":audio.available?(audio.muted?tr(L"Unmute",L"إلغاء الكتم"):tr(L"Mute",L"كتم")):L"\u2014";
        label(text,x+.012f,.818f,.236f,.125f,i==1?13.f:25.f,audio.available?statusInk:muted,font);
    }
    (void)ink;(void)bg;
}
