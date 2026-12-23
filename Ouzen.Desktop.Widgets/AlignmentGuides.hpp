#pragma once
#include "WidgetSnap.hpp"

namespace ouzen::panels::guides {
inline HWND verticalLine=nullptr,horizontalLine=nullptr,owner=nullptr;
inline LRESULT CALLBACK proc(HWND hwnd,UINT m,WPARAM wp,LPARAM lp){
    if(m==WM_MOUSEACTIVATE)return MA_NOACTIVATE;
    if(m==WM_NCHITTEST)return HTTRANSPARENT;
    if(m==WM_ERASEBKGND)return 1;
    if(m==WM_PAINT){
        PAINTSTRUCT paint{};HDC dc=BeginPaint(hwnd,&paint);RECT r{};GetClientRect(hwnd,&r);
        SetDCBrushColor(dc,RGB(22,25,29));FillRect(dc,&r,(HBRUSH)GetStockObject(DC_BRUSH));
        if(r.right>r.bottom){++r.top;--r.bottom;}else{++r.left;--r.right;}
        SetDCBrushColor(dc,RGB(211,248,54));FillRect(dc,&r,(HBRUSH)GetStockObject(DC_BRUSH));
        EndPaint(hwnd,&paint);return 0;
    }
    return DefWindowProcW(hwnd,m,wp,lp);
}
inline HWND line(HWND& window){
    if(window && IsWindow(window))return window;
    WNDCLASSW c{};c.hInstance=instance;c.lpfnWndProc=proc;c.lpszClassName=L"Ouzen.Widget.AlignmentGuide.1";
    if(!RegisterClassW(&c) && GetLastError()!=ERROR_CLASS_ALREADY_EXISTS)return nullptr;
    window=CreateWindowExW(WS_EX_NOACTIVATE|WS_EX_TOOLWINDOW|WS_EX_TRANSPARENT|WS_EX_LAYERED,
        c.lpszClassName,L"",WS_POPUP,0,0,1,1,nullptr,nullptr,instance,nullptr);
    if(window)SetLayeredWindowAttributes(window,0,230,LWA_ALPHA);
    return window;
}
inline void hide(HWND panel=nullptr) {
    if(panel && owner!=panel)return;
    if(verticalLine)ShowWindow(verticalLine,SW_HIDE);
    if(horizontalLine)ShowWindow(horizontalLine,SW_HIDE);
    owner=nullptr;
}
inline void close() {
    hide();
    if(verticalLine)DestroyWindow(verticalLine);
    if(horizontalLine)DestroyWindow(horizontalLine);
    verticalLine=horizontalLine=nullptr;
}
inline void show(HWND panel,const widget_snap::Result& pos,const Display& mon){
    if(owner!=panel){hide();owner=panel;}
    int stroke=std::clamp((mon.dpi*3+95)/96,3,12);
    const auto r=mon.work;
    auto draw=[&](HWND& h,std::optional<int> coordinate,bool vertical){
        if(!coordinate){if(h)ShowWindow(h,SW_HIDE);return;}
        if(!line(h))return;
        int x=vertical?std::clamp(*coordinate-stroke/2,int(r.left),std::max(int(r.left),int(r.right)-stroke)):int(r.left);
        int y=vertical?int(r.top):std::clamp(*coordinate-stroke/2,int(r.top),std::max(int(r.top),int(r.bottom)-stroke));
        int w=vertical?stroke:int(r.right-r.left),height=vertical?int(r.bottom-r.top):stroke;
        SetWindowPos(h,HWND_TOPMOST,x,y,w,height,SWP_NOACTIVATE|SWP_SHOWWINDOW);
        InvalidateRect(h,nullptr,FALSE);
    };
    draw(verticalLine,pos.vertical,true);draw(horizontalLine,pos.horizontal,false);
}
} // namespace ouzen::panels::guides
