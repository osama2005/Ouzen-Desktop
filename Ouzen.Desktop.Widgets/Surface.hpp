#pragma once
#include "Values.hpp"
#include "AdvancedWidgetNative.hpp"
#include "Envelope.hpp"
#include "PrayerTimes.hpp"
#include "ReactiveDiscMotion.hpp"
#include "Arrangement.hpp"
#include "WidgetAppearance.hpp"
#include "NativeMotion.hpp"
#include "GridMotion.hpp"
#include "StudioLayout.hpp"
#include "QuickEdit.hpp"
#include "AlignmentGuides.hpp"
#include "WidgetDiagnostics.hpp"
#include "WidgetAudio.hpp"
#include <windowsx.h>
#include <dwrite_3.h>
#include "SmartPerformance.hpp"
namespace ouzen::panels {
inline ComPtr<ID2D1Factory> d2d;
inline ComPtr<IDWriteFactory> fonts;
inline ComPtr<IWICImagingFactory> wic;
inline ComPtr<IDWriteFontCollection1> harmattan;
inline void localFonts(){
    ComPtr<IDWriteFactory5> factory;
    ComPtr<IDWriteFontSetBuilder1> builder;
    if(FAILED(fonts.As(&factory))||FAILED(factory->CreateFontSetBuilder(&builder)))return;
    for(auto face:{L"Harmattan-Regular.ttf",L"Harmattan-Bold.ttf"}){
        ComPtr<IDWriteFontFile> fontFile;
        if(FAILED(fonts->CreateFontFileReference((folder/L"Assets"/L"Fonts"/face).c_str(),nullptr,&fontFile))
            ||FAILED(builder->AddFontFile(fontFile.Get())))return;
    }
    ComPtr<IDWriteFontSet> set;
    if(SUCCEEDED(builder->CreateFontSet(&set)))factory->CreateFontCollectionFromFontSet(set.Get(),&harmattan);
}
inline void resources() {
    if (!d2d)
        check(D2D1CreateFactory(D2D1_FACTORY_TYPE_SINGLE_THREADED, d2d.GetAddressOf()), "Direct2D");
    if (!fonts){
        check(DWriteCreateFactory(DWRITE_FACTORY_TYPE_SHARED, __uuidof(IDWriteFactory),
                                  reinterpret_cast<IUnknown **>(fonts.GetAddressOf())),
              "DirectWrite");
        localFonts();
    }
    if (!wic)
        check(CoCreateInstance(CLSID_WICImagingFactory, nullptr, CLSCTX_INPROC_SERVER, IID_PPV_ARGS(&wic)),
              "Windows Imaging");
}
struct Canvas {
    HDC dc = nullptr;
    void *bits=nullptr;
    HBITMAP pixels = nullptr;
    HGDIOBJ old = nullptr;
    ComPtr<ID2D1DCRenderTarget> rt;
    ComPtr<ID2D1SolidColorBrush> brush;
    ComPtr<ID2D1RadialGradientBrush> glow;
    int glowTone=0;
    bool glowDark=false;
    bool fitCompactWidgetText=false;
    int w, h;
    float scale;
    Canvas(int width, int height, float zoom) : w(width), h(height), scale(zoom) {
        resources();
        auto props = D2D1::RenderTargetProperties(
            D2D1_RENDER_TARGET_TYPE_DEFAULT,
            D2D1::PixelFormat(DXGI_FORMAT_B8G8R8A8_UNORM, D2D1_ALPHA_MODE_PREMULTIPLIED), 96, 96);
        if (FAILED(d2d->CreateDCRenderTarget(&props, &rt))) {
            props.type = D2D1_RENDER_TARGET_TYPE_SOFTWARE;
            d2d->CreateDCRenderTarget(&props, rt.ReleaseAndGetAddressOf());
        }
        if (rt && FAILED(rt->CreateSolidColorBrush(D2D1::ColorF(0xffffff), &brush)))
            rt.Reset();
        BITMAPINFO bi{};
        auto &header = bi.bmiHeader;
        header.biSize = sizeof(header);
        header.biWidth = w;
        header.biHeight = -h;
        header.biPlanes = 1;
        header.biBitCount = 32;
        bits=nullptr;
        dc = CreateCompatibleDC(nullptr);
        pixels = CreateDIBSection(dc, &bi, DIB_RGB_COLORS, &bits, nullptr, 0);
        if (!pixels) {
            DeleteDC(dc);
            throw std::runtime_error("Insufficient memory for widget");
        }
        old = SelectObject(dc, pixels);
    }
    ~Canvas() {
        SelectObject(dc, old);
        DeleteObject(pixels);
        DeleteDC(dc);
    }
    static COLORREF bgr(int rgb) {
        return RGB(rgb >> 16, (rgb >> 8) & 255, rgb & 255);
    }
    void fill(RECT r, int rgb) {
        SetDCBrushColor(dc, bgr(rgb));
        FillRect(dc, &r, (HBRUSH)GetStockObject(DC_BRUSH));
    }
    void begin() {
        RECT r{0, 0, w, h};
        if (!rt)
            return;
        if (FAILED(rt->BindDC(dc, &r))) {
            brush.Reset();
            rt.Reset();
            return;
        }
        rt->BeginDraw();
        rt->Clear(D2D1::ColorF(0, 0.f));
        rt->SetTextAntialiasMode(D2D1_TEXT_ANTIALIAS_MODE_GRAYSCALE);
    }
    bool present(HWND window, BYTE opacity) {
        if (rt) {
            HRESULT hr = rt->EndDraw();
            if (FAILED(hr)) {
                glow.Reset();
                brush.Reset();
                rt.Reset();
                return false;
            }
        } else
            GdiFlush();
        if(!window){GdiFlush();return false;}
        return presentCached(window,opacity);
    }
    bool presentCached(HWND window, BYTE opacity) {
        SIZE size{w, h};
        POINT zero{};
        BLENDFUNCTION blend{AC_SRC_OVER, 0, opacity, BYTE(rt ? AC_SRC_ALPHA : 0)};
        return UpdateLayeredWindow(window, nullptr, nullptr, &size, dc, &zero, 0, &blend, ULW_ALPHA)!=FALSE;
    }
    ID2D1SolidColorBrush *color(int rgb, float alpha = 1.f) {
        brush->SetColor(D2D1::ColorF(UINT32(rgb), alpha));
        return brush.Get();
    }
    void label(const wstring &s, float x, float y, float width, float height, float sz, int fg,
               wstring family = L"Harmattan", bool start = false, bool forceArabic = false) {
        const bool rtl=ar||forceArabic;
        if (width <= 0 || height <= 0 || s.empty())
            return;
        if(fitCompactWidgetText&&s.find(L'\n')==wstring::npos&&scale>0){
            // A small widget's real text rectangle is authoritative. Fit
            // single-line labels, retain clip/ellipsis as the final guard.
            float requested=std::min(sz,height/(scale*1.20f));
            if(requested>0){
                HFONT measure=CreateFontW(-std::max(1,int(requested*scale)),0,0,0,FW_SEMIBOLD,0,0,0,
                    rtl?ARABIC_CHARSET:DEFAULT_CHARSET,OUT_DEFAULT_PRECIS,CLIP_DEFAULT_PRECIS,ANTIALIASED_QUALITY,DEFAULT_PITCH,
                    family==L"Harmattan"&&!harmattan?L"Segoe UI":family.c_str());
                if(measure){
                    auto prior=SelectObject(dc,measure);SIZE measured{};
                    if(GetTextExtentPoint32W(dc,s.c_str(),int(std::min<size_t>(s.size(),2048)),&measured)&&measured.cx>width&&measured.cx>0)
                        requested*=float(width)/measured.cx;
                    SelectObject(dc,prior);DeleteObject(measure);
                }
                // Never enlarge text that the original design made smaller.
                sz=std::min(sz,std::max(std::min(8.f,height/(scale*1.20f)),requested));
            }
        }
        if (!rt) {
            RECT box{int(x), int(y), int(x + width), int(y + height)};
            HFONT font = CreateFontW(-int(sz * scale), 0, 0, 0, FW_SEMIBOLD, 0, 0, 0,
                                     rtl ? ARABIC_CHARSET : DEFAULT_CHARSET, OUT_DEFAULT_PRECIS,
                                     CLIP_DEFAULT_PRECIS, ANTIALIASED_QUALITY, DEFAULT_PITCH, family.c_str());
            auto prior = SelectObject(dc, font);
            SetBkMode(dc, TRANSPARENT);
            SetTextColor(dc, bgr(fg));
            UINT align = start ? (rtl ? DT_RIGHT : DT_LEFT) : DT_CENTER;
            bool single = s.find(L'\n') == wstring::npos;
            DrawTextW(dc, s.c_str(), -1, &box,
                      DT_NOPREFIX | DT_END_ELLIPSIS | align | (rtl ? DT_RTLREADING : 0) |
                          (single ? DT_SINGLELINE | DT_VCENTER : DT_WORDBREAK));
            SelectObject(dc, prior);
            DeleteObject(font);
            return;
        }
        ComPtr<IDWriteTextFormat> f;
        if(family==L"Harmattan" && !harmattan)family=L"Segoe UI";
        // Saved families may no longer be installed after migrating settings.
        if(family!=L"Harmattan"&&family!=L"Segoe UI"){
            ComPtr<IDWriteFontCollection> collection;UINT32 index=0;BOOL exists=FALSE;
            if(SUCCEEDED(fonts->GetSystemFontCollection(&collection))&&SUCCEEDED(collection->FindFamilyName(family.c_str(),&index,&exists))&&!exists)
                family=harmattan?L"Harmattan":L"Segoe UI";
        }
        if (FAILED(fonts->CreateTextFormat(family.c_str(), family==L"Harmattan"?harmattan.Get():nullptr, DWRITE_FONT_WEIGHT_SEMI_BOLD,
                                           DWRITE_FONT_STYLE_NORMAL, DWRITE_FONT_STRETCH_NORMAL, sz * scale,
                                           rtl ? L"ar-EG" : L"en-US", &f))) {
            auto backup=harmattan?L"Harmattan":L"Segoe UI";
            if(FAILED(fonts->CreateTextFormat(backup,harmattan?harmattan.Get():nullptr,DWRITE_FONT_WEIGHT_SEMI_BOLD,
                DWRITE_FONT_STYLE_NORMAL,DWRITE_FONT_STRETCH_NORMAL,sz*scale,rtl?L"ar-EG":L"en-US",&f)))return;
        }
        f->SetTextAlignment(start ? DWRITE_TEXT_ALIGNMENT_LEADING : DWRITE_TEXT_ALIGNMENT_CENTER);
        f->SetParagraphAlignment(start ? DWRITE_PARAGRAPH_ALIGNMENT_NEAR : DWRITE_PARAGRAPH_ALIGNMENT_CENTER);
        if ((rtl && start)||forceArabic)
            f->SetReadingDirection(DWRITE_READING_DIRECTION_RIGHT_TO_LEFT);
        if (start)
            f->SetLineSpacing(DWRITE_LINE_SPACING_METHOD_UNIFORM, sz * scale * 1.4f, sz * scale * 1.08f);
        rt->DrawText(s.c_str(), (UINT)s.size(), f.Get(), D2D1::RectF(x, y, x + width, y + height), color(fg),
                     D2D1_DRAW_TEXT_OPTIONS_CLIP);
    }
    void image(IWICBitmapSource *source, D2D1_RECT_F rect) {
        ComPtr<IWICFormatConverter> cvt;
        ComPtr<ID2D1Bitmap> bmp;
        if (!rt) {
            int width = int(rect.right - rect.left), height = int(rect.bottom - rect.top);
            if (width <= 0 || height <= 0 || width > 4096 || height > 4096)
                return;
            ComPtr<IWICBitmapScaler> scaler;
            if (FAILED(wic->CreateBitmapScaler(&scaler)) ||
                FAILED(scaler->Initialize(source, width, height, WICBitmapInterpolationModeLinear)) ||
                FAILED(wic->CreateFormatConverter(&cvt)) ||
                FAILED(cvt->Initialize(scaler.Get(), GUID_WICPixelFormat32bppBGR, WICBitmapDitherTypeNone, nullptr,
                                       0, WICBitmapPaletteTypeCustom)))
                return;
            vector<BYTE> data(width * height * 4);
            if (FAILED(cvt->CopyPixels(nullptr, width * 4, (UINT)data.size(), data.data())))
                return;
            BITMAPINFO bi{};
            bi.bmiHeader.biSize = sizeof(BITMAPINFOHEADER);
            bi.bmiHeader.biWidth = width;
            bi.bmiHeader.biHeight = -height;
            bi.bmiHeader.biPlanes = 1;
            bi.bmiHeader.biBitCount = 32;
            SetDIBitsToDevice(dc, int(rect.left), int(rect.top), width, height, 0, 0, 0, height, data.data(), &bi,
                              DIB_RGB_COLORS);
            return;
        }
        if (good(wic->CreateFormatConverter(&cvt)) &&
            good(cvt->Initialize(source, GUID_WICPixelFormat32bppPBGRA, WICBitmapDitherTypeNone, nullptr, 0,
                                 WICBitmapPaletteTypeCustom)) &&
            good(rt->CreateBitmapFromWicBitmap(cvt.Get(), &bmp)))
            rt->DrawBitmap(bmp.Get(), rect);
    }
    void icon(HICON icon, int x, int y, int sz) {
        if (!rt) {
            if (icon)
                DrawIconEx(dc, x, y, icon, sz, sz, 0, nullptr, DI_NORMAL);
            return;
        }
        ComPtr<IWICBitmap> bmp;
        if (icon && good(wic->CreateBitmapFromHICON(icon, &bmp)))
            image(bmp.Get(), D2D1::RectF((float)x, (float)y, float(x + sz), float(y + sz)));
    }
};
inline J applied;
inline bool readWidgetSystemDark() {
    DWORD setting = 0, size = sizeof(setting);
    const auto rc = RegGetValueW(HKEY_CURRENT_USER,
        L"Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize",
        L"AppsUseLightTheme", RRF_RT_REG_DWORD, nullptr, &setting, &size);
    if (rc == ERROR_SUCCESS) return setting == 0;
    const COLORREF c = GetSysColor(COLOR_WINDOW);
    return 299 * GetRValue(c) + 587 * GetGValue(c) + 114 * GetBValue(c) < 128000;
}
inline bool widgetSystemDark = readWidgetSystemDark();
#include "Output.hpp"
inline bool motionAllowed(){
    BOOL enabled=TRUE;
    SystemParametersInfoW(SPI_GETCLIENTAREAANIMATION,0,&enabled,0);
    return native_motion::allowed(reduced(),policy.low,ctx.battery,ctx.full,ctx.locked,ctx.game,(flag(state,"adaptiveMotion")?ctx.adaptivePressure:num(stats,"cpu",0)>=85),enabled!=FALSE);
}
inline widget_grid::Area gridArea(RECT r){return {int(r.left),int(r.top),int(r.right),int(r.bottom)};}
inline bool sameGridDisplay(const Display& a,const Display& b){
    return !a.id.empty()&&a.id==b.id&&a.dpi==b.dpi&&grid_motion::equal(gridArea(a.bounds),gridArea(b.bounds))&&
        grid_motion::equal(gridArea(a.work),gridArea(b.work));
}
inline bool gridInputIdle(){
    GUITHREADINFO info{sizeof(info)};
    return !GetCapture()&&GetGUIThreadInfo(0,&info)&&!info.hwndCapture&&
        !(GetAsyncKeyState(VK_LBUTTON)&0x8000)&&!(GetAsyncKeyState(VK_RBUTTON)&0x8000)&&!(GetAsyncKeyState(VK_MBUTTON)&0x8000);
}
inline bool gridMotionAllowed(){
    BOOL enabled=FALSE;
    return SystemParametersInfoW(SPI_GETCLIENTAREAANIMATION,0,&enabled,0)&&enabled&&motionAllowed()&&
        !policy.hideWidgets&&policy.base!="minimal"&&!organizer::active();
}
struct GridSeed {string id,type;J item;Display display;widget_grid::Area rect;};
struct GridObstacle {string kind,id;widget_grid::Area rect;};
inline bool smartEnabled(){return flag(state,"smartPerformance");}
inline uint64_t smartSkippedTicks=0,smartThrottledTicks=0,smartMetricDeferrals=0;
inline uint64_t smartLastMetrics=0;
struct Panel;
inline vector<widget_snap::Rect> neighborsFor(const Panel& moving,const Display& mon);
inline vector<widget_render_stats::Target> diagnosticTargets();
struct Panel {
    string kind, id, type;
    int index;
    J item;
    bool smartVisible=true,smartWasGaming=false;
    uint64_t normalDue=0;
    bool drag = false, moved = false, resize = false, hidden = false;
    HWND window = nullptr;
    bool replacementPaintOk=false;
    bool initialPositionOk=true;
    RECT box{};
    POINT origin{};
    int x = 0, y = 0, w = 0, h = 0, unit = 0, hover = -1;
    uint64_t due = 0;
    float scale = 1, dragScale = 1;
    std::unique_ptr<Canvas> canvas;
    std::optional<widget_grid::Point> gridPosition;
    uint64_t gridFadeAt = 0;
    Display gridDisplay{};
    std::optional<grid_motion::Slide> gridSlide;
    widget_grid::Area layoutArea()const{return {x,y,x+w,y+h};}
    bool gridMove(int left,int top){
        return window&&SetWindowPos(window,nullptr,left,top,0,0,SWP_NOSIZE|SWP_NOZORDER|SWP_NOACTIVATE);
    }
    void settleGridSlide(){
        if(!gridSlide)return;
        gridSlide.reset();
        if(!gridMove(x,y))place();
    }
    void stepGridSlide(uint64_t now){
        if(!gridSlide)return;
        POINT cursor{};
        if(hidden||drag||!window||!IsWindowVisible(window)||!gridMotionAllowed()||!gridInputIdle()||!GetCursorPos(&cursor)||
           !sameGridDisplay(gridDisplay,screen(str(item,"screen")))||
           grid_motion::contains(gridSlide->path(),{int(cursor.x),int(cursor.y)})||gridSlide->ended(now)){
            settleGridSlide();return;
        }
        const auto at=gridSlide->at(now);
        if(!gridMove(at.x,at.y))settleGridSlide();
    }
    native_motion::Tween counterMotion;
    uint64_t lastResizePaint=0;
    bool resizeDirty=false;
    void hoverTo(int next){
        if(hover==next)return;
        hover=next;
        paint();
    }
    void resizePaint(){
        auto now=ticks();
        const auto interval=native_motion::frameInterval(policy.frameLimit,num(stats,"cpu",0)>=85);
        if(!motionAllowed()||!lastResizePaint||now-lastResizePaint>=interval){resizeDirty=false;lastResizePaint=now;paint();}
        else{resizeDirty=true;pace();}
    }
    bool nativeMotionPending()const{return resizeDirty||counterMotion.pending||gridSlide.has_value();}
    void frameNativeMotion(uint64_t now){
        bool repaint=resizeDirty||counterMotion.pending;
        stepGridSlide(now);
        const bool allowed=motionAllowed();
        counterMotion.settle(now,allowed);
        if(resizeDirty){resizeDirty=false;lastResizePaint=now;}
        if(repaint)paint();
    }
    bool smartEligible()const {
        if(!smartEnabled()||drag)return true;
        return smartVisible&&window&&!hidden&&IsWindowVisible(window);
    }
    void checkSmartVisibility(){
        if(!smartEnabled()){smartVisible=true;return;}
        RECT rect{};DWORD cloak=0;
        const bool visible=window&&!hidden&&IsWindowVisible(window);
        const bool cloaked=window&&SUCCEEDED(DwmGetWindowAttribute(window,DWMWA_CLOAKED,&cloak,sizeof(cloak)))&&cloak;
        const bool known=window&&!displays.empty()&&GetWindowRect(window,&rect)&&rect.left<rect.right&&rect.top<rect.bottom;
        const bool onDisplay=known&&MonitorFromRect(&rect,MONITOR_DEFAULTTONULL)!=nullptr;
        const auto next=smart_performance::eligible(true,visible,cloaked,known,onDisplay,drag);
        if(smartVisible!=next){smartVisible=next;due=normalDue=0;if(!next){easeUntil=0;}}
    }
    bool autoArrange() const { return index >= 0 && flag(item, "autoGrid"); }
    int widgetAdaptivePhase()const{
        if(safe)return 0;
        return advanced_widget::appearancePhase(str(item,"adaptiveWidget"),ctx.minute,num(stats,"powerSource",-1,-1,1));
    }
    int lastWidgetAdaptivePhase=-1;
    bool widgetDark(bool fallback) const {
        if(auto phase=widgetAdaptivePhase())return phase==2;
        return widget_appearance::dark(str(item,"widgetTheme"), flag(item,"night",fallback), widgetSystemDark);
    }
    BYTE widgetOpacity() const {
        float alpha = 1.f;
        if (gridFadeAt && !policy.low && !reduced() && !ctx.full && !ctx.game && !ctx.locked &&
            policy.base != "minimal" && num(stats, "cpu", 0) < 85)
            alpha = widget_appearance::arrivalAlpha(unsigned(std::min<uint64_t>(ticks() - gridFadeAt, 180)));
        return BYTE(255 * num(item,"opacity",98,12,100) / 100 * alpha);
    }
    wstring previousText;
    Panel(string name, int i, const J &v)
        : kind(name), id(str(v, "id")), type(str(v, "type")), index(i), item(v) {}
    ~Panel() {
        if (window) {
            guides::hide(window);
            DestroyWindow(window);
        }
    }
    J *source() {
        if (index < 0 || !state.contains(kind) || index >= (int)state[kind].size())
            return nullptr;
        auto &v = state[kind][index];
        return str(v, "id") == id ? &v : nullptr;
    }
    int px(int n) const {
        return int(std::round(n * scale));
    }
    void actionPlate(Canvas& c,float x,float y,float width,float height,float originalRadius,int tone,float alpha){
        const auto style=str(item,"controlStyle","original");
        float radius=style=="round"?std::min(width,height)*.5f:style=="soft"?std::min(width,height)*.21f:originalRadius;
        auto shape=D2D1::RoundedRect(D2D1::RectF(x,y,x+width,y+height),radius,radius);
        if(c.rt){
            if(style=="outline")c.rt->DrawRoundedRectangle(shape,c.color(tone,std::max(.55f,alpha)),std::max(scale,1.f));
            else c.rt->FillRoundedRectangle(shape,c.color(tone,alpha));
        }
    }
    #include "Cards.inl"
    #include "StudioDraw.inl"
    #include "LiveFaces.inl"
    int titleH() const {
        return px(flag(item, "title", true) ? 28 : 0);
    }
    void place() {
        auto display = screen(str(item, "screen"));
        auto a = display.work;
        int aw = std::max(1, int(a.right - a.left)), ah = std::max(1, int(a.bottom - a.top));
        scale = display.dpi / 96.f;
        x = a.left + px(num(item, "x", 28));
        y = a.top + px(num(item, "y", 36));
        w = px(num(item, "width", 260, 96, 1600));
        h = px(num(item, "height", 120, 52, 1600));
        unit = px(num(item, "row", 36, 28, 80));
        w = std::max(1, std::min({w, aw, 4096}));
        h = std::max(1, std::min({h, ah, 4096}));
        if (autoArrange() && gridPosition) { x = gridPosition->x; y = gridPosition->y; }
        x = std::clamp(x, int(a.left), int(a.right) - w);
        y = std::clamp(y, int(a.top), int(a.bottom) - h);
        if (window) {
            HWND after = HWND_BOTTOM;
            HWND shell = nullptr;
            EnumWindows(
                [](HWND h, LPARAM data) -> BOOL {
                    if (!FindWindowExW(h, nullptr, L"SHELLDLL_DefView", nullptr))
                        return TRUE;
                    *reinterpret_cast<HWND *>(data) = h;
                    return FALSE;
                },
                reinterpret_cast<LPARAM>(&shell));
            HWND prev = shell ? GetWindow(shell, GW_HWNDPREV) : nullptr;
            if (prev && prev != window && IsWindow(prev) && (GetWindowLongPtrW(prev, GWL_EXSTYLE) & WS_EX_TOPMOST) == 0)
                after = prev;
            BOOL ok = SetWindowPos(window, after, x, y, w, h, SWP_NOACTIVATE);
            if (!ok && after != HWND_BOTTOM)
                ok = SetWindowPos(window, HWND_BOTTOM, x, y, w, h, SWP_NOACTIVATE);
            if (!ok)
                ok = SetWindowPos(window, nullptr, x, y, w, h, SWP_NOZORDER | SWP_NOACTIVATE);
            initialPositionOk = ok != FALSE;
        }
    }
    bool paintRetryActive = false;
    void paint(bool preview=false) {
        if ((!window&&!preview) || w <= 0 || h <= 0 || hidden)
            return;
        widget_diagnostics::PaintSample measured(!preview&&index>=0,id);
        if (!canvas || canvas->w != w || canvas->h != h)
            canvas = std::make_unique<Canvas>(w, h, scale);
        auto &c = *canvas;
        c.fitCompactWidgetText=std::min(w,h)<px(165);
        c.begin();
        int fg = rgb(item, "fg", 0xf4f5f7), bg = rgb(item, "bg", 0x20242e),
            accent = rgb(item, "accent", rgb(state, "accent", 0x5cc8ff));
        auto style = str(item, "style", "modern");
        lastWidgetAdaptivePhase=widgetAdaptivePhase();
        if(lastWidgetAdaptivePhase==2&&flag(item,"adaptiveGlass"))style="glass";
        if(card() && item.contains("face")){
            bool dark=widgetDark(true);
            bg=rgb(item,"bg",dark?0x0b0b0d:0xffffff);
            fg=rgb(item,"fg",dark?0xffffff:0x111217);
            if(!item.contains("accent"))accent=dark?0x5cc8ff:0x2557de;
        }
        float radius = (float)px(num(item, "radius", 14, 0, 90));
        if (style == "classic")
            radius = 2;
        if(type=="analog"||type=="compass")radius=.5f*std::min(w,h);
        if (flag(item,"island")) radius=widget_appearance::corner(radius,w,h,true);
        int pad = std::min(w/6,px(num(item, "pad", 12, 0, 50)));
        bool outline = flag(item, "border") || style == "outline" || style == "glass",
             shadow = flag(item, "shadow", false);
        float inset = shadow ? 4.f : 1.f;
        auto frame = D2D1::RoundedRect(D2D1::RectF(inset, inset, w - inset, h - inset), radius, radius);
        if (shadow && c.rt)
            c.rt->DrawRoundedRectangle(frame, c.color(0x000000, .18f), 7);
        float alpha = widget_appearance::background(style);
        if(card()&&item.contains("face")&&style=="modern")alpha=.98f;
        if (!c.rt)
            c.fill({0, 0, w, h}, bg);
        else
            c.rt->FillRoundedRectangle(frame, c.color(bg, alpha));
        if (outline && c.rt)
            c.rt->DrawRoundedRectangle(frame, c.color(accent, .9f), 1.5f);
        int top = liveFace(type)?0:titleH();
        if (top)
            c.label(wide(item, "name"), pad, px(5), w - 2 * pad, top, 16, fg, L"Harmattan", true);
        if (liveFace(type)) {
            drawLive(c, fg, bg, accent, preview);
        } else if(advancedType(type)){
            auto rows=advancedWidgetRows(item,type);
            if(rows.empty())rows.push_back(tr(L"Choose local shortcuts",L"اختر اختصارات محلية"));
            int usable=std::max(1,h-top);
            for(int i=0;i<int(rows.size());i++){
                int y0=top+usable*i/int(rows.size()),y1=top+usable*(i+1)/int(rows.size());
                bool button=type=="launchergroup"&&!advancedTargets(item).empty();
                if(button&&c.rt&&y1-y0>6)c.rt->FillRoundedRectangle(
                    D2D1::RoundedRect(D2D1::RectF(float(pad),float(y0+2),float(w-pad),float(y1-2)),5,5),c.color(accent,.18f));
                c.label(rows[i],pad,y0,w-2*pad,std::max(1,y1-y0),std::min(float(num(item,"size",17,9,36)),std::max(9.f,float(y1-y0)/scale*.62f)),fg,L"Harmattan",true);
            }
        } else if(type=="composition"){
            drawStudio(c,fg,accent);
        } else if((card()||contains({"vertical","meeting","planner","week","forecast","compass","agenda","steps","dayprogress","yearprogress"},type))
                && drawCard(c,top,pad,fg,accent,bg)){
        } else if (type == "analog") {
            float r = .41f * std::min(w, h - top), cx = w * .5f, cy = top + (h - top) * .5f;
            auto spot = [&](float v, float k) {
                return D2D1::Point2F(cx + k * r * std::sin(v * .104719755f),
                                     cy - k * r * std::cos(v * .104719755f));
            };
            auto hand = [&](float v, float a, float b, int col, float thickness) {
                if (c.rt)
                    c.rt->DrawLine(spot(v, a), spot(v, b), c.color(col), thickness * scale);
                else {
                    auto pen = CreatePen(PS_SOLID, int(thickness * scale), Canvas::bgr(col));
                    auto old = SelectObject(c.dc, pen);
                    auto from = spot(v, a), to = spot(v, b);
                    MoveToEx(c.dc, int(from.x), int(from.y), nullptr);
                    LineTo(c.dc, int(to.x), int(to.y));
                    SelectObject(c.dc, old);
                    DeleteObject(pen);
                }
            };
            for (int i = 0; i < 60; i += 5)
                hand(i, .87, 1, fg, 1.6);
            SYSTEMTIME now;
            GetLocalTime(&now);
            if(dots()&&c.rt){
                for(int n=0;n<=9;n++){
                    c.rt->FillEllipse(D2D1::Ellipse(spot(now.wMinute,.083f*n),r*.035f,r*.035f),c.color(fg));
                    if(n<7)c.rt->FillEllipse(D2D1::Ellipse(spot(now.wHour*5+now.wMinute/12.f,.08f*n),r*.042f,r*.042f),c.color(fg));
                }
            }else{
            hand(now.wHour * 5 + now.wMinute / 12.f, 0, .51f, fg, 4);
            hand(now.wMinute, 0, .8f, fg, 2.6f);
            }
            if(!alternate)hand(now.wSecond, 0, .9f, 0xf5414e, 1.3f);
        } else if (type == "photo") {
            ComPtr<IWICBitmapDecoder> decoder;
            ComPtr<IWICBitmapFrameDecode> image;
            if (good(wic->CreateDecoderFromFilename(wide(item, "file").c_str(), nullptr, GENERIC_READ,
                                                    WICDecodeMetadataCacheOnDemand, &decoder)) &&
                good(decoder->GetFrame(0, &image)))
                c.image(image.Get(), D2D1::RectF(float(pad), float(top + pad), w - float(pad), h - float(pad)));
            else
                c.label(tr(L"Image missing", L"الصورة غير متاحة"), 0, top, w, h - top, 14, fg);
        } else {
            int size = num(item, "size", 20, 9, 136);
            auto family = wide(item, "font", "Harmattan");
            if (type == "media" || type == "actions")
                family = L"Segoe MDL2 Assets";
            if (type == "calendar")
                family = L"Consolas";
            auto text = content(item);
            if (type != "clipboard")
                previousText = text;
            bool left = type == "notes" || type == "todo";
            c.label(text, pad, top, w - 2 * pad, h - top - px(5), (float)size, fg, family, left);
            if (c.rt && contains({"cpu", "gpu", "ram", "battery"}, type) && num(stats, type, -1) >= 0)
                c.rt->FillRoundedRectangle(
                    D2D1::RoundedRect(D2D1::RectF(float(pad), h - 10.f,
                                                  float(pad + (w - 2 * pad) * num(stats, type, 0) / 100), h - 6.f),
                                      2, 2),
                    c.color(accent));
        }
        if (c.rt && !preview && !flag(item, "locked"))
            c.rt->DrawLine(D2D1::Point2F(w - 14.f, h - 6.f), D2D1::Point2F(w - 6.f, h - 14.f), c.color(fg, .45f),
                           1.7f);
        replacementPaintOk = c.present(window, widgetOpacity());
        if (!preview && !replacementPaintOk && !canvas->rt && !paintRetryActive) {
            paintRetryActive = true;
            canvas.reset();
            paint(false);
            paintRetryActive = false;
        }
    }
    void ensureInitialWidgetPosition(bool visible=false){
        // Attempt placement again only for the failed widget. Never move
        // unrelated windows, refresh Explorer, or take the taskbar back.
        if(!initialPositionOk)place();
        if(!initialPositionOk)
            throw std::runtime_error(ar?"تعذّر تحديد موضع الويدجت":"Could not place the widget window");
        if(visible&&!IsWindowVisible(window)){
            ShowWindow(window,SW_SHOWNOACTIVATE);
            if(!IsWindowVisible(window))
                throw std::runtime_error(ar?"تعذّر إظهار الويدجت":"Could not show the widget window");
        }
    }
    void initialPaint(){
        replacementPaintOk=false;paint();
        if(!replacementPaintOk){
            // UpdateLayeredWindow can fail during an initial surface setup.
            // Recreate only this bitmap/render target and attempt one retry.
            canvas.reset();paint();
        }
        if(!replacementPaintOk)
            throw std::runtime_error(ar?"تعذّر رسم الويدجت على سطح المكتب":"Windows could not present the widget surface");
    }
    void create() {
        place();
        auto ex =
            WS_EX_LAYERED | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | (flag(item, "through") ? WS_EX_TRANSPARENT : 0);
        window = CreateWindowExW(ex, L"OuzenPanel", L"Ouzen Panel", WS_POPUP, x, y, w, h, nullptr, nullptr,
                                 instance, this);
        if (!window)
            throw std::runtime_error("Panel window unavailable");
        place();
        ensureInitialWidgetPosition();
        if (autoArrange()) { hidden = true; return; }
        initialPaint();
        ShowWindow(window, SW_SHOWNOACTIVATE);
        place();
        ensureInitialWidgetPosition(true);
    }
    void tick() {
        auto now = ticks();
        const bool adaptiveGaming=smartEnabled()&&ctx.game;
        if(adaptiveGaming!=smartWasGaming){smartWasGaming=adaptiveGaming;due=normalDue=0;}
        if(smartEnabled()&&!smartEligible()){
            if(periodicPanel(item))smart_performance::count(smartSkippedTicks);
            due=normalDue=0;return;
        }
        if(!hidden&&!drag&&lastWidgetAdaptivePhase!=widgetAdaptivePhase()){paint();}
        if (hidden || drag || now < due){
            if(adaptiveGaming&&!hidden&&!drag&&periodicPanel(item)&&normalDue&&now>=normalDue)smart_performance::count(smartThrottledTicks);
            return;
        }
        const int defaultInterval=smart_performance::defaultWidgetInterval(smartEnabled(),type,flag(item,"seconds",true));
        const int normal=std::max(policy.low ? 5 : 1, num(item,"refresh",defaultInterval,1,3600));
        normalDue=now+1000ull*normal;
        due=now+1000ull*smart_performance::intervalSeconds(smartEnabled(),ctx.game,normal);
        if(liveFace(type)){sampleLive();}
        else if (periodicPanel(item)) {
            if ((type == "clock" || type == "date" || type == "calendar" || type == "world" || type == "cpu" ||
                 type == "ram" || type == "battery" || type == "gpu") &&
                content(item) == previousText)
                return;
            paint();
        }
    }
    void persist() {
        auto p = source();
        if (!p)
            return;
        auto old = *p;
        *p = item;
        try {
            saveState();
        } catch (...) {
            *p = old;
            throw;
        }
        applied = J();
    }
    void menu(int /*a*/, int /*b*/) {
        if (GetCapture() == window)
            ReleaseCapture();
        drag = false;
        HMENU menu = CreatePopupMenu();
        if(!menu)return;
        if (type == "pomodoro" || type == "stopwatch" || type=="focus")
            AppendMenuW(menu, MF_STRING, 6, tr(L"Reset timer", L"تصفير المؤقت"));
        if(index>=0){
            AppendMenuW(menu,MF_STRING,10,tr(L"Customize this widget…",L"تخصيص هذا الويدجت…"));
            if(str(item,"menuStyle","full")!="compact")AppendMenuW(menu,MF_STRING,11,tr(L"Compare widget render costs (10 s)",L"مقارنة تكلفة رسم الويدجت (١٠ ثوانٍ)"));
            if(str(item,"menuStyle")=="grouped")AppendMenuW(menu,MF_SEPARATOR,0,nullptr);
            AppendMenuW(menu,MF_STRING,9,tr(L"Light / dark card",L"تبديل البطاقة بين الفاتح والداكن"));
            AppendMenuW(menu, MF_STRING | (flag(item, "locked") ? MF_CHECKED : 0), 7,
                        tr(L"Lock position", L"تثبيت الموقع"));
        }
        if(index<0||str(item,"menuStyle","full")!="compact")
            AppendMenuW(menu, MF_STRING, 8, tr(L"Edit in Ouzen", L"تحرير في Ouzen"));
        POINT p;
        GetCursorPos(&p);
        SetForegroundWindow(host);
        int cmd = TrackPopupMenu(menu, TPM_RETURNCMD | TPM_RIGHTBUTTON | (ar ? TPM_LAYOUTRTL : 0), p.x, p.y, 0, host, nullptr);
        DestroyMenu(menu);
        PostMessageW(host,WM_NULL,0,0);
        if (cmd == 6) {
            clocks[id] = {};
            paint();
        }
        if (cmd == 7) {
            item["locked"] = !flag(item, "locked");
            persist();
            requestRefresh();
        }
        if(cmd==10) quickedit::open(item,window);
        if(cmd==11) widget_diagnostics::open(diagnosticTargets());
        if(cmd==9){
            auto match=widget_edit::find(state,id,type);
            if(match){
                const auto prior=state["widgets"][*match];
                const bool dark=widget_appearance::dark(str(prior,"widgetTheme"),flag(prior,"night",true),widgetSystemDark);
                if(widget_edit::merge(state,id,type,J{{"widgetTheme",dark?"light":"dark"}},prior)){
                    try{saveState();}catch(...){state["widgets"][*match]=prior;throw;}
                    requestRefresh();
                }
            }
        }
        if (cmd == 8)
            launchUI(L"--full widgets");
    }
    LRESULT event(UINT msg, WPARAM wp, LPARAM lp) {
        int a = GET_X_LPARAM(lp), b = GET_Y_LPARAM(lp);
        POINT p;
        GetCursorPos(&p);
        if (msg == WM_MOUSEACTIVATE)
            return MA_NOACTIVATE;
        // A pointer which reaches a transient card settles it immediately.
        // Do not interpret an event expressed in the old moving coordinates
        // as a click/drag at the final location.
        if(gridSlide&&(msg==WM_MOUSEMOVE||msg==WM_LBUTTONDOWN||msg==WM_LBUTTONUP||
                       msg==WM_RBUTTONDOWN||msg==WM_RBUTTONUP||msg==WM_MOUSEWHEEL||msg==WM_MBUTTONDOWN)){
            settleGridSlide();return 0;
        }
        if(gridSlide&&(msg==WM_DPICHANGED||msg==WM_DISPLAYCHANGE||msg==WM_CANCELMODE))settleGridSlide();
        if (msg == WM_LBUTTONDOWN) {
            lastResizePaint=0;resizeDirty=false;
            origin = p;
            drag = true;
            moved = false;
            resize = a > w - px(19) && b > h - px(19);
            box = {x, y, w, h};
            dragScale = scale;
            SetCapture(window);
            return 0;
        }
        if(msg==WM_MOUSEWHEEL && (type=="waves"||type=="player")){
            J v={{"type","volume"}};press(v,GET_WHEEL_DELTA_WPARAM(wp)>0?2:0,0);return 0;
        }
        if(msg==WM_MOUSEWHEEL && collection_faces::kind(type)==collection_faces::Kind::weekRibbon){
            shift=std::clamp(shift+(GET_WHEEL_DELTA_WPARAM(wp)>0?-1:1),-520,520);
            paint();return 0;
        }
        if(msg==WM_MOUSEWHEEL && collection_faces::audio(type)){
            J v={{"type","volume"}};press(v,GET_WHEEL_DELTA_WPARAM(wp)>0?2:0,0);return 0;
        }
        if(msg==WM_MOUSEWHEEL && (type=="calendar"||type=="week"||type=="planner"||type=="arabic_month")){
            shift=std::clamp(shift+(GET_WHEEL_DELTA_WPARAM(wp)>0?-1:1),-1200,1200);
            paint();return 0;
        }
        if (msg == WM_MOUSEMOVE) {
            if(!drag && type=="compass" && !alternate){
                float angle=std::atan2(float(a-w/2),float(h/2-b));
                if(std::abs(angle-pointerAngle)>.04f){pointerAngle=angle;paint();}
            }
            if(!drag&&type=="composition"){
                hoverTo(studioMediaHit(a,b).value_or(-1));
                TRACKMOUSEEVENT ev{sizeof(ev),TME_LEAVE,window};TrackMouseEvent(&ev);
            }
            if(!drag&&(type=="media"||type=="actions")){
                int k=std::clamp(a*3/w,0,2);
                if(k!=hover){hover=k;paint();}
                TRACKMOUSEEVENT ev{sizeof(ev),TME_LEAVE,window};TrackMouseEvent(&ev);
            }
            if (drag && !flag(item, "locked") && index >= 0) {
                int dx = p.x - origin.x, dy = p.y - origin.y;
                if (!moved && abs(dx) + abs(dy) < 5)
                    return 0;
                moved = true;
                int grid = flag(item, "snap", true) ? px(8) : 1;
                if (resize) {
                    guides::hide(window);
                    int nextW=std::clamp(snap(box.right+dx,grid),px(96),std::min(4096,px(1600)));
                    int nextH=std::clamp(snap(box.bottom+dy,grid),px(56),std::min(4096,px(1600)));
                    if(nextW!=w||nextH!=h){w=nextW;h=nextH;resizePaint();}
                } else {
                    // Work in physical pixels on the monitor containing the
                    // pointer. Repaint only when crossing a DPI/size boundary.
                    auto mon=screen(str(item,"screen"));
                    for(const auto& candidate:displays)if(PtInRect(&candidate.bounds,p)){mon=candidate;break;}
                    const auto area=mon.work;
                    if(area.right<=area.left || area.bottom<=area.top)return 0;
                    float nextScale=std::max(48,mon.dpi)/96.f;
                    int nextW=std::clamp(int(std::round(box.right/dragScale*nextScale)),1,std::min(4096,int(area.right-area.left)));
                    int nextH=std::clamp(int(std::round(box.bottom/dragScale*nextScale)),1,std::min(4096,int(area.bottom-area.top)));
                    bool repaint=nextW!=w || nextH!=h || nextScale!=scale;
                    w=nextW;h=nextH;scale=nextScale;
                    int rawX=box.left+dx,rawY=box.top+dy;
                    const bool bypass=(GetKeyState(VK_MENU)&0x8000)!=0;
                    int step=!bypass&&flag(item,"snap",true)?std::max(1,px(8)):1;
                    int gridX=area.left+snap(rawX-area.left,step),gridY=area.top+snap(rawY-area.top,step);
                    widget_snap::Rect work{int(area.left),int(area.top),int(area.right),int(area.bottom)};
                    if(!bypass&&flag(item,"smartSnap",true)){
                        auto proposed=widget_snap::align(rawX,rawY,gridX,gridY,w,h,work,neighborsFor(*this,mon),
                            widget_snap::proximity(mon.dpi),std::max(0,px(num(item,"gridGap",12,0,64))));
                        x=proposed.x;y=proposed.y;guides::show(window,proposed,mon);
                    }else{
                        guides::hide(window);
                        x=widget_snap::clampOrigin(gridX,work.left,work.right,w);
                        y=widget_snap::clampOrigin(gridY,work.top,work.bottom,h);
                    }
                    SetWindowPos(window,nullptr,x,y,w,h,(repaint?0:SWP_NOSIZE)|SWP_NOZORDER|SWP_NOACTIVATE);
                    if(repaint){canvas.reset();paint();}
                }
            }
            return 0;
        }
        if(msg==WM_MOUSELEAVE){hoverTo(-1);return 0;}
        if (msg == WM_CAPTURECHANGED || msg == WM_CANCELMODE) {
            const bool restore=drag&&moved;
            drag=false;resizeDirty=false;
            guides::hide(window);
            if(msg==WM_CANCELMODE&&GetCapture()==window)ReleaseCapture();
            if(restore){place();paint();}
            return 0;
        }
        if (msg == WM_LBUTTONUP && drag) {
            drag = false;resizeDirty=false;
            guides::hide(window);
            ReleaseCapture();
            if (moved) {
                auto d = screen(str(item, "screen"));
                for (auto &mon : displays)
                    if (PtInRect(&mon.bounds, p))
                        d = mon;
                if (!autoArrange() || !resize) {
                    if (autoArrange()) { item["autoGrid"] = false; gridPosition.reset(); }
                    item["screen"] = d.id;
                    item["x"] = int(std::lround((x - d.work.left) * 96.0 / d.dpi));
                    item["y"] = int(std::lround((y - d.work.top) * 96.0 / d.dpi));
                }
                if(resize){
                    item["width"] = int(std::lround(w / scale));
                    item["height"] = int(std::lround(h / scale));
                }
                auto match=widget_edit::find(state,id,type);
                if(match && !flag(state["widgets"][*match],"locked")){
                    auto& current=state["widgets"][*match];
                    const auto old=current;
                    if(resize){
                        current["width"]=item["width"];if(item.contains("height"))current["height"]=item["height"];
                    }else for(auto key:{"screen","x","y","autoGrid"})
                        if(item.contains(key)) current[key]=item[key];
                    try{saveState();}catch(...){current=old;throw;}
                    applied=J();
                }
                requestRefresh();
                place();
                paint();
            } else if (b >= titleH()) {
                int column = std::clamp(a * 3 / w, 0, 2);
                if (type == "volume")
                    column = a < w / 2 ? 0 : 2;
                int line = int((b - titleH()) / (num(item, "size", 20, 9, 136) * 1.4f * scale));
                if(type=="launchergroup"){
                    auto targets=advancedTargets(item);
                    int selected=advanced_widget::rowIndex(b,titleH(),h,int(targets.size()));
                    if(selected>=0)launch(targets[selected]);
                    else launchUI(L"--full widgets");
                }else if(advancedType(type)){
                    launchUI(L"--full widgets");
                }else if(type=="composition"){
                    if(auto hit=studioMediaHit(a,b)){J command={{"type","media"}};press(command,*hit,0);}
                }else if(liveFace(type))liveClick(a,b);
                else if(type=="dayprogress"||type=="yearprogress"||type=="date"||type=="vertical"||type=="analog"||type=="compass"||type=="weather"||type=="forecast")alternate=!alternate;
                else if(type=="calendar"||type=="week"||type=="planner"){
                    int off=type=="planner"?int(w*.35):0;
                    shift=std::clamp(a<off+(w-off)/4?shift-1:a>off+3*(w-off)/4?shift+1:0,-1200,1200);
                }else if(type=="clock"||type=="world"){item["seconds"]=!flag(item,"seconds",true);persist();}
                else if(type=="steps"){item["count"]=std::clamp(num(item,"count",0,0,999999)+(a<w/2?-100:100),0,999999);persist();}
                else if(type=="agenda"){press(item,column,(b-titleH())/px(36));persist();}
                else if(contains({"cpu","ram","gpu","battery","network","storage","disk","uptime"},type))launchUI(L"--full monitor");
                else if(type=="meeting"||type=="countdown")launchUI(L"--full widgets");
                else press(item, column, line);
                if (type == "todo") {
                    persist();
                }
                paint();
            }
            return 0;
        }
        if (msg == WM_RBUTTONUP) {
            menu(a, b);
            return 0;
        }
        if (msg == WM_DPICHANGED || msg == WM_DISPLAYCHANGE) {
            if(msg==WM_DPICHANGED&&drag)return 0;
            SetTimer(host, 3, 700, nullptr);
            return 0;
        }
        return DefWindowProcW(window, msg, wp, lp);
    }
};
inline vector<std::unique_ptr<Panel>> all;
struct InitialWidgetRetry {int index;string id;};
inline vector<InitialWidgetRetry> initialWidgetRetries;
inline constexpr UINT_PTR InitialWidgetTimer=90;
inline string initialWidgetWarning;
inline void cancelInitialWidgetRetry(){
    KillTimer(host,InitialWidgetTimer);
    initialWidgetRetries.clear();
    if(lastError==initialWidgetWarning)lastError.clear();
    initialWidgetWarning.clear();
}
inline vector<widget_snap::Rect> neighborsFor(const Panel& moving,const Display& mon){
    vector<widget_snap::Rect> result;
    for(const auto& p:all){
        if(p.get()==&moving || p->hidden || !p->window || !IsWindowVisible(p->window))continue;
        if(screen(str(p->item,"screen")).id!=mon.id)continue;
        if(p->w<=0||p->h<=0)continue;
        result.push_back({p->x,p->y,p->x+p->w,p->y+p->h});
    }
    return result;
}
inline vector<widget_render_stats::Target> diagnosticTargets(){
    vector<widget_render_stats::Target> result;
    for(const auto& p:all){
        if(p->hidden||p->index<0||!p->window||!IsWindowVisible(p->window))continue;
        result.push_back({p->id,str(p->item,"name",p->type),p->type,p->x,p->y});
        if(result.size()>widget_render_stats::Sample::maxWidgets)break;
    }
    return result;
}
inline void updateSmartDemand(){
    metricDemand.clear();
    for(auto& p:all){
        p->checkSmartVisibility();
        if(p->smartEligible())metricDemand.insert(p->type);
    }
    metricDemandReady=true;
}
inline bool smartMetricsAllowed(){
    if(!smart_performance::metricsDue(smartEnabled(),ctx.game,ticks(),smartLastMetrics)){
        smart_performance::count(smartMetricDeferrals);return false;
    }
    smartLastMetrics=ticks();return true;
}
inline J smartPerformanceStatus(){
    int visible=0,skipped=0;
    for(auto& p:all){
        if(p->smartEligible()&&p->window&&!p->hidden&&IsWindowVisible(p->window))++visible;
        else if(smartEnabled()&&!p->smartEligible())++skipped;
    }
    return J{{"enabled",smartEnabled()},{"gameDetected",ctx.game},
        {"visible",visible},{"skipped",skipped},{"skippedWidgetTicks",smartSkippedTicks},
        {"gameDeferredWidgetTicks",smartThrottledTicks},{"gameDeferredMetricSamples",smartMetricDeferrals}};
}
inline int menuDepth = 0;
inline int gridParked = 0;
inline void refreshWidgetTheme() {
    const bool current = readWidgetSystemDark();
    if (current == widgetSystemDark) return;
    widgetSystemDark = current;
    for (auto& p : all)
        if (str(p->item,"widgetTheme") == "system" && !p->hidden)
            p->paint();
}
inline void arrangeWidgets(const std::map<string,GridSeed>& previous,const vector<GridObstacle>& previousVisible) {
    auto areaFor = [](const Panel& p) { return widget_grid::Area{p.x,p.y,p.x+p.w,p.y+p.h}; };
    std::vector<widget_grid::Taken> occupied;
    for (auto& p : all)
        if (!p->autoArrange() && !p->hidden && p->w > 0 && p->h > 0)
            occupied.push_back({areaFor(*p),0});
    int parked = 0;
    auto now = ticks();
    for (auto& p : all) {
        if (!p->autoArrange()) continue;
        const auto d = screen(str(p->item,"screen"));
        const int gap = widget_grid::gapPx(num(p->item,"gridGap",12,0,64),d.dpi);
        auto pos = widget_grid::locate({int(d.work.left),int(d.work.top),int(d.work.right),int(d.work.bottom)},
                                      p->w,p->h,gap,ar,occupied);
        if(!pos){
            ++parked;p->hidden=true;p->gridPosition.reset();p->gridSlide.reset();p->gridFadeAt=0;
            if(p->window)ShowWindow(p->window,SW_HIDE);
            continue;
        }
        p->gridPosition = pos;
        p->gridDisplay=d;
        p->place();
        occupied.push_back({areaFor(*p),gap});
        p->hidden = false;
        if (flag(p->item,"gridMotion",true) && gridMotionAllowed() && !previous.contains(p->id))
            p->gridFadeAt = now;
        try {
            p->ensureInitialWidgetPosition();
            p->initialPaint();
        } catch (const std::exception& e) {
            p->hidden = true;
            p->gridFadeAt = 0;
            if(p->window)ShowWindow(p->window,SW_HIDE);
            occupied.pop_back();
            logError(e.what());
        }
    }
    // All final positions are computed before showing any moved card. Keep
    // logical x/y at that final grid target throughout the brief visual move.
    vector<widget_grid::Area> acceptedPaths;
    for(auto& p:all){
        if(!p->autoArrange()||p->hidden||!p->gridPosition||!p->window)continue;
        auto prior=previous.find(p->id);
        if(prior!=previous.end()&&flag(p->item,"gridMotion",true)&&gridMotionAllowed()&&gridInputIdle()){
            const auto& seed=prior->second;
            auto oldItem=seed.item,newItem=p->item;
            oldItem.erase("gridGap");newItem.erase("gridGap");
            const auto sameId=std::count_if(all.begin(),all.end(),[&](auto& other){
                return other->kind==p->kind&&other->id==p->id;
            })==1;
            POINT cursor{};
            if(sameId&&seed.type==p->type&&oldItem==newItem&&sameGridDisplay(seed.display,p->gridDisplay)&&
               !p->drag&&GetCursorPos(&cursor)){
                vector<widget_grid::Area> obstacles=acceptedPaths;
                for(auto& ob:previousVisible)if(ob.kind!=p->kind||ob.id!=p->id)obstacles.push_back(ob.rect);
                for(auto& other:all)if(other.get()!=p.get()&&!other->hidden)obstacles.push_back(other->layoutArea());
                auto plan=grid_motion::plan(seed.rect,p->layoutArea(),gridArea(p->gridDisplay.work),
                    {int(cursor.x),int(cursor.y)},obstacles,true,ticks());
                if(plan){
                    if(p->gridMove(plan->from.left,plan->from.top)){
                        p->gridSlide=*plan;acceptedPaths.push_back(plan->path());p->gridFadeAt=0;
                    }else if(!p->gridMove(p->x,p->y))p->place();
                }
            }
        }
        ShowWindow(p->window,SW_SHOWNOACTIVATE);
        try{p->ensureInitialWidgetPosition(true);}
        catch(const std::exception& e){p->hidden=true;ShowWindow(p->window,SW_HIDE);logError(e.what());}
    }
    if (parked && parked != gridParked)
        logError(ar ? "بعض الودجت لا تتسع تلقائيًا. صغّر البطاقات أو التباعد أو اختر شاشة أخرى."
                    : "Some auto-arranged widgets do not fit. Reduce spacing or size, or choose another monitor.");
    gridParked = parked;
}
#include "Animation.hpp"
inline LRESULT CALLBACK proc(HWND h, UINT m, WPARAM w, LPARAM l) {
    Panel *p = (Panel *)GetWindowLongPtrW(h, GWLP_USERDATA);
    if (m == WM_NCCREATE) {
        p = (Panel *)((CREATESTRUCT *)l)->lpCreateParams;
        SetWindowLongPtrW(h, GWLP_USERDATA, (LONG_PTR)p);
        p->window = h;
    }
    if (!p)
        return DefWindowProcW(h, m, w, l);
    struct Guard {
        Guard() {
            ++menuDepth;
        }
        ~Guard() {
            --menuDepth;
        }
    } guard;
    try {
        return p->event(m, w, l);
    } catch (const std::exception &e) {
        logError(e.what());
        return 0;
    }
}
inline void rebuild(bool force) {
    J sig = J::array({get(state, "widgets"), str(state, "accent"),
                      policy.profile, policy.base, policy.hideWidgets, policy.low,
                      ar, safe, organizer::active(), workspace::clean,
                      timeAppearancePhase(state, ctx.minute, safe), flag(state, "reduceMotion"), displays.size()});
    if (!force && sig == applied)
        return;
    if (menuDepth) {
        SetTimer(host, 4, 400, nullptr);
        return;
    }
    cancelInitialWidgetRetry();
    std::map<string,GridSeed> previousGrid;
    vector<GridObstacle> previousVisible;
    const bool maySlide=!force&&gridMotionAllowed()&&gridInputIdle()&&
        std::none_of(all.begin(),all.end(),[](auto& panel){return panel->drag||panel->gridSlide.has_value();});
    if(maySlide){
        bool ambiguous=false;
        for(auto& p:all)if(!p->hidden&&p->window&&IsWindowVisible(p->window)){
            RECT actual{};
            if(!GetWindowRect(p->window,&actual)||!grid_motion::valid(gridArea(actual))){ambiguous=true;break;}
            auto rect=gridArea(actual);
            previousVisible.push_back({p->kind,p->id,rect});
            if(!p->autoArrange()||!p->gridPosition||!flag(p->item,"gridMotion",true)||p->id.empty()||
               !grid_motion::equal(rect,p->layoutArea())||!sameGridDisplay(p->gridDisplay,screen(str(p->item,"screen"))))continue;
            auto inserted=previousGrid.emplace(p->id,GridSeed{p->id,p->type,p->item,p->gridDisplay,rect});
            if(!inserted.second){ambiguous=true;break;}
        }
        if(ambiguous){previousGrid.clear();previousVisible.clear();}
    }
    applied = sig;
    all.clear();
    KillTimer(host, 5);
    if (policy.hideWidgets || !want("music"))
        mciSendStringW(L"close ouzenSong", nullptr, 0, nullptr);
    auto add = [&](string kind, int index, J entry) {
        try {
            auto panel = std::make_unique<Panel>(kind, index, entry);
            panel->create();
            all.push_back(std::move(panel));
        } catch (std::exception &e) {
            if(kind=="widgets"&&index>=0&&!str(entry,"id").empty())
                initialWidgetRetries.push_back({index,str(entry,"id")});
            logError(e.what());
        }
    };
    if (!safe && !workspace::clean && !policy.hideWidgets && policy.base != "minimal") {
        int i = -1;
        for (auto &v : get(state, "widgets")) {
            ++i;
            if (!flag(v, "enabled", true))
                continue;
            if (!str(v, "profile").empty() && str(v, "profile") != policy.profile)
                continue;
            J entry = v;
            if (policy.base == "night" && str(entry,"widgetTheme").empty())
                entry["bg"] = "#10131B";
            if (policy.base == "anime")
                entry["accent"] = "#F29EC8";
            add("widgets", i, entry);
        }
    }
    if (!policy.hideWidgets) {
        if (policy.base == "minimal")
            add("widgets", -1,
                {{"type", "clock"},
                 {"id", "minimal"},
                 {"title", false},
                 {"style", "minimal"},
                 {"size", 26},
                 {"width", 160},
                 {"height", 60}});
        if (policy.base == "work" && !want("calendar"))
            add("widgets", -1,
                {{"type", "calendar"},
                 {"id", "work"},
                 {"name", ar ? "التقويم" : "Calendar"},
                 {"size", 15},
                 {"width", 260},
                 {"height", 230}});
    }
    arrangeWidgets(previousGrid,previousVisible);
    if(!initialWidgetRetries.empty()){
        if(SetTimer(host,InitialWidgetTimer,500,nullptr)){
            initialWidgetWarning=ar?"حُفظ الويدجت، ونعيد محاولة إظهاره تلقائيًا.":"Widget saved; retrying its desktop placement automatically.";
            logError(initialWidgetWarning);
        }else initialWidgetRetries.clear();
    }
    updateSmartDemand();
}
inline void retryInitialWidgets(){
    KillTimer(host,InitialWidgetTimer);
    if(closing){cancelInitialWidgetRetry();return;}
    if(menuDepth||std::any_of(all.begin(),all.end(),[](const auto& p){return p->drag;})){
        SetTimer(host,InitialWidgetTimer,300,nullptr);return;
    }
    auto pending=std::move(initialWidgetRetries);
    initialWidgetRetries.clear();
    if(lastError==initialWidgetWarning)lastError.clear();
    initialWidgetWarning.clear();
    bool recovered=false;
    for(const auto& retry:pending){
        const auto& widgets=get(state,"widgets");
        if(!widgets.is_array()||retry.index<0||retry.index>=int(widgets.size())||
            safe||workspace::clean||policy.hideWidgets||policy.base=="minimal")continue;
        J entry=widgets[retry.index];
        if(str(entry,"id")!=retry.id||!flag(entry,"enabled",true)||
            (!str(entry,"profile").empty()&&str(entry,"profile")!=policy.profile)||
            std::any_of(all.begin(),all.end(),[&](const auto& panel){return panel->kind=="widgets"&&panel->id==retry.id;}))continue;
        if(policy.base=="night"&&str(entry,"widgetTheme").empty())entry["bg"]="#10131B";
        if(policy.base=="anime")entry["accent"]="#F29EC8";
        try{
            auto panel=std::make_unique<Panel>("widgets",retry.index,entry);
            panel->create();
            all.push_back(std::move(panel));recovered=true;
        }catch(const std::exception& e){
            logError((ar?"حُفظ الويدجت لكن تعذّر إظهاره: ":"Widget saved, but desktop placement failed: ")+string(e.what()));
        }
    }
    if(recovered){
        if(std::any_of(all.begin(),all.end(),[](const auto& p){return p->autoArrange();}))
            arrangeWidgets({},{});
        updateSmartDemand();
        updateTimers();
    }
}
inline void tick(bool dockOnly = false) {
    if (menuDepth || dockOnly)
        return;
    for (auto &p : all)
        try {
            p->tick();
        } catch (std::exception &e) {
            logError(e.what());
        }
}
inline void clear() {
    cancelInitialWidgetRetry();
    widget_diagnostics::close();
    guides::close();
    quickedit::close();
    KillTimer(host,86); output.reset();
    all.clear();
    mciSendStringW(L"close ouzenSong", nullptr, 0, nullptr);
    wic.Reset();
    harmattan.Reset();fonts.Reset();
    d2d.Reset();
}
} // namespace ouzen::panels
