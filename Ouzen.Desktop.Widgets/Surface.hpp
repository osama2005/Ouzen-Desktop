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
#include "../Ouzen.Desktop.Dock/Launch.hpp"
#include <windowsx.h>
#include <dwrite_3.h>
#include "../Ouzen.Desktop.Dock/Taskbar.hpp"
#include "../Ouzen.Desktop.Dock/StartMenu.hpp"
#include "../Ouzen.Desktop.Dock/ReplacementOptions.hpp"
#include "../Ouzen.Desktop.Dock/AdaptiveDock.hpp"
#include "../Ouzen.Desktop.Dock/DockMotion.hpp"
#include "../Ouzen.Desktop.Dock/DesktopDockWindows.hpp"
#include "../Ouzen.Desktop.Dock/DockDropTarget.hpp"
#include "../Ouzen.Desktop.Dock/DockPeek.hpp"
#include "../Ouzen.Desktop.Dock/ControlStripWindows.hpp"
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
        if (rt)
            check(rt->EndDraw(), "Render widget");
        else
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
inline bool motionAllowed(bool dockMotion=false){
    BOOL enabled=TRUE;
    SystemParametersInfoW(SPI_GETCLIENTAREAANIMATION,0,&enabled,0);
    return native_motion::allowed(reduced()||(dockMotion&&(flag(state,"reduce")||policy.base=="minimal")),policy.low,ctx.battery,ctx.full,ctx.locked,ctx.game,(flag(state,"adaptiveMotion")?ctx.adaptivePressure:num(stats,"cpu",0)>=85),enabled!=FALSE);
}
struct DockOrderSeed {vector<wstring> favorites;int x,y,w,h,unit,page;bool vertical;};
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
inline bool restoreReplacement() {
    startPanel::dismiss();
    taskbar::restore();
    if(auto docks=state.find("docks");docks!=state.end() && docks->is_array())
        for(auto &dock:*docks)if(flag(dock,"replaceBar"))dock["replaceBar"]=false;
    try {saveState();} catch(const std::exception& e){logError(e.what());taskbar::retryAfter=UINT64_MAX;}
    requestRefresh();
    return true;
}
// One foreground read per engine poll, rather than per dock. Executable
// identity is read without launching a file or inspecting window contents.
inline adaptive_dock::Foreground adaptiveForeground;
inline HWND observedForeground=nullptr;
inline DWORD observedPid=0;
inline uint64_t lastForegroundRead=0,lastIdentityRead=0;
inline string observedImage;
inline void clearAdaptiveForeground(){
    adaptiveForeground={};observedForeground=nullptr;observedPid=0;
    lastForegroundRead=lastIdentityRead=0;observedImage.clear();
}
inline void observeAdaptiveForeground(){
    const auto now=ticks();
    if(lastForegroundRead&&now-lastForegroundRead<200)return;
    lastForegroundRead=now;
    const auto fg=GetForegroundWindow();
    DWORD pid=0;
    wchar_t cls[128]{};
    if(fg)GetClassNameW(fg,cls,128);
    const bool candidate=fg&&fg!=GetShellWindow()&&fg!=host&&IsWindowVisible(fg)&&!IsIconic(fg)&&
        wcscmp(cls,L"WorkerW")&&wcscmp(cls,L"Progman")&&wcscmp(cls,L"Shell_TrayWnd")&&
        wcscmp(cls,L"Shell_SecondaryTrayWnd")&&!(GetWindowLongW(fg,GWL_EXSTYLE)&WS_EX_TOOLWINDOW)&&
        GetWindowThreadProcessId(fg,&pid)&&pid&&pid!=GetCurrentProcessId();
    if(!candidate)pid=0;
    if(fg!=observedForeground||pid!=observedPid||!lastIdentityRead||now-lastIdentityRead>=2000){
        observedForeground=fg;observedPid=pid;lastIdentityRead=now;observedImage.clear();
        if(pid){
            DWORD cloaked=0;
            if(FAILED(DwmGetWindowAttribute(fg,DWMWA_CLOAKED,&cloaked,sizeof(cloaked)))||!cloaked){
                HANDLE process=OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION,FALSE,pid);
                if(process){
                    wchar_t path[32768]{};DWORD length=32768,after=0;
                    if(QueryFullProcessImageNameW(process,0,path,&length)&&length&&
                       GetWindowThreadProcessId(fg,&after)&&after==pid&&GetForegroundWindow()==fg){
                        auto found=utf(wstring(path,length));
                        if(adaptive_dock::executable(found))observedImage=std::move(found);
                    }
                    CloseHandle(process);
                }
            }
        }
    }
    adaptiveForeground.observe(observedImage,now);
}
inline bool sameExecutable(const string& a,const string& b){
    auto left=ws(a),right=ws(b);
    return !left.empty()&&!right.empty()&&CompareStringOrdinal(left.c_str(),int(left.size()),
        right.c_str(),int(right.size()),TRUE)==CSTR_EQUAL;
}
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
    adaptive_dock::Look effectiveDock;
    bool smartVisible=true,smartWasGaming=false;
    uint64_t normalDue=0;
    bool dock, group, vertical = false, drag = false, moved = false, resize = false, folded = false,
                      hidden = false;
    HWND window = nullptr;
    bool replaces=false,replacementPaintOk=false,desktopSuppressed=false;
    dock_drop::Target* oleDrop=nullptr;
    int dockClockSpace=0,dockSearchSpace=0,dockControlSpace=0;
    vector<control_strip::Cell> dockControls;
    control_strip::Audio stripAudio;
    uint64_t lastStripAudio=0;
    int controlStart()const{return (vertical?h:w)-dockClockSpace-dockSearchSpace-dockControlSpace-px(vertical?5:4);}
    const control_strip::Cell* controlHit(int a,int b)const{
        if(!dock||replaces||a<0||b<0||a>=w||b>=h)return nullptr;
        return control_strip::hit(dockControls,(vertical?b:a)-controlStart());
    }
    bool stripHasAudio()const{return !dockControls.empty()&&std::any_of(dockControls.begin(),dockControls.end(),[](const auto& c){return control_strip::audio(c.action);});}
    int dockDragFrom=-1,dockDragTarget=-1;vector<int> dockDragIndices;J dockDragItems;
    uint64_t hoverStarted=0;bool peekShown=false;
    bool dockSearchHit(int a,int b)const{return dock&&!replaces&&dockSearchSpace>0&&(vertical?b>=h-dockClockSpace-dockSearchSpace-px(5)&&b<h-dockClockSpace-px(5):a>=w-dockClockSpace-dockSearchSpace-px(4)&&a<w-dockClockSpace-px(4));}
    void openDockSearch(){vector<dock_intelligence::Slot> data;for(auto& l:links)data.push_back(l->snapshot());dock_peek::hide(window);dock_search::show(window,std::move(data),desktopOnlyDock());}
    bool desktopOnlyDock()const{return dock&&!replaces&&desktop_dock::onlyDesktop(item);}
    bool hasDockClock()const{return dock&&(replaces||flag(item,"showClock"));}
    bool initialPositionOk=true;
    int lead=0;
    RECT box{};
    POINT origin{};
    int x = 0, y = 0, w = 0, h = 0, unit = 0, icon = 36, hover = -1, page = 0, slots = 1;
    uint64_t due = 0, hideAt = 0;
    float scale = 1, dragScale = 1;
    Links links;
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
        if(!gridMove(x,y))place(); // bounded normal placement fallback; no persistence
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
    dock_motion::Selection dockHover,dockActive;
    HWND dockForeground=nullptr;
    bool dockForegroundKnown=false;
    int activeSlot()const {
        if(!flag(item,"indicator",true))return -1;
        for(size_t i=0;i<links.size();++i)if(links[i]->active)return int(i);
        return -1;
    }
    void seedDockSelection(uint64_t now){
        dockActive.clear();dockActive.set(links.size(),activeSlot(),now,false);
        dockHover.clear();
        dockHover.set(links.size(),flag(item,"zoom",true)?hover:-1,now,false);
    }
    void retargetDockActive(uint64_t now){
        dockActive.set(links.size(),activeSlot(),now,motionAllowed(true),180);
        pace();
    }
    // Lightweight foreground updates avoid re-enumerating processes on
    // every frame. A new/changed window still joins via normal discovery.
    void watchDockForeground(uint64_t now){
        if(!dock||hidden||drag||(!replaces&&!flag(item,"indicator",true)&&!flag(item,"running")))return;
        HWND current=GetForegroundWindow();
        if(dockForegroundKnown&&current==dockForeground)return;
        dockForegroundKnown=true;dockForeground=current;
        bool changed=false;
        for(auto& link:links){
            const auto added=std::find_if(link->windows.begin(),link->windows.end(),[&](const auto& row){
                return reinterpret_cast<HWND>(row.handle)==current&&sameRunningOwner(row);
            });
            const bool active=added!=link->windows.end();
            changed|=link->active!=active;
            link->active=active;
        }
        if(changed){retargetDockActive(now);paint();}
    }
    native_motion::Tween counterMotion;
    vector<int> dockReorder;
    uint64_t reorderAt=0,lastResizePaint=0;
    bool resizeDirty=false;
    vector<wstring> favoritePaths()const{
        vector<wstring> paths;if(dock){for(const auto& link:links)if(link->favoriteIndex>=0||!link->folderId.empty())paths.push_back(link->file);}
        else for(const auto& entry:get(item,"items"))if(entry.is_string())paths.push_back(ws(entry.get<string>()));return paths;
    }
    DockOrderSeed orderSeed()const{return {favoritePaths(),x,y,w,h,unit,page,vertical};}
    void startReorder(const DockOrderSeed* before){
        if(!before||!dock||replaces||!motionAllowed(true)||before->page||page||before->x!=x||before->y!=y||
           before->w!=w||before->h!=h||before->unit!=unit||before->vertical!=vertical)return;
        auto offsets=native_motion::reorderOffsets(before->favorites,favoritePaths());
        if(offsets.empty()||offsets.size()>size_t(slots))return;
        dockReorder=std::move(offsets);reorderAt=ticks();
    }
    float reorderOffset(int i)const{
        if(!reorderAt||i<0||size_t(i)>=dockReorder.size())return 0.f;
        return dockReorder[i]*unit*(1.f-native_motion::eased(ticks()-reorderAt,180));
    }
    void hoverTo(int next){
        if(hover==next)return;hover=next;
        if(dock){dock_peek::hide(window);hoverStarted=ticks();peekShown=false;}
        if(dock)dockHover.set(links.size(),flag(item,"zoom",true)?next:-1,ticks(),motionAllowed(true),170);
        paint();if(dock)pace();
    }
    void resizePaint(){
        auto now=ticks();
        const auto interval=native_motion::frameInterval(policy.frameLimit,num(stats,"cpu",0)>=85);
        if(!motionAllowed(dock)||!lastResizePaint||now-lastResizePaint>=interval){resizeDirty=false;lastResizePaint=now;paint();}
        else{resizeDirty=true;pace();}
    }
    bool nativeMotionPending()const{return dockHover.pending()||dockActive.pending()||reorderAt||resizeDirty||counterMotion.pending||gridSlide.has_value();}
    void frameNativeMotion(uint64_t now){
        bool repaint=dockHover.pending()||dockActive.pending()||reorderAt||resizeDirty||counterMotion.pending;
        stepGridSlide(now);
        const bool allowed=motionAllowed(dock);
        dockHover.settle(now,allowed);
        dockActive.settle(now,allowed);
        counterMotion.settle(now,allowed);
        if(reorderAt&&(!allowed||now-reorderAt>=180)){reorderAt=0;dockReorder.clear();}
        if(resizeDirty){resizeDirty=false;lastResizePaint=now;}
        if(repaint)paint();
    }
    bool adaptiveAppearanceActive()const {
        return dock&&!replaces&&effectiveDock!=adaptive_dock::baseLook(item);
    }
    bool smartEligible()const {
        if(!smartEnabled()||dock||group||drag)return true;
        return smartVisible&&window&&!hidden&&IsWindowVisible(window);
    }
    void checkSmartVisibility(){
        if(dock||group||!smartEnabled()){smartVisible=true;return;}
        RECT rect{};DWORD cloak=0;
        const bool visible=window&&!hidden&&IsWindowVisible(window);
        const bool cloaked=window&&SUCCEEDED(DwmGetWindowAttribute(window,DWMWA_CLOAKED,&cloak,sizeof(cloak)))&&cloak;
        const bool known=window&&!displays.empty()&&GetWindowRect(window,&rect)&&rect.left<rect.right&&rect.top<rect.bottom;
        const bool onDisplay=known&&MonitorFromRect(&rect,MONITOR_DEFAULTTONULL)!=nullptr;
        const auto next=smart_performance::eligible(true,visible,cloaked,known,onDisplay,drag);
        if(smartVisible!=next){smartVisible=next;due=normalDue=0;if(!next){easeUntil=0;}}
    }
    bool autoArrange() const { return !dock && !group && index >= 0 && flag(item, "autoGrid"); }
    int widgetAdaptivePhase()const{
        if(dock||group||safe)return 0;
        return advanced_widget::appearancePhase(str(item,"adaptiveWidget"),ctx.minute,num(stats,"powerSource",-1,-1,1));
    }
    int lastWidgetAdaptivePhase=-1;
    bool widgetDark(bool fallback) const {
        if (dock || group) return flag(item,"night",fallback);
        if(auto phase=widgetAdaptivePhase())return phase==2;
        return widget_appearance::dark(str(item,"widgetTheme"), flag(item,"night",fallback), widgetSystemDark);
    }
    BYTE widgetOpacity() const {
        float alpha = 1.f;
        if (gridFadeAt && !policy.low && !reduced() && !ctx.full && !ctx.game && !ctx.locked &&
            policy.base != "minimal" && num(stats, "cpu", 0) < 85)
            alpha = widget_appearance::arrivalAlpha(unsigned(std::min<uint64_t>(ticks() - gridFadeAt, 180)));
        return BYTE(255 * (dock&&!replaces?effectiveDock.opacity:num(item,"opacity",98,12,100)) / 100 * alpha);
    }
    wstring previousText;
    Panel(string name, int i, const J &v)
        : kind(name), id(str(v, "id")), type(str(v, "type")), index(i), item(v),
          effectiveDock(adaptive_dock::baseLook(v)), dock(name == "docks"),
          group(name == "groups") {}
    ~Panel() {
        if(dock){dock_peek::hide(window);if(dock_search::owner==window)dock_search::close();}
        if (window) {
            guides::hide(window);
            if(oleDrop){dock_drop::remove(oleDrop);oleDrop=nullptr;}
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
        return px(group ? 36 : flag(item, "title", true) ? 28 : 0);
    }
    void place() {
        auto display = screen(str(item, "screen"));
        auto a = display.work;
        int aw = a.right - a.left, ah = a.bottom - a.top;
        scale = display.dpi / 96.f;
        if (dock) {
            auto pos = effectiveDock.side;
            vertical = pos == "left" || pos == "right";
            int gap = px(num(item, "edge", 10, 0, 300));
            icon = px(effectiveDock.icon);
            unit = icon + px(num(item, "spacing", 14, 4, 48));
            dockClockSpace=flag(item,"showClock")?px(vertical?52:88):0;
            dockSearchSpace=flag(item,"quickSearch")?px(42):0;
            if(vertical&&dock_features::reserveLabels(item))unit+=px(18);
            // Keep room for at least one existing pin even at high DPI.
            const auto stripMode=control_strip::effective(str(item,"controlStrip","off"),desktopOnlyDock(),replaces);
            dockControls=control_strip::layout(stripMode,vertical,scale,
                std::max(0,std::min(4096,(vertical?ah:aw))-px(24)-dockClockSpace-dockSearchSpace-unit));
            dockControlSpace=control_strip::extent(dockControls);
            if(stripHasAudio()&&!lastStripAudio){stripAudio=control_strip::readAudio();lastStripAudio=ticks();}
            slots = std::max(1, (std::min(4096,(vertical ? ah : aw)) - px(24)-dockClockSpace-dockSearchSpace-dockControlSpace) / std::max(1,unit));
            int length = std::max(1, std::min(slots, (int)links.size())) * unit + px(16)+dockClockSpace+dockSearchSpace+dockControlSpace;
            int breadth = icon + px(dock_features::reserveLabels(item) ? 42 : 22);
            w = vertical ? breadth : length;
            h = vertical ? length : breadth;
            x = pos == "left" ? a.left + gap : pos == "right" ? a.right - w - gap : a.left + (aw - w) / 2;
            y = pos == "top" ? a.top + gap : pos == "bottom" ? a.bottom - h - gap : a.top + (ah - h) / 2;
        } else {
            x = a.left + px(num(item, "x", 28));
            y = a.top + px(num(item, "y", 36));
            w = px(num(item, "width", 260, 96, 1600));
            h = px(num(item, "height", group ? 260 : 120, 52, 1600));
            folded = group && flag(item, "collapsed");
            if (folded)
                h = titleH();
            unit = px(num(item, "row", 36, 28, 80));
            slots = std::max(1, (h - titleH()) / unit);
        }
        if(replaces){
            dockClockSpace=0;dockSearchSpace=0;dockControlSpace=0;dockControls.clear();
            a=display.bounds;aw=a.right-a.left;ah=a.bottom-a.top;
            h=std::clamp(int(a.bottom-display.work.bottom),px(38),px(76));
            w=aw;x=a.left;y=a.bottom-h;vertical=false;
            const int room=std::max(1,h-(dock_features::reserveLabels(item)?px(18):0)-px(4));
            auto nominal=taskbar::replacementIconSize(h, px(num(item,"icon",34,16,128)), px(10), px(24), dock_features::reserveLabels(item));
            icon=dock_motion::reserveIcon(nominal,room,px(10),flag(item,"zoom",true));
            unit=icon+px(num(item,"spacing",14,6,40));
            slots=std::max(1,(w-px(246))/unit);
            lead=(w-std::min(slots,(int)links.size())*unit)/2;
        }
        w = std::min({w, aw, replaces?16384:4096});
        h = std::min({h, ah, 4096});
        if (autoArrange() && gridPosition) { x = gridPosition->x; y = gridPosition->y; }
        x = std::clamp(x, int(a.left), int(a.right) - w);
        y = std::clamp(y, int(a.top), int(a.bottom) - h);
        page = std::clamp(page, 0, std::max(0, (int)links.size() - slots));
        if (window) {
            // Place desktop panels just above the icon view, out of the way of regular apps.
            HWND after = dock ? HWND_TOPMOST : HWND_BOTTOM;
            UINT flags = SWP_NOACTIVATE;
            if(desktopOnlyDock()){
                // Desktop-only is never topmost, even during the interval
                // between a foreground switch and the visibility poll.
                if(GetWindowLongPtrW(window,GWL_EXSTYLE)&WS_EX_TOPMOST)
                    SetWindowPos(window,HWND_NOTOPMOST,0,0,0,0,SWP_NOMOVE|SWP_NOSIZE|SWP_NOACTIVATE);
                after=desktop_dock::insertAboveDesktop(window);
                if(!after||after==window)flags|=SWP_NOZORDER;
            }else if (!dock) {
                HWND shell = nullptr;
                EnumWindows(
                    [](HWND h, LPARAM data) -> BOOL {
                        if (!FindWindowExW(h, nullptr, L"SHELLDLL_DefView", nullptr))
                            return TRUE;
                        *reinterpret_cast<HWND *>(data) = h;
                        return FALSE;
                    },
                    reinterpret_cast<LPARAM>(&shell));
                if (shell) {
                    after = GetWindow(shell, GW_HWNDPREV);
                    if (after == window || !after)
                        flags |= SWP_NOZORDER;
                }
            }
            initialPositionOk=SetWindowPos(window,after,x,y,w,h,flags)!=FALSE;
        }
    }
    void paint(bool preview=false) {
        if ((!window&&!preview) || w <= 0 || h <= 0 || hidden)
            return;
        if(replaces)replacementPaintOk=false;
        widget_diagnostics::PaintSample measured(!preview&&!dock&&!group&&index>=0,id);
        if (!canvas || canvas->w != w || canvas->h != h)
            canvas = std::make_unique<Canvas>(w, h, scale);
        auto &c = *canvas;
        c.fitCompactWidgetText=!dock&&!group&&std::min(w,h)<px(165);
        c.begin();
        int fg = rgb(item, "fg", 0xf4f5f7), bg = rgb(item, "bg", 0x20242e),
            accent = rgb(item, "accent", rgb(state, "accent", 0x287eff));
        auto style = str(item, "style", "modern");
        lastWidgetAdaptivePhase=widgetAdaptivePhase();
        if(lastWidgetAdaptivePhase==2&&flag(item,"adaptiveGlass"))style="glass";
        if(card() && item.contains("face")){
            bool dark=widgetDark(false);
            bg=rgb(item,"bg",dark?0x0b0b0d:0xffffff);
            fg=rgb(item,"fg",dark?0xffffff:0x111217);
            if(!item.contains("accent"))accent=dark?0x6594ff:0x2557de;
        }
        const auto dockFace=dock&&!replaces?control_strip::face(style):control_strip::Face::original;
        const auto facePalette=control_strip::palette(dockFace);
        if(dockFace!=control_strip::Face::original){
            bg=rgb(item,"bg",facePalette.background);fg=rgb(item,"fg",facePalette.foreground);
        }
        float radius = (float)px(num(item, "radius", 14, 0, 90));
        if(replaces){bg=0x111825;fg=0xffffff;radius=0;style="solid";}
        if (style == "classic")
            radius = 2;
        if(type=="analog"||type=="compass")radius=.5f*std::min(w,h);
        if ((!dock&&!group&&flag(item,"island"))||(dock&&!replaces&&flag(item,"capsule"))) radius=widget_appearance::corner(radius,w,h,true);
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
        else if(dockFace==control_strip::Face::prism){
            // Original translucent palette, not a captured third-party asset.
            // Respect saved background as the first stop and window opacity.
            D2D1_GRADIENT_STOP stops[]={{0.f,D2D1::ColorF(UINT32(bg),.82f)},
                {.48f,D2D1::ColorF(0xF6D5B5,.72f)},{1.f,D2D1::ColorF(UINT32(facePalette.end),.82f)}};
            ComPtr<ID2D1GradientStopCollection> collection;ComPtr<ID2D1LinearGradientBrush> gradient;
            if(SUCCEEDED(c.rt->CreateGradientStopCollection(stops,3,D2D1_GAMMA_2_2,D2D1_EXTEND_MODE_CLAMP,&collection))&&
                SUCCEEDED(c.rt->CreateLinearGradientBrush(D2D1::LinearGradientBrushProperties(D2D1::Point2F(0.f,0.f),D2D1::Point2F(float(w),float(h))),collection.Get(),&gradient)))
                c.rt->FillRoundedRectangle(frame,gradient.Get());
            else c.rt->FillRoundedRectangle(frame,c.color(bg,.76f));
            c.rt->DrawRoundedRectangle(frame,c.color(facePalette.edge,.92f),float(px(1)));
        }else{
            c.rt->FillRoundedRectangle(frame, c.color(bg, alpha));
            if(dockFace!=control_strip::Face::original)c.rt->DrawRoundedRectangle(frame,c.color(facePalette.edge,.85f),float(px(1)));
        }
        if (outline && c.rt)
            c.rt->DrawRoundedRectangle(frame, c.color(accent, .9f), 1.5f);
        int top = liveFace(type)?0:titleH();
        if (!dock && top)
            c.label(wide(item, "name") + (group ? (folded ? L"   +" : L"   −") : L""), pad, px(5), w - 2 * pad,
                    top, 16, fg, L"Harmattan", true);
        if(replaces){
            c.label(L"\uE782",0,0,px(53),h,19,fg,L"Segoe MDL2 Assets");
            c.label(L"Ouzen",px(53),0,px(63),h,15,fg);
            SYSTEMTIME tm{};GetLocalTime(&tm);
            c.label(desktop_dock::clockText(tm.wHour,tm.wMinute,flag(item,"clock12"),ar),w-px(112),0,px(110),h*.52f,13,fg,L"Segoe UI");
            c.label(tr(L"Restore",L"استعادة"),w-px(112),h*.48f,px(110),h*.51f,12,fg);
            previousText=two(tm.wMinute);
        }else if(hasDockClock()&&dockClockSpace>0){
            SYSTEMTIME tm{};GetLocalTime(&tm);
            auto value=desktop_dock::clockText(tm.wHour,tm.wMinute,flag(item,"clock12"),ar);
            if(vertical){auto pos=value.find(L' ');if(pos!=wstring::npos)value[pos]=L'\n';}
            if(vertical)c.label(value,0,std::max(0,h-dockClockSpace-px(5)),w,dockClockSpace,11,fg,L"Segoe UI");
            else c.label(value,std::max(0,w-dockClockSpace-px(4)),0,dockClockSpace,h,13,fg,L"Segoe UI");
            previousText=two(tm.wMinute);
        }
        if(dock&&!replaces&&dockSearchSpace>0){
            auto start=vertical?h-dockClockSpace-dockSearchSpace-px(5):w-dockClockSpace-dockSearchSpace-px(4);
            if(vertical)c.label(L"\uE721",0,start,w,dockSearchSpace,20,fg,L"Segoe MDL2 Assets");
            else c.label(L"\uE721",start,0,dockSearchSpace,h,20,fg,L"Segoe MDL2 Assets");
        }
        if(dock&&!replaces&&!dockControls.empty()){
            const int base=controlStart();
            for(auto cell:dockControls){
                const int start=base+cell.begin,end=base+cell.end;
                const bool available=control_strip::actionable(cell.action,stripAudio.available);
                const bool textOnly=cell.action==control_strip::Action::volume;
                const int ink=available||textOnly?0xF4F5F7:0x9CA3AF;
                const RECT r=vertical?RECT{px(3),start+px(2),w-px(3),end-px(2)}:RECT{start+px(2),px(5),end-px(2),h-px(5)};
                if(r.right<=r.left||r.bottom<=r.top)continue;
                const int tone=control_strip::color(cell.action);
                if(c.rt)c.rt->FillRoundedRectangle(D2D1::RoundedRect(D2D1::RectF(float(r.left),float(r.top),float(r.right),float(r.bottom)),float(px(6)),float(px(6))),c.color(tone,available||textOnly?.98f:.62f));
                else c.fill(r,tone);
                if(control_strip::transport(cell.action)){
                    // Deliberately disabled: no verified transport session in native engine.
                    c.label(control_strip::caption(cell.action,stripAudio,vertical),r.left,r.top,r.right-r.left,(r.bottom-r.top)*.61f,13,ink,L"Segoe UI Symbol");
                    c.label(tr(L"N/A",L"غير متاح"),r.left,r.top+(r.bottom-r.top)*.58f,r.right-r.left,(r.bottom-r.top)*.40f,8,ink);
                }else c.label(control_strip::caption(cell.action,stripAudio,vertical),r.left,r.top,r.right-r.left,r.bottom-r.top,vertical?10:12,ink);
            }
        }
        if(liveFace(type)&&!dock&&!group){drawLive(c,fg,bg,accent,preview);}
        else if (dock || group) {
            if (links.empty() && !folded)
                c.label(dock?tr(L"Drop app shortcuts",L"اسحب اختصارات التطبيقات"):tr(L"Drop files here", L"اسحب الملفات هنا"),0,top,
                    std::max(1,w-(dock&&!vertical?dockClockSpace+dockSearchSpace+dockControlSpace:0)),std::max(1,h-top-(dock&&vertical?dockClockSpace+dockSearchSpace+dockControlSpace:0)),10,fg);
            for (int i = 0; !folded && i < slots && i + page < (int)links.size(); i++) {
                auto &link = *links[i + page];
                bool hot = hover == i + page;
                if (dock) {
                    int start=(replaces?lead:px(8))+i*unit+int(std::round(reorderOffset(i+page)));
                    const int room=vertical?w-px(4):h-(dock_features::reserveLabels(item)?px(18):0)-px(4);
                    const int extra=dock_motion::zoomExtra(icon,unit,room,px(10));
                    const auto now=ticks();
                    const auto amount=dockHover.value(size_t(i+page),now);
                    const auto selected=dockActive.value(size_t(i+page),now);
                    int sz=icon+int(std::round(extra*amount));
                    int left = vertical ? (w - sz) / 2 : start + (unit - sz) / 2,
                        up = vertical ? start + (unit - sz-(dock_features::reserveLabels(item)?px(18):0)) / 2 : replaces
                            ? std::max(0,(h-(dock_features::reserveLabels(item)?px(15):0)-sz)/2)
                            : px(10) + (icon - sz) / 2;
                    if(dockFace!=control_strip::Face::original){
                        const float xx=vertical?float(px(3)):float(start+px(2)),yy=vertical?float(start+px(2)):float(px(3));
                        const float tw=vertical?float(w-px(6)):float(unit-px(4)),th=vertical?float(unit-px(4)):float(h-px(6));
                        if(tw>0&&th>0){
                            const auto tile=D2D1::RoundedRect(D2D1::RectF(xx,yy,xx+tw,yy+th),float(px(6)),float(px(6)));
                            if(c.rt){
                                c.rt->FillRoundedRectangle(tile,c.color(facePalette.tile,dockFace==control_strip::Face::prism?.40f:.97f));
                                c.rt->DrawRoundedRectangle(tile,c.color(facePalette.edge,dockFace==control_strip::Face::prism?.36f:.44f),float(px(1)));
                                if(dockFace!=control_strip::Face::prism&&tw>px(8))
                                    c.rt->DrawLine(D2D1::Point2F(xx+px(4),yy+px(2)),D2D1::Point2F(xx+tw-px(4),yy+px(2)),c.color(facePalette.edge,.38f),float(px(1)));
                            }else c.fill({int(xx),int(yy),int(xx+tw),int(yy+th)},facePalette.tile);
                        }
                    }
                    // Keep hit slots fixed while hover grows, including compact
                    // replacements. A short crossfade emphasizes app switching.
                    if(c.rt && (amount>0 || selected>0)){
                        const float ax=vertical?float(px(3)):float(start+px(2));
                        const float ay=vertical?float(start+px(2)):float(px(3));
                        const float aw=vertical?float(w-px(6)):float(unit-px(4));
                        const float ah=vertical?float(unit-px(4)):float(h-px(6));
                        if(aw>0&&ah>0)c.rt->FillRoundedRectangle(
                            D2D1::RoundedRect(D2D1::RectF(ax,ay,ax+aw,ay+ah),float(px(9)),float(px(9))),
                            c.color(accent,.16f*amount+.13f*selected));
                    }
                    c.icon(link.icon, left, up, sz);
                    // Never write GDI pixels into a Direct2D BeginDraw batch.
                    // The layered D2D surface needs premultiplied alpha; GDI
                    // rectangles can otherwise be wiped by EndDraw or invisible.
                    const auto solidRect=[&](RECT r,int color){
                        if(r.right<=r.left||r.bottom<=r.top)return;
                        if(c.rt)c.rt->FillRectangle(D2D1::RectF(float(r.left),float(r.top),float(r.right),float(r.bottom)),c.color(color,1.f));
                        else c.fill(r,color);
                    };
                    if(flag(item,"separateRunning",true)&&i+page>0&&link.favoriteIndex<0&&!link.imported&&link.members.empty()&&(links[i+page-1]->favoriteIndex>=0||links[i+page-1]->imported||!links[i+page-1]->members.empty())){
                        if(vertical)solidRect({px(5),start-px(2),w-px(5),start},accent);
                        else solidRect({start-px(2),px(6),start,h-px(6)},accent);
                    }
                    if(drag&&dockDragTarget==i+page&&dockDragFrom>=0){
                        if(vertical)solidRect({px(3),start,w-px(3),start+px(3)},accent);
                        else solidRect({start,px(3),start+px(3),h-px(3)},accent);
                    }
                    if(link.progress>=0){auto barY=up+sz-px(3);auto width=std::max(1,sz);auto progressColor=link.progressState=="error"?0xE65D6A:link.progressState=="paused"?0xE7B451:accent;
                        solidRect({left,barY,left+width,barY+px(3)},bg);solidRect({left,barY,left+width*link.progress/100,barY+px(3)},progressColor);
                    }
                    if((link.windows.size()>1||link.members.size()>1)&&c.rt){
                        float r=std::max(4.f,std::min(float(px(9)),float(icon)*.23f));
                        float cx=left+sz-r*.6f,cy=up+r*.6f;
                        c.rt->FillEllipse(D2D1::Ellipse(D2D1::Point2F(cx,cy),r,r),c.color(accent));
                        int contrast=((accent>>16&255)*3+(accent>>8&255)*6+(accent&255))>1450?0x151719:0xffffff;
                        auto amount=link.members.empty()?link.windows.size():link.members.size();auto count=amount>9?wstring(L"9+"):to_wstring(amount);
                        c.label(count,cx-r,cy-r,r*2,r*2,std::max(7.f,r/scale),contrast,L"Segoe UI");
                    }
                    if (dock_features::showLabel(item,hot)){
                        if(vertical)c.label(link.label,0,up+sz,w,px(18),9,fg);
                        else c.label(link.label,start,replaces?h-px(15):up+sz,unit,replaces?px(12):px(18),replaces?9:10,fg);
                    }
                    if (link.running && flag(item, "indicator", true)) {
                        auto pos = vertical ? D2D1::Point2F(float(w - 5), float(up + sz / 2))
                                            : D2D1::Point2F(float(left + sz / 2), float(h - (replaces && dock_features::reserveLabels(item) ? px(2) : 5)));
                        if (!c.rt)
                            c.fill({int(pos.x) - 2, int(pos.y) - 2, int(pos.x) + 3, int(pos.y) + 3},
                                   link.active ? accent : fg);
                        else {
                            const float length=float(px(3))+selected*float(px(8));
                            const float thickness=std::max(1.f,float(px(2)));
                            const auto r=vertical?D2D1::RectF(pos.x-thickness,pos.y-length,pos.x+thickness,pos.y+length):
                                D2D1::RectF(pos.x-length,pos.y-thickness,pos.x+length,pos.y+thickness);
                            c.rt->FillRoundedRectangle(D2D1::RoundedRect(r,thickness,thickness),
                                c.color(selected>.0f?accent:fg,.45f+.55f*selected));
                        }
                    }
                } else {
                    int yy = top + i * unit;
                    if (hot && !c.rt)
                        c.fill({5, yy, w - 5, yy + unit}, accent);
                    if (hot && c.rt)
                        c.rt->FillRoundedRectangle(
                            D2D1::RoundedRect(D2D1::RectF(5, float(yy), w - 5.f, float(yy + unit)), 5, 5),
                            c.color(accent, .32f));
                    c.icon(link.icon, pad, yy + px(5), unit - px(10));
                    c.label(link.label, pad + unit, yy + (unit - px(19)) / 2, w - 2 * pad - unit, unit, 13, fg,
                            L"Segoe UI", true);
                }
            }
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
        if (c.rt && !preview && !dock && !folded && !flag(item, "locked"))
            c.rt->DrawLine(D2D1::Point2F(w - 14.f, h - 6.f), D2D1::Point2F(w - 6.f, h - 14.f), c.color(fg, .45f),
                           1.7f);
        replacementPaintOk=c.present(window,replaces?255:widgetOpacity());
    }
    void ensureInitialWidgetPosition(bool visible=false){
        if(dock||group)return;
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
        if(dock||group){paint();return;}
        replacementPaintOk=false;paint();
        if(!replacementPaintOk){
            // UpdateLayeredWindow can fail during an initial surface setup.
            // Recreate only this bitmap/render target and attempt one retry.
            canvas.reset();paint();
        }
        if(!replacementPaintOk)
            throw std::runtime_error(ar?"تعذّر رسم الويدجت على سطح المكتب":"Windows could not present the widget surface");
    }
    vector<windowsPins::Pin> importedPins;
    void create(const DockOrderSeed* oldOrder=nullptr) {
        if(replaces && flag(item,"importWindowsPins",true)) importedPins=windowsPins::read();
        if (group || dock)
            populate(links, item, dock, replaces, &importedPins);
        if(dock)seedDockSelection(ticks());
        place();
        auto ex =
            WS_EX_LAYERED | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | (flag(item, "through") ? WS_EX_TRANSPARENT : 0);
        window = CreateWindowExW(ex, L"OuzenPanel", L"Ouzen Panel", WS_POPUP, x, y, w, h, nullptr, nullptr,
                                 instance, this);
        if (!window)
            throw std::runtime_error("Panel window unavailable");
        if(dock)oleDrop=dock_drop::install(window,[this](const vector<wstring>& files){return acceptDockDrop(files);});
        if(group||(dock&&!oleDrop))DragAcceptFiles(window,TRUE);
        place();
        ensureInitialWidgetPosition();
        startReorder(oldOrder);
        if(desktopOnlyDock()&&!desktop_dock::visibleOnDesktop()){desktopSuppressed=true;hidden=true;return;}
        if (autoArrange()) { hidden = true; return; }
        initialPaint();
        ShowWindow(window, SW_SHOWNOACTIVATE);
        place();
        ensureInitialWidgetPosition(true);
        hideAt = ticks() + 1500;
    }
    // An override is entirely transient. Do not mutate item or source()
    // (drag/drop, pinning and menu actions persist the actual base settings).
    void applyAdaptiveDock(){
        if(!dock||replaces||desktopOnlyDock()||!window)return;
        auto next=adaptive_dock::lookFor(item,adaptiveForeground.current,sameExecutable);
        if(next==effectiveDock)return;
        POINT cursor{};RECT oldBounds{};
        // Never move an interactive dock out from beneath the pointer or a
        // captured gesture. The latest stable application will be picked up
        // once the pointer leaves. Hidden autohide docks may relocate.
        if(drag||GetCapture()==window||(!hidden&&GetCursorPos(&cursor)&&
            GetWindowRect(window,&oldBounds)&&PtInRect(&oldBounds,cursor)))return;
        auto before=effectiveDock;effectiveDock=next;
        try{
            if(next.side==before.side&&next.icon==before.icon&&canvas&&!hidden){
                if(!canvas->presentCached(window,widgetOpacity()))paint();
            }else{
                hover=-1;seedDockSelection(ticks());reorderAt=0;dockReorder.clear();
                place();if(!hidden)paint();
            }
            // Keep the normal mouse-reveal interval after repositioning.
            hideAt=ticks()+1500;
        }catch(...){
            effectiveDock=before;place();if(!hidden)paint();throw;
        }
    }
    bool updateDesktopDock(uint64_t now){
        if(!desktopOnlyDock()||!window)return true;
        if(!desktop_dock::visibleOnDesktop()){
            if(!desktopSuppressed||IsWindowVisible(window)){
                dock_peek::hide(window);peekShown=false;
                desktopSuppressed=true;hidden=true;hover=-1;dockHover.clear();dockActive.clear();
                reorderAt=0;dockReorder.clear();dockForegroundKnown=false;
                if(GetCapture()==window)ReleaseCapture();
                ShowWindow(window,SW_HIDE);
            }
            return false;
        }
        if(desktopSuppressed){
            desktopSuppressed=false;hidden=false;due=0;hideAt=now+1500;
            hover=-1;dockForegroundKnown=false;
            populate(links,item,true,false,&importedPins);seedDockSelection(now);
            place();paint();ShowWindow(window,SW_SHOWNOACTIVATE);place();
        }
        return true;
    }
    void tick() {
        auto now = ticks();
        if(dock&&!updateDesktopDock(now))return;
        if(dock){applyAdaptiveDock();dock_peek::verifyLive(window,now);}
        if(dock&&flag(item,"windowPreview")&&!hidden&&!drag&&hover>=0&&size_t(hover)<links.size()&&hoverStarted&&now-hoverStarted>=450&&!peekShown){
            POINT cursor{};RECT bounds{};
            if(GetCursorPos(&cursor)&&GetWindowRect(window,&bounds)&&PtInRect(&bounds,cursor)&&GetAncestor(WindowFromPoint(cursor),GA_ROOT)==window){
                const auto back=rgb(item,"bg",0x20242E),text=rgb(item,"fg",0xFFFFFF);
                dock_peek::show(window,links[hover]->snapshot(),desktopOnlyDock(),flag(item,"thumbnailPreview"),Canvas::bgr(back),Canvas::bgr(text));peekShown=true;
            }
        }
        if(replaces && taskbar::original){
            if(!replacementPaintOk || !taskbar::owns(taskbar::original) || !taskbar::guardAlive() ||
               (now>=hideAt && IsWindowVisible(taskbar::original))){
                restoreReplacement();return;
            }

        }
        if (dock && flag(item, "autohide")) {
            POINT p;
            GetCursorPos(&p);
            RECT r{x - 6, y - 6, x + w + 6, y + h + 6};
            if (PtInRect(&r, p)) {
                hideAt = now + 1000;
                if (hidden) {
                    hidden = false;
                    paint();
                    ShowWindow(window, SW_SHOWNOACTIVATE);
                }
            } else if (!hidden && now > hideAt) {
                hidden = true;
                dock_peek::hide(window);peekShown=false;ShowWindow(window, SW_HIDE);
            }
        }
        if(dock)watchDockForeground(now);
        const bool adaptiveGaming=smartEnabled()&&!dock&&!group&&ctx.game;
        if(adaptiveGaming!=smartWasGaming){smartWasGaming=adaptiveGaming;due=normalDue=0;}
        if(!dock&&!group&&smartEnabled()&&!smartEligible()){
            if(periodicPanel(item))smart_performance::count(smartSkippedTicks);
            due=normalDue=0;return;
        }
        if(!dock&&!group&&!hidden&&!drag&&lastWidgetAdaptivePhase!=widgetAdaptivePhase()){paint();}
        if (hidden || drag || now < due){
            if(adaptiveGaming&&!hidden&&!drag&&periodicPanel(item)&&normalDue&&now>=normalDue)smart_performance::count(smartThrottledTicks);
            return;
        }
        const int defaultInterval=dock?4:group?1:smart_performance::defaultWidgetInterval(smartEnabled(),type,flag(item,"seconds",true));
        const int normal=std::max(policy.low ? 5 : 1, num(item,"refresh",defaultInterval,1,3600));
        normalDue=now+1000ull*normal;
        due=now+1000ull*smart_performance::intervalSeconds(smartEnabled()&&!dock&&!group,ctx.game,normal);
        if (dock) {
            if(stripHasAudio()&&(!lastStripAudio||now-lastStripAudio>=1000)){
                auto fresh=control_strip::readAudio();lastStripAudio=now;
                if(fresh!=stripAudio){stripAudio=fresh;paint();}
            }
            if (hasDockClock() || flag(item, "running") || flag(item, "indicator", true)||flag(item,"windowPreview")||flag(item,"showProgress")) {
                SYSTEMTIME tm{};GetLocalTime(&tm);
                vector<wstring> prior;
                for(const auto& link:links)prior.push_back(link->file);
                const bool changed=populate(links, item, true, replaces, &importedPins);
                const bool layoutChanged=prior.size()!=links.size()||
                    !std::equal(prior.begin(),prior.end(),links.begin(),links.end(),
                        [](const auto& file,const auto& link){return file==link->file;});
                if(changed || (hasDockClock() && previousText!=two(tm.wMinute))) {
                    if(changed){dock_peek::hide(window);peekShown=false;hoverStarted=now;}
                    if(layoutChanged){
                        hover=-1;seedDockSelection(now);reorderAt=0;dockReorder.clear();place();
                    }else retargetDockActive(now);
                    paint();
                }
            }
        } else if(!group&&liveFace(type)){sampleLive();}
        else if (!group && periodicPanel(item)) {
            if ((type == "clock" || type == "date" || type == "calendar" || type == "world" || type == "cpu" ||
                 type == "ram" || type == "battery" || type == "gpu") &&
                content(item) == previousText)
                return;
            paint();
        }
    }
    int hit(int a, int b) {
        if (!group && !dock)
            return -1;
        if(a<0||a>=w||b<0||b>=h)return -1;
        if(replaces&&taskbar::replacementHit(a,b,w,h,px(53),px(116),px(112))!=taskbar::BarHit::Links)return -1;
        if(dock&&!replaces&&(dockClockSpace+dockSearchSpace+dockControlSpace)>0&&(vertical?b>=h-dockClockSpace-dockSearchSpace-dockControlSpace-px(5):a>=w-dockClockSpace-dockSearchSpace-dockControlSpace-px(4)))return -1;
        int t = dock ? (vertical ? b : a) - (replaces?lead:px(8)) : b - titleH();
        if (t < 0 || t / unit >= slots || t / unit + page >= (int)links.size())
            return -1;
        return t / unit + page;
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
    int acceptDockDrop(const vector<wstring>& files){
        if(!dock||safe||closing||files.empty()||files.size()>16)return 0;
        auto match=desktop_dock::find(state,id);if(!match)return 0;
        auto& current=state["docks"][*match];if(!flag(current,"enabled",true))return 0;
        const J old=current;J next=current;int added=0;
        auto resolve=[](const string& path){auto f=ws(path);return desktop_dock::normalFile(f)?utf(localAppTarget(f)):string{};};
        for(auto& file:files){
            if(!desktop_dock::normalFile(file))continue;
            auto target=localAppTarget(file);
            if(target.empty()||!desktop_dock::normalFile(target)||extension(utf(target))!=".exe")continue;
            if(desktop_dock::addShortcut(next,utf(file),utf(target),desktop_dock::equal,resolve))++added;
        }
        if(!added)return 0;
        current=std::move(next);try{saveState();}catch(...){current=old;throw;}
        applied=J();requestRefresh();return added;
    }
    void menu(int a, int b) {
        if (GetCapture() == window)
            ReleaseCapture();
        if(dock)dock_peek::hide(window);
        drag = false;
        auto hitIndex = hit(a, b);
        if(reorderAt){reorderAt=0;dockReorder.clear();paint();return;}
        HMENU menu = CreatePopupMenu();
        if(!menu)return;
        int favorite=hitIndex>=0?links[hitIndex]->favoriteIndex:-1;
        if (hitIndex >= 0) {
            AppendMenuW(menu,MF_STRING,1,dock&&links[hitIndex]->windows.size()>1?tr(L"Choose running window…",L"اختيار نافذة مفتوحة…"):tr(L"Open",L"فتح"));
            int count=(int)get(item,"items").size();
            if(dock&&links[hitIndex]->pinnable())AppendMenuW(menu,MF_STRING,12,tr(L"Pin to Ouzen favorites",L"تثبيت في مفضلة أوزن"));
            if(favorite>=0&&favorite<count){
                if(favorite>0)
                    AppendMenuW(menu, MF_STRING, 2, tr(L"Move earlier", L"نقل للخلف"));
                if (favorite + 1 < count)
                    AppendMenuW(menu, MF_STRING, 3, tr(L"Move later", L"نقل للأمام"));
                AppendMenuW(menu, MF_STRING, 4, dock?tr(L"Remove from dock", L"إزالة من شريط أوزن"):tr(L"Unpin shortcut", L"إزالة الاختصار"));
            }else if(dock&&desktop_dock::pathCandidate(utf(links[hitIndex]->file)))
                AppendMenuW(menu,MF_STRING,4,tr(L"Remove from dock",L"إزالة من شريط أوزن"));
        }
        if(dock&&index>=0){
            if(hitIndex>=0)AppendMenuW(menu,MF_SEPARATOR,0,nullptr);
            AppendMenuW(menu,MF_STRING,13,tr(L"Customize this dock…",L"تخصيص شريط أوزن…"));
            AppendMenuW(menu,MF_STRING,18,tr(L"Search dock apps…",L"بحث تطبيقات الشريط…"));
            if(hitIndex>=0&&!links[hitIndex]->folderId.empty())AppendMenuW(menu,MF_STRING,19,tr(L"Ungroup app folder",L"فك مجموعة التطبيقات"));
            AppendMenuW(menu,MF_STRING| (flag(item,"clock12")?MF_CHECKED:0),15,tr(L"12-hour clock",L"ساعة بنظام ١٢ ساعة"));
            if(!replaces)AppendMenuW(menu,MF_STRING| (flag(item,"showClock")?MF_CHECKED:0),16,tr(L"Show dock clock",L"إظهار ساعة الشريط"));
            if(!get(item,"excludedApps").empty())AppendMenuW(menu,MF_STRING,14,tr(L"Show hidden running apps again",L"إظهار التطبيقات المفتوحة المخفية مجدداً"));
            if(replaces)AppendMenuW(menu,MF_STRING,17,tr(L"Restore Windows taskbar",L"استعادة شريط ويندوز"));
        }
        if (group)
            AppendMenuW(menu, MF_STRING, 5, tr(L"Collapse / expand", L"طي أو توسيع"));
        if (type == "pomodoro" || type == "stopwatch" || type=="focus")
            AppendMenuW(menu, MF_STRING, 6, tr(L"Reset timer", L"تصفير المؤقت"));
        if(!dock&&!group&&index>=0){
            AppendMenuW(menu,MF_STRING,10,tr(L"Customize this widget…",L"تخصيص هذا الويدجت…"));
            if(str(item,"menuStyle","full")!="compact")AppendMenuW(menu,MF_STRING,11,tr(L"Compare widget render costs (10 s)",L"مقارنة تكلفة رسم الويدجت (١٠ ثوانٍ)"));
            if(str(item,"menuStyle")=="grouped")AppendMenuW(menu,MF_SEPARATOR,0,nullptr);
            AppendMenuW(menu,MF_STRING,9,tr(L"Light / dark card",L"تبديل البطاقة بين الفاتح والداكن"));
        }
        if (index >= 0 && !dock)
            AppendMenuW(menu, MF_STRING | (flag(item, "locked") ? MF_CHECKED : 0), 7,
                        tr(L"Lock position", L"تثبيت الموقع"));
        if(!dock&&(group||index<0||str(item,"menuStyle","full")!="compact"))AppendMenuW(menu, MF_STRING, 8, tr(L"Edit in Ouzen", L"تحرير في Ouzen"));
        POINT p;
        GetCursorPos(&p);
        const HWND priorForeground=GetForegroundWindow();
        const bool restoreDesktop=desktopOnlyDock()&&desktop_dock::visibleOnDesktop();
        SetForegroundWindow(host);
        int cmd = TrackPopupMenu(menu, TPM_RETURNCMD | TPM_RIGHTBUTTON | (ar ? TPM_LAYOUTRTL : 0), p.x, p.y, 0, host, nullptr);
        DestroyMenu(menu);
        PostMessageW(host,WM_NULL,0,0);
        // Restore only the desktop focus that this explicit menu borrowed.
        if(restoreDesktop&&cmd!=1&&GetForegroundWindow()==host&&IsWindow(priorForeground))SetForegroundWindow(priorForeground);
        if(cmd==13){quickedit::open(item,window);return;}
        if(cmd==18&&dock){openDockSearch();return;}
        if(cmd==19&&dock&&hitIndex>=0&&!links[hitIndex]->folderId.empty()){
            auto match=desktop_dock::find(state,id);if(!match)return;
            auto& current=state["docks"][*match];J old=current;auto& arr=current["appFolders"];if(!arr.is_array())return;
            auto folder=links[hitIndex]->folderId;arr.erase(std::remove_if(arr.begin(),arr.end(),[&](const J& f){return str(f,"id")==folder;}),arr.end());
            try{saveState();}catch(...){current=old;throw;}applied=J();requestRefresh();return;
        }
        if(cmd==17&&replaces){restoreReplacement();return;}
        if(dock&&(cmd==14||cmd==15||cmd==16)){
            auto match=desktop_dock::find(state,id);if(!match)return;
            auto& current=state["docks"][*match];J old=current;
            if(cmd==14)current.erase("excludedApps");
            else if(cmd==15)current["clock12"]=!flag(current,"clock12");
            else if(!replaces)current["showClock"]=!flag(current,"showClock");
            try{saveState();}catch(...){current=old;throw;}
            applied=J();requestRefresh();return;
        }
        if(cmd==1&&hitIndex>=0)links[hitIndex]->open(dock);
        if(((cmd>=2&&cmd<=4)||cmd==12)&&hitIndex>=0){
            // Apply only the shortcut list and only if its observed ordering
            // still matches the engine state. Never write Windows pins.
            auto current=source();
            if(!current||get(*current,"items")!=get(item,"items")){requestRefresh();return;}
            const J old=*current;
            if(dock&&cmd==4){
                auto& link=*links[hitIndex];J next=*current;
                if(favorite>=0){
                    if(!desktop_dock::removeShortcut(next,favorite,utf(link.file),utf(link.matchExe),desktop_dock::equal))return;
                }else{
                    desktop_dock::hidePath(next,utf(link.file),desktop_dock::equal);
                    desktop_dock::hidePath(next,utf(link.matchExe),desktop_dock::equal);
                }
                if(next==*current)return;*current=std::move(next);
                try{saveState();}catch(...){*current=old;throw;}
                applied=J();requestRefresh();return;
            }
            auto arr=get(*current,"items");
            if(cmd==12&&dock&&links[hitIndex]->pinnable()){
                auto file=utf(links[hitIndex]->file);
                if(!desktop_dock::hasPath(arr,file,desktop_dock::equal)&&arr.size()<80){arr.push_back(file);desktop_dock::unhide(*current,file,file,desktop_dock::equal);}
            }else if(cmd>=2&&cmd<=4&&favorite>=0&&favorite<(int)arr.size()){
                if(cmd==4)arr.erase(arr.begin()+favorite);
                else{
                    int target=favorite+(cmd==2?-1:1);
                    if(target<0||target>=(int)arr.size())return;
                    std::swap(arr[favorite],arr[target]);
                }
            }else return;
            (*current)["items"]=arr;
            try{saveState();}catch(...){*current=old;throw;}
            applied=J();requestRefresh();
            return;
        }
        if (cmd == 5)
            item["collapsed"] = !folded;
        if (cmd == 6) {
            clocks[id] = {};
            paint();
        }
        if (cmd == 7)
            item["locked"] = !flag(item, "locked");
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
            launchUI(dock ? L"--full dock" : group ? L"--full groups" : L"--full widgets");
        if (cmd == 5 || cmd == 7) {
            persist();
            requestRefresh();
        }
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
            if(dock&&reorderAt){reorderAt=0;dockReorder.clear();paint();return 0;}
            lastResizePaint=0;resizeDirty=false;
            if(dock){dock_peek::hide(window);dockDragFrom=dockDragTarget=-1;dockDragIndices.clear();dockDragItems=J();
                const auto hitIndex=hit(a,b);if(!replaces&&flag(item,"reorderDrag",true)&&hitIndex>=0){
                    const auto& l=*links[hitIndex];if(l.favoriteIndex>=0)dockDragIndices.push_back(l.favoriteIndex);
                    else for(const auto& member:l.members)if(member.favoriteIndex>=0)dockDragIndices.push_back(member.favoriteIndex);
                    if(!dockDragIndices.empty()){dockDragFrom=hitIndex;dockDragItems=get(item,"items");}}}
            origin = p;
            drag = true;
            moved = false;
            resize = !folded && a > w - px(19) && b > h - px(19);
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
            if (drag && !dock && !flag(item, "locked") && index >= 0) {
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
                } else if (group) {
                    x = snap(box.left + dx, grid);
                    y = snap(box.top + dy, grid);
                    SetWindowPos(window, nullptr, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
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
            } else if(drag&&dock&&dockDragFrom>=0){
                if(abs(p.x-origin.x)+abs(p.y-origin.y)>=std::max(5,px(5)))moved=true;
                if(moved){int target=hit(a,b);int next=target>=0&&(links[target]->favoriteIndex>=0||!links[target]->members.empty())?target:-1;if(next!=dockDragTarget){dockDragTarget=next;paint();}}
            } else if (group || dock) {
                int i=hit(a,b);
                hoverTo(i);
                TRACKMOUSEEVENT ev{sizeof(ev), TME_LEAVE, window};
                TrackMouseEvent(&ev);
            }
            return 0;
        }
        if(msg==WM_MOUSELEAVE){hoverTo(-1);return 0;}
        if (msg == WM_MOUSEWHEEL && (dock || group)) {
            page = std::clamp(page + (GET_WHEEL_DELTA_WPARAM(wp) > 0 ? -1 : 1), 0,
                              std::max(0, (int)links.size() - slots));
            hover=-1;seedDockSelection(ticks());reorderAt=0;dockReorder.clear();paint();
            return 0;
        }
        if (msg == WM_CAPTURECHANGED || msg == WM_CANCELMODE) {
            const bool restore=drag&&moved&&!dock&&!group;
            drag=false;resizeDirty=false;
            if(dock){dockDragFrom=dockDragTarget=-1;dockDragIndices.clear();dockDragItems=J();}
            guides::hide(window);
            if(msg==WM_CANCELMODE&&GetCapture()==window)ReleaseCapture();
            if(restore){place();paint();}
            return 0;
        }
        if (msg == WM_LBUTTONUP && drag) {
            const auto from=dockDragFrom,to=dockDragTarget;const auto observed=dockDragItems;const auto indices=dockDragIndices;const auto didMove=moved;
            drag = false;resizeDirty=false;
            guides::hide(window);
            ReleaseCapture();
            if(dock&&from>=0&&didMove){
                if(to>=0&&size_t(to)<links.size()&&hit(a,b)==to){auto match=desktop_dock::find(state,id);if(match){auto& current=state["docks"][*match];J old=current;
                    const auto dest=links[to]->favoriteIndex>=0?links[to]->favoriteIndex:links[to]->members.empty()?-1:links[to]->members.front().favoriteIndex;
                    if(dock_features::reorderBlock(current,observed,indices,dest,desktop_dock::equal)){
                        try{saveState();}catch(...){current=old;throw;}applied=J();requestRefresh();}}}
                dockDragFrom=dockDragTarget=-1;dockDragIndices.clear();dockDragItems=J();paint();return 0;
            }
            if(dock&&!didMove){
                if(auto cell=controlHit(a,b)){
                    // Recheck desktop classification at click, not solely on the timer.
                    if(desktop_dock::visibleOnDesktop()&&control_strip::actionable(cell->action,stripAudio.available)){
                        const auto action=cell->action;
                        control_strip::invoke(action);
                        if(control_strip::audio(action)){stripAudio=control_strip::readAudio();lastStripAudio=ticks();paint();}
                    }
                    return 0;
                }
                if(dockSearchHit(a,b)){openDockSearch();return 0;}
            }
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
                if(resize||group){
                    item["width"] = int(std::lround(w / scale));
                    if (!folded) item["height"] = int(std::lround(h / scale));
                }
                if(!dock&&!group){
                    // Preserve concurrent main or quick-editor edits.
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
                }else persist();
                place();
                paint();
            } else if (replaces) {
                auto restoreWindowsBar = [] {
                    return restoreReplacement();
                };
                switch (taskbar::replacementHit(a,b,w,h,px(53),px(116),px(112))) {
                    case taskbar::BarHit::Outside: break;
                    case taskbar::BarHit::Start:
                        if (!startPanel::show(motionAllowed(true))) {
                            restoreWindowsBar();
                            logError(ar?"تعذر فتح قائمة ابدأ، تم استعادة شريط ويندوز.":"Ouzen Start unavailable; restored Windows taskbar.");
                            MessageBoxW(host,tr(L"Ouzen Start couldn't open. The Windows taskbar was restored.",
                                                L"تعذّر فتح قائمة أوزن. تم استعادة شريط ويندوز."),
                                        L"Ouzen Desktop",MB_OK|MB_ICONWARNING);
                        }
                        break;
                    case taskbar::BarHit::Ouzen: launchUI(L"--full dock"); break;
                    case taskbar::BarHit::Restore: restoreWindowsBar(); break;
                    case taskbar::BarHit::Links:
                        if (int i=hit(a,b); i>=0) links[i]->open(true);
                        break;
                }
            } else if (group && b < titleH()) {
                item["collapsed"] = !folded;
                persist();
                place();
                paint();
            } else if (int i = hit(a, b); i >= 0)
                links[i]->open(dock);
            else if (!dock && !group && b >= titleH()) {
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
        if (msg == WM_DROPFILES) {
            auto drop = (HDROP)wp;
            if(dock){
                auto files=dock_drop::paths(drop);DragFinish(drop);
                acceptDockDrop(files);return 0;
            }
            UINT count = DragQueryFileW(drop, 0xffffffff, nullptr, 0);
            for (UINT i = 0; i < count; i++) {
                wchar_t path[32768];
                if (DragQueryFileW(drop, i, path, 32768) && localPath(utf(path)))
                    item["items"].push_back(utf(path));
            }
            DragFinish(drop);
            persist();
            requestRefresh();
            return 0;
        }
        if (msg == WM_RBUTTONUP) {
            menu(a, b);
            return 0;
        }
        if (msg == WM_DPICHANGED || msg == WM_DISPLAYCHANGE) {
            if(msg==WM_DPICHANGED&&drag&&!dock&&!group)return 0;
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
        if(p.get()==&moving || p->dock || p->group || p->hidden || !p->window || !IsWindowVisible(p->window))continue;
        if(screen(str(p->item,"screen")).id!=mon.id)continue;
        if(p->w<=0||p->h<=0)continue;
        result.push_back({p->x,p->y,p->x+p->w,p->y+p->h});
    }
    return result;
}
inline vector<widget_render_stats::Target> diagnosticTargets(){
    vector<widget_render_stats::Target> result;
    for(const auto& p:all){
        if(p->dock||p->group||p->hidden||p->index<0||!p->window||!IsWindowVisible(p->window))continue;
        result.push_back({p->id,str(p->item,"name",p->type),p->type,p->x,p->y});
        if(result.size()>widget_render_stats::Sample::maxWidgets)break;
    }
    return result;
}
inline bool hasAdaptiveDock(){
    return std::any_of(all.begin(),all.end(),[](const auto& p){
        return p->dock&&!p->replaces&&!p->desktopOnlyDock()&&adaptive_dock::configured(p->item);
    });
}
inline void updateSmartDemand(){
    metricDemand.clear();
    for(auto& p:all){
        p->checkSmartVisibility();
        if(!p->dock&&!p->group&&p->smartEligible())metricDemand.insert(p->type);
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
    for(auto& p:all)if(!p->dock&&!p->group){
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
        if (!p->dock && !p->group && str(p->item,"widgetTheme") == "system" && !p->hidden)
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
    J sig = J::array({get(state, "widgets"), get(state, "docks"), get(state, "groups"), str(state, "accent"),
                      policy.profile, policy.base, policy.hideDock, policy.hideWidgets, ar, safe, organizer::active()});
    if (!force && sig == applied)
        return;
    if (menuDepth) {
        SetTimer(host, 4, 400, nullptr);
        return;
    }
    cancelInitialWidgetRetry();
    std::map<string,DockOrderSeed> oldOrders;
    if(motionAllowed(true))for(const auto& panel:all)if(panel->dock&&!panel->replaces&&!panel->hidden)oldOrders.emplace(panel->id,panel->orderSeed());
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
    // Retire the guard for the old HWND before destroying the old dock.
    // If it already recovered Explorer (for example after a freeze), don't
    // silently take the taskbar back when this settings rebuild runs.
    if(taskbar::original&&!taskbar::guardAlive())restoreReplacement();
    startPanel::destroy();taskbar::restore();
    applied = sig;
    all.clear();
    KillTimer(host, 5);
    if (policy.hideWidgets || !want("music"))
        mciSendStringW(L"close ouzenSong", nullptr, 0, nullptr);
    bool replaced=false;
    auto add = [&](string kind, int index, J entry) {
        try {
            auto panel = std::make_unique<Panel>(kind, index, entry);
            if(!replaced && panel->dock && desktop_dock::replacementRequested(entry)){
                panel->item["side"]="bottom";panel->item["screen"]="";
                panel->item["through"]=false;panel->item["autohide"]=false;
                panel->effectiveDock=adaptive_dock::baseLook(panel->item);
                panel->replaces=true;
            }
            auto prior=oldOrders.find(panel->id);
            panel->create(prior==oldOrders.end()?nullptr:&prior->second);
            if(panel->replaces){
                if(!panel->replacementPaintOk||!IsWindowVisible(panel->window)||!startPanel::prepare(panel->window,restoreReplacement)||!taskbar::begin(panel->window)){
                    startPanel::destroy();taskbar::restore();panel->replaces=false;
                    // Fall back to the original floating dock settings, rather
                    // than leaving an invisible/full-width forced replacement.
                    panel->item=entry;panel->item["replaceBar"]=false;
                    panel->effectiveDock=adaptive_dock::baseLook(panel->item);
                    panel->importedPins.clear();
                    auto style=GetWindowLongPtrW(panel->window,GWL_EXSTYLE);
                    SetWindowLongPtrW(panel->window,GWL_EXSTYLE,flag(entry,"through")?style|WS_EX_TRANSPARENT:style&~WS_EX_TRANSPARENT);
                    populate(panel->links,panel->item,true);panel->seedDockSelection(ticks());
                    panel->place();panel->paint();ShowWindow(panel->window,SW_SHOWNOACTIVATE);
                    // A refusal is a genuine off state, not an enabled-looking
                    // setting that can silently hide Explorer on a later reload.
                    if(auto* saved=panel->source()){
                        (*saved)["replaceBar"]=false;
                        try{saveState();}catch(const std::exception& e){logError(e.what());taskbar::retryAfter=UINT64_MAX;}
                    }
                    logError(ar?"تعذر استبدال شريط المهام، تم إبقاء شريط ويندوز.":"Windows taskbar replacement unavailable");
                }else replaced=true;
            }
            all.push_back(std::move(panel));
        } catch (std::exception &e) {
            if(kind=="widgets"&&index>=0&&!str(entry,"id").empty())
                initialWidgetRetries.push_back({index,str(entry,"id")});
            if(taskbar::original&&!taskbar::ownsReplacement(taskbar::replacementWindow,GetCurrentProcessId())){
                startPanel::destroy();taskbar::restore();replaced=false;
            }
            logError(e.what());
        }
    };
    if (!safe && !workspace::clean)
        for (string k : {"groups", "widgets", "docks"}) {
            if ((k == "docks" && policy.hideDock) || (k == "widgets" && policy.hideWidgets) ||
                (k == "groups" && (organizer::active() || policy.base == "gaming" || policy.base == "minimal")))
                continue;
            int i = -1;
            for (auto &v : get(state, k)) {
                ++i;
                if (!flag(v, "enabled", true))
                    continue;
                auto type = str(v, "type");
                if (k == "widgets" && policy.base == "minimal")
                    continue;
                if (!str(v, "profile").empty() && str(v, "profile") != policy.profile)
                    continue;
                J entry = v;
                if(k=="docks"&&desktop_dock::onlyDesktop(entry)&&flag(entry,"replaceBar")){
                    entry["replaceBar"]=false;
                    // Migration keeps favorites and all appearance values. Only
                    // the conflicting optional taskbar replacement is disabled.
                    if(state.contains(k)&&size_t(i)<state[k].size()){
                        state[k][i]["replaceBar"]=false;
                        try{saveState();}catch(const std::exception& e){logError(e.what());}
                    }
                    logError(ar?"وضع سطح المكتب فقط يُبقي شريط ويندوز الأصلي.":"Desktop-only dock keeps the original Windows taskbar.");
                }
                if (k == "docks" && policy.base == "minimal") {
                    entry["style"] = "minimal";
                    entry["zoom"] = false;
                }
                if (policy.base == "night" && (k != "widgets" || str(entry,"widgetTheme").empty()))
                    entry["bg"] = "#10131B";
                if (policy.base == "anime")
                    entry["accent"] = "#F29EC8";
                add(k, i, entry);
            }
        }
    if(!replaced){startPanel::destroy();taskbar::restore();}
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
    if(!hasAdaptiveDock())clearAdaptiveForeground();
    updateSmartDemand();
    for (auto &p : all)
        if (p->dock && (p->replaces || p->desktopOnlyDock() || p->hasDockClock() || flag(p->item, "autohide") || flag(p->item,"running") || flag(p->item,"indicator",true)||flag(p->item,"windowPreview")||flag(p->item,"showProgress") || adaptive_dock::configured(p->item))) {
            SetTimer(host, 5, dock_motion::foregroundPollMs, nullptr);
            break;
        }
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
    // Only auto-grid widgets may need rearrangement to account for a
    // recovered widget; existing ordinary widgets and docks are untouched.
    if(recovered){
        if(std::any_of(all.begin(),all.end(),[](const auto& p){return p->autoArrange();}))
            arrangeWidgets({},{});
        updateSmartDemand();
        updateTimers();
    }
}
inline void tick(bool dockOnly = false) {
    if (menuDepth)
        return;
    if(hasAdaptiveDock())observeAdaptiveForeground();
    for (auto &p : all)
        if (!dockOnly || (p->dock && (p->replaces || p->desktopOnlyDock() || p->hasDockClock() || flag(p->item, "autohide") || flag(p->item,"running") || flag(p->item,"indicator",true)||flag(p->item,"windowPreview")||flag(p->item,"showProgress") || adaptive_dock::configured(p->item))))
            try {
                p->tick();
            } catch (std::exception &e) {
                logError(e.what());
            }
}
inline void clear() {
    dock_peek::hide();dock_search::close();
    cancelInitialWidgetRetry();
    widget_diagnostics::close();
    guides::close();
    quickedit::close();
    KillTimer(host,86); output.reset();
    startPanel::destroy();taskbar::restore();
    all.clear();
    mciSendStringW(L"close ouzenSong", nullptr, 0, nullptr);
    wic.Reset();
    harmattan.Reset();fonts.Reset();
    d2d.Reset();
}
} // namespace ouzen::panels
