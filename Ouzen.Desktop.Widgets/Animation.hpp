inline int frameMs = 0;
inline bool visibleLive(const Panel &p) {
    return p.window && !p.hidden && !p.drag && IsWindowVisible(p.window) && p.smartEligible();
}
inline void pace() {
    bool audio=false,moving=false,nativeMoving=false;
    auto now = ticks();
    if (!ctx.locked && !ctx.game && !ctx.full && !policy.hideWidgets) {
        for (auto &p : all)
            if (liveFace(p->type) && visibleLive(*p)) {
                audio |= p->type == "waves" || p->type == "player" || (reference_faces::audio(p->type)||collection_faces::audio(p->type));
                moving |= p->easeUntil > now;
            }
    }
    const bool animateGrid = !reduced() && !policy.low && !ctx.battery && !ctx.locked && !ctx.game &&
                             !ctx.full && !policy.hideWidgets && policy.base != "minimal" && num(stats,"cpu",0) < 85;
    for (auto& p : all)
        if (p->gridFadeAt) {
            if (!animateGrid || !p->smartEligible() || now - p->gridFadeAt >= 180) {
                p->gridFadeAt = 0;
                if (p->canvas && p->window && !p->hidden) p->canvas->presentCached(p->window,p->widgetOpacity());
            } else
                moving = true;
        }
    for(auto& p:all)if(p->nativeMotionPending()){
        if(!motionAllowed(p->dock)||p->hidden||!p->window||!p->smartEligible()){try{p->frameNativeMotion(now);}catch(const std::exception& e){logError(e.what());}}
        else nativeMoving=true;
    }
    const bool onlyNative=nativeMoving&&!moving&&!audio;
    moving|=nativeMoving;
    if (!audio && output.checkAt)
        output.reset();
    auto framePolicy=policy;if(nativeMoving)framePolicy.hideWidgets=false;
    int next = animationPeriod(framePolicy, reduced(), ctx.battery, ctx.full || ctx.game || ctx.locked,
                               output.lastLoud && now - output.lastLoud < 1450, audio, moving);
    // Only short native interactions use 60 Hz when the user selected the
    // high frame limit. Do not accelerate periodic widget sampling.
    if(next&&onlyNative&&framePolicy.frameLimit>=60)next=17;
    // Slow rapid drawing on a busy system, without affecting the metric collection interval.
    if (next && num(stats, "cpu", 0) >= 85)
        next = std::max(next, 83);
    if (frameMs == next)
        return;
    if (frameMs)
        KillTimer(host, 86);
    frameMs = next;
    if (next)
        SetTimer(host, 86, next, nullptr);
}
inline void animate() {
    if (menuDepth || ctx.full || ctx.locked || ctx.game)
        return;
    bool sampled = false, changed = false;
    auto now = ticks();
    for (auto &p : all) {
        if (p->gridFadeAt && p->canvas && visibleLive(*p)) p->canvas->presentCached(p->window,p->widgetOpacity());
        if(p->nativeMotionPending()&&p->window&&!p->hidden&&p->smartEligible()){try{p->frameNativeMotion(now);}catch(const std::exception& e){logError(e.what());}}
        if (!policy.hideWidgets && liveFace(p->type) && visibleLive(*p)) {
            bool audio = p->type == "waves" || p->type == "player" || (reference_faces::audio(p->type)||collection_faces::audio(p->type));
            if (audio && !sampled) {
                changed = output.read(now);
                sampled = true;
            }
            if ((audio && changed) || p->easeUntil) {
                if (now >= p->easeUntil)
                    p->easeUntil = 0;
                try {
                    p->paint();
                } catch (const std::exception &e) {
                    logError(e.what());
                }
            }
        }
    }
    pace();
}
// Render previews through the same Direct2D code. Only fixed designs and bounded sizes are accepted.
inline J thumbnail(const J &msg) {
    auto type = str(msg, "type");
    if (!liveFace(type))
        throw std::runtime_error("Invalid widget design");
    J entry = {{"type", type}, {"night", flag(msg, "night")}, {"face", "live"}, {"radius", 22}, {"title", false}};
    if(arabic_faces::kind(type)!=arabic_faces::Kind::none)entry["style"]="glass";
    if(auto face=collection_faces::kind(type);face!=collection_faces::Kind::none){
        entry["style"]="solid";entry["island"]=collection_faces::island(face);
    }
    const auto& cfg=get(msg,"config");
    if(cfg.is_object()){
            for(auto key:{"style","bg","fg","accent","font","text","prayerCity","prayerMethod","prayerAsr"}){
                auto value=str(cfg,key);if(!value.empty()&&value.size()<=160)entry[key]=value;
            }
            auto theme=str(cfg,"widgetTheme");if(theme=="light"||theme=="dark"||theme=="system")entry["widgetTheme"]=theme;
            auto buttons=str(cfg,"controlStyle");if(buttons=="original"||buttons=="round"||buttons=="soft"||buttons=="outline")entry["controlStyle"]=buttons;
            for(auto key:{"radius","size","minutes","amount","goal","code","prayerLat","prayerLon","prayerOffset"})if(get(cfg,key).is_number())entry[key]=cfg[key];
            for(auto key:{"island","clock12","seconds","arabicDigits","prayerConfigured"})if(get(cfg,key).is_boolean())entry[key]=cfg[key];
    }
    Panel card("widgets", -1, entry);
    auto [width, height] = card.faceSize();
    if(cfg.is_object()&&get(cfg,"width").is_number_integer()&&get(cfg,"height").is_number_integer()){
        const int requestedW=num(cfg,"width",width,96,1600),requestedH=num(cfg,"height",height,52,1600);
        const float ratio=std::min(1.f,480.f/std::max(requestedW,requestedH));
        width=std::max(1,int(std::round(requestedW*ratio)));height=std::max(1,int(std::round(requestedH*ratio)));
    }
    card.w = width;
    card.h = height;
    card.paint(true);
    auto &c = *card.canvas;
    if (!c.bits)
        throw std::runtime_error("Empty widget frame");
    size_t size = size_t(width) * height * 4;
    auto bytes = static_cast<unsigned char *>(c.bits);
    if (!c.rt)
        for (size_t i = 3; i < size; i += 4)
            bytes[i] = 255;
    static constexpr char alphabet[] = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";
    string data;
    data.reserve((size + 2) / 3 * 4);
    for (size_t i = 0; i < size; i += 3) {
        unsigned bits =
            (bytes[i] << 16) | (i + 1 < size ? bytes[i + 1] << 8 : 0) | (i + 2 < size ? bytes[i + 2] : 0);
        data += alphabet[bits >> 18];
        data += alphabet[(bits >> 12) & 63];
        data += i + 1 < size ? alphabet[(bits >> 6) & 63] : '=';
        data += i + 2 < size ? alphabet[bits & 63] : '=';
    }
    return {{"pixels", data}, {"width", width}, {"height", height}};
}
