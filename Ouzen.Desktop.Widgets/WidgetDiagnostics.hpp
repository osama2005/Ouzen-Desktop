#pragma once
#include "WidgetRenderStats.hpp"
#include <chrono>
#include <cwchar>

namespace ouzen::panels::widget_diagnostics {
inline widget_render_stats::Sample sample;
inline HWND dialog=nullptr,output=nullptr;
inline uint64_t deadline=0;
inline bool arabic=false, capped=false;
inline constexpr unsigned sampleSeconds=10;
inline constexpr UINT_PTR timerId=1;
inline const wchar_t* l(const wchar_t* en,const wchar_t* arText){return arabic?arText:en;}

// No timing or lookup on the ordinary paint path unless user explicitly
// starts the ten-second diagnostic. This measures paint + present latency.
struct PaintSample {
    const string* id=nullptr;
    std::chrono::steady_clock::time_point began{};
    PaintSample(bool eligible,const string& key){
        if(eligible&&sample.active()&&ticks()<deadline&&sample.watching(key)){
            id=&key;began=std::chrono::steady_clock::now();
        }
    }
    ~PaintSample(){
        if(!id || !sample.active())return;
        auto elapsed=std::chrono::duration_cast<std::chrono::microseconds>(std::chrono::steady_clock::now()-began).count();
        sample.record(*id,uint64_t(std::max<int64_t>(0,elapsed)));
    }
};
inline wstring milliseconds(double microseconds){
    wchar_t n[36]{};
    std::swprintf(n,36,L"%.2f",microseconds/1000.0);
    return n;
}
inline HWND control(HWND parent,const wchar_t* cls,const wchar_t* title,DWORD style,int x,int y,int w,int h,int id=0,DWORD ex=0){
    RECT r{LONG(x),LONG(y),LONG(x+w),LONG(y+h)};MapDialogRect(parent,&r);
    auto c=CreateWindowExW(ex,cls,title,WS_CHILD|WS_VISIBLE|style,r.left,r.top,r.right-r.left,r.bottom-r.top,
         parent,reinterpret_cast<HMENU>(INT_PTR(id)),instance,nullptr);
    if(c)SendMessageW(c,WM_SETFONT,SendMessageW(parent,WM_GETFONT,0,0),TRUE);
    return c;
}
inline void progress(){
    if(!dialog||!output)return;
    auto now=ticks();
    if(now<deadline){
        auto remain=(deadline-now+999)/1000;
        wstring s=wstring(l(L"Measuring widget rendering… ",L"جاري قياس رسم الويدجت… "))+to_wstring(remain)+l(L" seconds left.\r\n\r\nUse the desktop normally, or close this window to cancel.",L" ثوانٍ متبقية.\r\n\r\nاستخدم سطح المكتب كالمعتاد أو أغلق النافذة لإيقاف القياس.");
        SetWindowTextW(output,s.c_str());return;
    }
    sample.stop();KillTimer(dialog,timerId);
    wstring report=l(L"Ranked by observed total render time (10-second window).\r\n",L"الترتيب حسب إجمالي زمن الرسم خلال عينة من ١٠ ثوانٍ.\r\n");
    if(capped)report+=l(L"Only the first 128 visible widgets were sampled.\r\n",L"تم قياس أول ١٢٨ ويدجت ظاهراً فقط.\r\n");
    report+=l(L"Includes drawing and presentation time, not CPU%, RAM or shared engine costs. A static widget can have no frames in this sample.\r\n\r\n",L"يشمل زمن الرسم والعرض؛ ليس نسبة CPU أو RAM ولا تكاليف المحرك المشتركة. قد لا يرسم الويدجت الثابت أي إطار خلال العينة.\r\n\r\n");
    int index=0;
    for(const auto& r:sample.ranked()){
        report+=to_wstring(++index)+L". "+ws(r.target.name.empty()?r.target.type:r.target.name)+L" ("+to_wstring(r.target.x)+L", "+to_wstring(r.target.y)+L")\r\n";
        if(!r.frames)report+=l(L"   No renders observed.\r\n\r\n",L"   لم يُرصد رسم خلال العينة.\r\n\r\n");
        else report+=L"   "+wstring(l(L"Render count: ",L"مرات الرسم: "))+to_wstring(r.frames)+
            l(L" · Total ms: ",L" · الإجمالي مللي ثانية: ")+milliseconds(double(r.totalUs))+
            l(L" · Mean ms: ",L" · المتوسط مللي ثانية: ")+milliseconds(double(r.totalUs)/r.frames)+
            l(L" · Peak ms: ",L" · الأعلى مللي ثانية: ")+milliseconds(double(r.maxUs))+L"\r\n\r\n";
    }
    if(!index)report+=l(L"No visible saved widgets were available.",L"لا توجد ويدجت محفوظة ظاهرة للقياس.");
    SetWindowTextW(output,report.c_str());
}
inline INT_PTR CALLBACK proc(HWND hwnd,UINT msg,WPARAM wp,LPARAM){
    try{
        if(msg==WM_INITDIALOG){
            dialog=hwnd;
            output=control(hwnd,L"EDIT",L"",WS_TABSTOP|ES_MULTILINE|ES_AUTOVSCROLL|ES_READONLY|WS_VSCROLL|WS_BORDER,
                12,12,328,169,600,WS_EX_CLIENTEDGE);
            auto button=control(hwnd,L"BUTTON",l(L"Close",L"إغلاق"),WS_TABSTOP|BS_DEFPUSHBUTTON,260,188,80,22,IDCANCEL);
            if(!output||!button||!SetTimer(hwnd,timerId,1000,nullptr)){sample.stop();DestroyWindow(hwnd);return FALSE;}
            SendMessageW(output,EM_SETLIMITTEXT,1000000,0);
            progress();return TRUE;
        }
        if(msg==WM_TIMER&&wp==timerId){progress();return TRUE;}
        if(msg==WM_CLOSE || (msg==WM_COMMAND&&(LOWORD(wp)==IDCANCEL||LOWORD(wp)==IDOK))){DestroyWindow(hwnd);return TRUE;}
        if(msg==WM_NCDESTROY){KillTimer(hwnd,timerId);sample.stop();dialog=output=nullptr;return FALSE;}
    }catch(...){sample.stop();DestroyWindow(hwnd);return TRUE;}
    return FALSE;
}
inline void close(){
    sample.stop();
    if(dialog&&IsWindow(dialog))DestroyWindow(dialog);
    dialog=output=nullptr;
}
inline bool dispatch(MSG& msg){return dialog&&IsWindow(dialog)&&IsDialogMessageW(dialog,&msg);}
inline bool open(const vector<widget_render_stats::Target>& targets){
    if(closing||safe)return false;
    if(dialog&&IsWindow(dialog)){SetForegroundWindow(dialog);return true;}
    if(targets.empty()){
        MessageBoxW(host,tr(L"Show at least one widget on the desktop before measuring.",L"أظهر ويدجت واحداً على الأقل على سطح المكتب قبل القياس."),L"Ouzen Desktop",MB_OK|MB_ICONINFORMATION);
        return false;
    }
    close();arabic=ar;capped=targets.size()>widget_render_stats::Sample::maxWidgets;
    sample.start(targets);deadline=ticks()+sampleSeconds*1000;
    vector<WORD> t;
    auto word=[&](WORD v){t.push_back(v);};auto dword=[&](DWORD v){word(LOWORD(v));word(HIWORD(v));};
    dword(WS_POPUP|WS_CAPTION|WS_SYSMENU|DS_SETFONT|DS_MODALFRAME|DS_CENTER);
    dword(WS_EX_TOOLWINDOW|(arabic?WS_EX_LAYOUTRTL|WS_EX_RTLREADING:0));
    word(0);word(0);word(0);word(352);word(222);word(0);word(0);
    for(auto c:wstring(l(L"Widget render costs",L"تكلفة رسم الويدجت")))word(WORD(c));word(0);
    word(9);for(auto c:wstring(L"Segoe UI"))word(WORD(c));word(0);
    HWND h=CreateDialogIndirectParamW(instance,reinterpret_cast<LPCDLGTEMPLATEW>(t.data()),host,proc,0);
    if(!h||!IsWindow(h)){close();return false;}
    ShowWindow(h,SW_SHOW);SetForegroundWindow(h);return true;
}
} // namespace ouzen::panels::widget_diagnostics
