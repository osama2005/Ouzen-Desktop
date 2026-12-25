// Original vector reactive disc. This file is included inside Panel.
// All values come from the existing endpoint peak meter/history. No PCM,
// track metadata, external image, microphone, recording or audio generator.
reactive_disc::Motion discMotion;
void drawReactiveDisc(Canvas& c,int ink,int bg,int accent,bool preview){
    const bool dark=widgetDark(true);
    const bool available=!preview&&output.available;
    const float raw=available?reactive_disc::unit(output.raw):0.f;
    const float level=available?reactive_disc::unit(output.level):0.f;
    const bool active=reactive_disc::loud(available,raw);
    const float phase=preview?0.f:discMotion.update(ticks(),available,raw,level,
        motionAllowed()&&policy.base!="minimal"&&!ctx.battery);
    const float u=std::min(float(w)/360.f,float(h)/300.f);
    if(u<=0.f)return;
    const float ox=(float(w)-360.f*u)*.5f,oy=(float(h)-300.f*u)*.5f;
    auto pt=[&](float x,float y){return D2D1::Point2F(ox+x*u,oy+y*u);};
    auto rc=[&](float x,float y,float ww,float hh){return D2D1::RectF(ox+x*u,oy+y*u,ox+(x+ww)*u,oy+(y+hh)*u);};
    const int frame=dark?0x22282e:0xc9d1d5,frameEdge=dark?0x657078:0x707b84;
    const int metalDark=dark?0x101419:0x7c8993,metalLight=dark?0x687784:0xebf1f6;
    const int ring=dark?0x36404a:0x929fa8,rotor=dark?0x23313f:0xaebbc5;
    const int display=0x10151b,displayInk=0xf0f5f8,displayMuted=0xaab9c4;
    const int specified=item.contains("accent")?accent:0xe8ff39;
    // Keep the display signal readable even when a custom accent is very dark.
    const int mark=(((specified>>16)&255)*299+((specified>>8)&255)*587+(specified&255)*114)<95000
        ? (dark?0xe8ff39:0xb9e769):specified;
    auto fill=[&](float x,float y,float ww,float hh,float radius,int color){
        if(c.rt)c.rt->FillRoundedRectangle(D2D1::RoundedRect(rc(x,y,ww,hh),radius*u,radius*u),c.color(color));
        else c.fill({long(ox+x*u),long(oy+y*u),long(ox+(x+ww)*u),long(oy+(y+hh)*u)},color);
    };
    auto outline=[&](float x,float y,float ww,float hh,float radius,int color,float thickness=1.f){
        if(c.rt)c.rt->DrawRoundedRectangle(D2D1::RoundedRect(rc(x,y,ww,hh),radius*u,radius*u),c.color(color),std::max(1.f,thickness*u));
    };
    auto ellipse=[&](float x,float y,float radius,int color){
        if(c.rt)c.rt->FillEllipse(D2D1::Ellipse(pt(x,y),radius*u,radius*u),c.color(color));
        else{
            auto oldBrush=SelectObject(c.dc,GetStockObject(DC_BRUSH));
            auto oldPen=SelectObject(c.dc,GetStockObject(DC_PEN));
            SetDCBrushColor(c.dc,Canvas::bgr(color));SetDCPenColor(c.dc,Canvas::bgr(color));
            Ellipse(c.dc,int(ox+(x-radius)*u),int(oy+(y-radius)*u),int(ox+(x+radius)*u),int(oy+(y+radius)*u));
            SelectObject(c.dc,oldPen);SelectObject(c.dc,oldBrush);
        }
    };
    auto circle=[&](float x,float y,float radius,int color,float thickness=1.f){
        if(c.rt)c.rt->DrawEllipse(D2D1::Ellipse(pt(x,y),radius*u,radius*u),c.color(color),std::max(1.f,thickness*u));
    };
    auto segment=[&](D2D1_POINT_2F a,D2D1_POINT_2F b,int color,float weight=1.f){
        if(c.rt)c.rt->DrawLine(a,b,c.color(color),std::max(1.f,weight*u));
    };
    auto label=[&](wstring s,float x,float y,float ww,float hh,float size,int color,wstring font=L"Segoe UI"){
        c.label(s,ox+x*u,oy+y*u,ww*u,hh*u,size*u/std::max(.01f,c.scale),color,font);
    };
    constexpr float pi=3.14159265358979323846f;
    constexpr float cx=218.f,cy=150.f;
    auto polar=[&](float radius,float angle){return pt(cx+radius*std::cos(angle),cy+radius*std::sin(angle));};
    // Fixed recessed rail and embossed outer rings.
    ellipse(cx,cy,137,metalDark);circle(cx,cy,136,frameEdge,2);
    ellipse(cx,cy,127,frame);circle(cx,cy,125,metalLight,1.5f);
    ellipse(cx,cy,116,metalDark);circle(cx,cy,114,ring,2);
    ellipse(cx,cy,109,rotor);
    // Moving brushed-metal rotor sectors. Every spoke's position follows
    // only the bounded real detected peak-driven phase.
    for(int i=0;i<24;i++){
        const float a=(float(i)/24.f+phase)*2*pi;
        segment(polar(44,a),polar(106,a+.06f),i%3==0?metalLight:ring,i%3==0?2.4f:1.2f);
        if(i%4==0)segment(polar(74,a),polar(104,a+.22f),metalLight,1.5f);
    }
    circle(cx,cy,105,metalLight,1);circle(cx,cy,95,ring,1);circle(cx,cy,76,frameEdge,1);
    // Distinct rotor index enables bounded visual verification; its angular
    // location freezes with the other spokes on silence/reduced motion.
    const float indexAngle=-pi*.5f+phase*2*pi;
    ellipse(cx+90.f*std::cos(indexAngle),cy+90.f*std::sin(indexAngle),5.0f,mark);
    // Stationary vent ribs on outer assembly, not fictional track list.
    for(int i=0;i<44;i++){
        const float a=float(i)/44.f*2*pi;
        if(std::cos(a)<-.28f)continue;
        segment(polar(120,a),polar(132,a),i%4==0?metalLight:frameEdge,i%4==0?2.4f:1.1f);
    }
    // Fixed central spindle, retaining metallic contrast.
    ellipse(cx,cy,43,metalDark);circle(cx,cy,42,frameEdge,2);
    ellipse(cx,cy,30,frame);circle(cx,cy,29,metalLight,2.5f);
    ellipse(cx,cy,17,metalDark);circle(cx,cy,17,frameEdge,1);
    segment(pt(cx-10,cy+10),pt(cx+10,cy-10),metalLight,3);
    // Left readout and chassis; its contents are actual endpoint state,
    // peak percentage and recent temporal peaks (not frequency spectrum).
    fill(6,30,121,240,12,frame);outline(6,30,121,240,12,frameEdge,1.7f);
    fill(14,43,10,214,4,metalDark);outline(14,43,10,214,4,frameEdge);
    fill(33,52,85,196,10,display);outline(33,52,85,196,10,metalLight,1.4f);
    const auto font=wide(item,"font","Harmattan");
    label(tr(L"OUTPUT",L"خرج الصوت"),39,59,73,23,13,displayInk,font);
    const wstring stateLabel=preview?tr(L"Preview",L"معاينة"):!available?tr(L"Unavailable",L"غير متاح"):
        active?tr(L"Active",L"نشط"):tr(L"Quiet",L"صامت");
    label(stateLabel,39,80,73,22,12,active?mark:displayMuted,font);
    label(available?to_wstring(int(std::lround(raw*100.f)))+L"%":L"\u2014",37,102,77,35,25,displayInk,L"Segoe UI");
    // Smoothed real history decays to zero; with no endpoint the slots are
    // subdued and no motion is implied.
    for(int i=0;i<12;i++){
        float sample=available?reactive_disc::unit(output.trail[size_t(i)*33/11]):0.f;
        float height=sample*37.f;
        fill(40+float(i)*5.7f,145,3.4f,39,1.2f,0x2b3540);
        if(height>=.8f)fill(40+float(i)*5.7f,184-height,3.4f,height,1.2f,mark);
    }
    label(tr(L"Peak history",L"سجل الذروة"),36,188,79,25,11,displayMuted,font);
    fill(40,222,70,7,3,0x303942);
    if(available&&level>.012f)fill(40,222,70*level,7,3,mark);
    // Chassis fasteners. These are fixed graphic design details.
    for(float y:{38.f,262.f}){ellipse(29,y,3.5f,metalDark);circle(29,y,3.5f,frameEdge);}
    // Use real user panel ink only for the exterior shield (display ink is
    // deliberately contrast-safe); bg comes from inherited widget settings.
    outline(2,2,356,296,14,ink,0.5f);
    (void)bg;
}
