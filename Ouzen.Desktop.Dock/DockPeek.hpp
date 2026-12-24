#pragma once
#include "Launch.hpp"
namespace ouzen::dock_peek {
inline HWND popup=nullptr,anchor=nullptr;inline HTHUMBNAIL thumbnail=nullptr;
inline std::optional<dock_intelligence::Running> liveSource;inline uint64_t checkedAt=0;
inline vector<wstring> lines;inline COLORREF bg=RGB(30,34,42),fg=RGB(240,242,248);inline HFONT font=nullptr;
inline bool sameUserAndIntegrity(const dock_intelligence::Running& r){
    if(!sameRunningOwner(r))return false;
    DWORD currentSession=0,sourceSession=0;if(!ProcessIdToSessionId(GetCurrentProcessId(),&currentSession)||!ProcessIdToSessionId(r.pid,&sourceSession)||currentSession!=sourceSession)return false;
    HANDLE process=OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION,FALSE,r.pid),a=nullptr,b=nullptr;
    if(!process)return false;
    bool ok=OpenProcessToken(process,TOKEN_QUERY,&a)&&OpenProcessToken(GetCurrentProcess(),TOKEN_QUERY,&b);CloseHandle(process);
    auto token=[](HANDLE t,TOKEN_INFORMATION_CLASS cls){DWORD n=0;GetTokenInformation(t,cls,nullptr,0,&n);vector<BYTE> data;
        if(n&&n<=65536){data.resize(n);if(!GetTokenInformation(t,cls,data.data(),n,&n))data.clear();}return data;};
    if(ok){auto au=token(a,TokenUser),bu=token(b,TokenUser),ai=token(a,TokenIntegrityLevel),bi=token(b,TokenIntegrityLevel);
        ok=!au.empty()&&!bu.empty()&&!ai.empty()&&!bi.empty();
        if(ok){auto ta=reinterpret_cast<TOKEN_USER*>(au.data()),tb=reinterpret_cast<TOKEN_USER*>(bu.data());
            auto ia=reinterpret_cast<TOKEN_MANDATORY_LABEL*>(ai.data()),ib=reinterpret_cast<TOKEN_MANDATORY_LABEL*>(bi.data());
            ok=IsValidSid(ta->User.Sid)&&IsValidSid(tb->User.Sid)&&EqualSid(ta->User.Sid,tb->User.Sid)&&
                IsValidSid(ia->Label.Sid)&&IsValidSid(ib->Label.Sid)&&EqualSid(ia->Label.Sid,ib->Label.Sid);}}
    if(a)CloseHandle(a);if(b)CloseHandle(b);return ok&&sameRunningOwner(r);
}
inline void hide(HWND only=nullptr){if(only&&anchor!=only)return;
    if(thumbnail){DwmUnregisterThumbnail(thumbnail);thumbnail=nullptr;}
    if(popup){DestroyWindow(popup);popup=nullptr;}if(font){DeleteObject(font);font=nullptr;}anchor=nullptr;liveSource.reset();checkedAt=0;lines.clear();
}
inline LRESULT CALLBACK proc(HWND w,UINT msg,WPARAM wp,LPARAM lp){
    if(msg==WM_MOUSEACTIVATE)return MA_NOACTIVATE;
    if(msg==WM_NCHITTEST)return HTTRANSPARENT;
    if(msg==WM_PAINT){PAINTSTRUCT ps{};auto dc=BeginPaint(w,&ps);RECT r{};GetClientRect(w,&r);
        auto brush=CreateSolidBrush(bg);FillRect(dc,&r,brush);DeleteObject(brush);SetTextColor(dc,fg);SetBkMode(dc,TRANSPARENT);
        auto old=font?SelectObject(dc,font):nullptr;int dpi=GetDpiForWindow(w),line=MulDiv(24,dpi?dpi:96,96),pad=MulDiv(10,dpi?dpi:96,96);int y=pad;
        for(auto s:lines){RECT text{pad,y,r.right-pad,y+line};DrawTextW(dc,s.c_str(),int(s.size()),&text,DT_SINGLELINE|DT_VCENTER|DT_END_ELLIPSIS|DT_NOPREFIX|(ar?DT_RIGHT|DT_RTLREADING:DT_LEFT));y+=line;}
        if(old)SelectObject(dc,old);EndPaint(w,&ps);return 0;}
    return DefWindowProcW(w,msg,wp,lp);
}
inline void verifyLive(HWND panel,uint64_t now){
    if(anchor!=panel||!thumbnail||!liveSource||now-checkedAt<500)return;checkedAt=now;
    const auto w=reinterpret_cast<HWND>(liveSource->handle);DWORD affinity=0,cloaked=0;
    if(!sameUserAndIntegrity(*liveSource)||!IsWindowVisible(w)||IsIconic(w)||FAILED(DwmGetWindowAttribute(w,DWMWA_CLOAKED,&cloaked,sizeof(cloaked)))||cloaked||!GetWindowDisplayAffinity(w,&affinity)||affinity!=WDA_NONE)hide(panel);
}
inline bool show(HWND panel,const dock_intelligence::Slot& slot,bool desktopOnly,bool live,COLORREF back,COLORREF text){
    if(!panel||!IsWindowVisible(panel)||slot.windows.empty())return false;
    hide();anchor=panel;bg=back;fg=text;lines.push_back(slot.label);
    vector<dock_intelligence::Running> eligible;for(auto& r:slot.windows)if(eligible.size()<5&&sameUserAndIntegrity(r))eligible.push_back(r);
    if(eligible.empty()){hide();return false;}
    for(auto& r:eligible){auto caption=r.title;if(caption.size()>100)caption.resize(100);lines.push_back(caption);}
    if(slot.progress>=0)lines.push_back(tr(L"Reported download: ",L"تنزيل مُبلّغ عنه: ")+to_wstring(slot.progress)+L"%");
    HWND source=nullptr;DWORD affinity=0,cloaked=0;
    if(live&&eligible.size()==1){auto w=reinterpret_cast<HWND>(eligible.front().handle);
        if(IsWindowVisible(w)&&!IsIconic(w)&&SUCCEEDED(DwmGetWindowAttribute(w,DWMWA_CLOAKED,&cloaked,sizeof(cloaked)))&&!cloaked&&
            GetWindowDisplayAffinity(w,&affinity)&&affinity==WDA_NONE&&sameRunningOwner(eligible.front()))source=w;}
    WNDCLASSW wc{};wc.hInstance=instance;wc.lpfnWndProc=proc;wc.lpszClassName=L"OuzenDockPeek";if(!RegisterClassW(&wc)&&GetLastError()!=ERROR_CLASS_ALREADY_EXISTS){hide();return false;}
    auto dpi=GetDpiForWindow(panel);auto px=[&](int v){return MulDiv(v,dpi?dpi:96,96);};
    RECT bounds{};MONITORINFO mon{sizeof(mon)};if(!GetWindowRect(panel,&bounds)||!GetMonitorInfoW(MonitorFromWindow(panel,MONITOR_DEFAULTTONEAREST),&mon)){hide();return false;}
    auto work=mon.rcWork;int width=std::min<int>(px(320),work.right-work.left),height=px(20+24*int(lines.size())+(source?176:0));
    if(width<px(150)||height>work.bottom-work.top){hide();return false;}
    POINT cursor{};GetCursorPos(&cursor);int x=std::clamp(int(cursor.x)-width/2,int(work.left),int(work.right)-width);
    int y=bounds.top-height-px(8);if(y<work.top)y=bounds.bottom+px(8);if(y+height>work.bottom){hide();return false;}
    popup=CreateWindowExW(WS_EX_NOACTIVATE|WS_EX_TOOLWINDOW|WS_EX_TRANSPARENT|(desktopOnly?0:WS_EX_TOPMOST),wc.lpszClassName,tr(L"Open windows preview",L"معاينة النوافذ المفتوحة"),WS_POPUP|WS_BORDER,
                          x,y,width,height,panel,nullptr,instance,nullptr);
    if(!popup){hide();return false;}font=CreateFontW(-px(15),0,0,0,FW_NORMAL,FALSE,FALSE,FALSE,DEFAULT_CHARSET,0,0,CLEARTYPE_QUALITY,0,L"Segoe UI");
    if(source&&SUCCEEDED(DwmRegisterThumbnail(popup,source,&thumbnail))){
        DWM_THUMBNAIL_PROPERTIES props{};props.dwFlags=DWM_TNP_RECTDESTINATION|DWM_TNP_VISIBLE|DWM_TNP_OPACITY|DWM_TNP_SOURCECLIENTAREAONLY;
        props.rcDestination={px(10),px(10+24*int(lines.size())),width-px(10),height-px(10)};props.fVisible=TRUE;props.opacity=255;props.fSourceClientAreaOnly=TRUE;
        if(!sameRunningOwner(eligible.front())||FAILED(DwmUpdateThumbnailProperties(thumbnail,&props))){DwmUnregisterThumbnail(thumbnail);thumbnail=nullptr;}
        else{liveSource=eligible.front();checkedAt=ticks();}
    }
    if(source&&!thumbnail){height=px(20+24*int(lines.size()));SetWindowPos(popup,nullptr,x,y,width,height,SWP_NOZORDER|SWP_NOACTIVATE);}
    ShowWindow(popup,SW_SHOWNOACTIVATE);return IsWindowVisible(popup)!=FALSE;
}
}
namespace ouzen::dock_search {
inline HWND popup=nullptr,edit=nullptr,list=nullptr,openButton=nullptr,owner=nullptr;inline HFONT font=nullptr;
inline vector<dock_intelligence::Slot> slots;inline vector<size_t> rows;
inline void close(){if(popup)DestroyWindow(popup);popup=edit=list=openButton=owner=nullptr;slots.clear();rows.clear();if(font){DeleteObject(font);font=nullptr;}}
inline void filter(){if(!edit||!list)return;wchar_t q[129]{};GetWindowTextW(edit,q,129);rows.clear();SendMessageW(list,LB_RESETCONTENT,0,0);
    for(size_t i=0;i<slots.size();++i){auto& s=slots[i];if(!dock_features::matches(s.label,q)&&!std::any_of(s.windows.begin(),s.windows.end(),[&](const auto& w){return dock_features::matches(w.title,q);}))continue;
        if(SendMessageW(list,LB_ADDSTRING,0,reinterpret_cast<LPARAM>(s.label.c_str()))>=0)rows.push_back(i);}
    if(!rows.empty())SendMessageW(list,LB_SETCURSEL,0,0);EnableWindow(openButton,!rows.empty());
}
inline void activate(){auto index=SendMessageW(list,LB_GETCURSEL,0,0);if(index<0||size_t(index)>=rows.size())return;
    auto selected=slots[rows[size_t(index)]];close();Link link(selected);link.open(false);}
inline LRESULT CALLBACK proc(HWND w,UINT msg,WPARAM wp,LPARAM lp){
    if(msg==WM_COMMAND){if(LOWORD(wp)==101&&HIWORD(wp)==EN_CHANGE)filter();else if((LOWORD(wp)==102&&HIWORD(wp)==LBN_DBLCLK)||(LOWORD(wp)==103&&HIWORD(wp)==BN_CLICKED))activate();return 0;}
    if(msg==WM_CLOSE||(msg==WM_ACTIVATE&&LOWORD(wp)==WA_INACTIVE)){ShowWindow(w,SW_HIDE);return 0;}
    return DefWindowProcW(w,msg,wp,lp);}
inline LRESULT CALLBACK keys(HWND w,UINT msg,WPARAM wp,LPARAM lp,UINT_PTR,DWORD_PTR){
    if(msg==WM_GETDLGCODE&&lp){auto k=reinterpret_cast<MSG*>(lp)->wParam;if(k==VK_RETURN||k==VK_ESCAPE||k==VK_DOWN||k==VK_TAB)return DLGC_WANTMESSAGE;}
    if(msg==WM_KEYDOWN){if(wp==VK_RETURN){activate();return 0;}if(wp==VK_ESCAPE){ShowWindow(popup,SW_HIDE);return 0;}if(wp==VK_DOWN&&w==edit){SetFocus(list);return 0;}if(wp==VK_TAB){SetFocus(GetNextDlgTabItem(popup,w,(GetKeyState(VK_SHIFT)&0x8000)!=0));return 0;}}
    return DefSubclassProc(w,msg,wp,lp);}
inline bool show(HWND anchor,vector<dock_intelligence::Slot> entries,bool desktopOnly){
    close();owner=anchor;for(auto& s:entries){if(s.members.empty())slots.push_back(std::move(s));else for(auto& m:s.members)slots.push_back(m);}
    WNDCLASSW wc{};wc.hInstance=instance;wc.lpfnWndProc=proc;wc.lpszClassName=L"OuzenDockSearch";wc.hCursor=LoadCursorW(nullptr,IDC_ARROW);wc.hbrBackground=(HBRUSH)(COLOR_WINDOW+1);
    if(!RegisterClassW(&wc)&&GetLastError()!=ERROR_CLASS_ALREADY_EXISTS)return false;
    auto dpi=GetDpiForWindow(anchor);auto px=[&](int v){return MulDiv(v,dpi?dpi:96,96);};RECT a{};MONITORINFO m{sizeof(m)};
    if(!GetWindowRect(anchor,&a)||!GetMonitorInfoW(MonitorFromWindow(anchor,MONITOR_DEFAULTTONEAREST),&m))return false;
    auto available=m.rcWork;int w=px(310),h=px(280);if(w>available.right-available.left||h>available.bottom-available.top)return false;
    int x=std::clamp(int(a.left),int(available.left),int(available.right)-w),y=a.top-h-px(8);
    if(y<available.top)y=a.bottom+px(8);if(y+h>available.bottom)y=std::clamp(int(a.top),int(available.top),int(available.bottom)-h);
    popup=CreateWindowExW(WS_EX_TOOLWINDOW|(desktopOnly?0:WS_EX_TOPMOST)|(ar?WS_EX_LAYOUTRTL|WS_EX_RTLREADING:0),wc.lpszClassName,tr(L"Search dock apps",L"بحث تطبيقات الشريط"),WS_POPUP|WS_BORDER|WS_CLIPCHILDREN,x,y,w,h,host,nullptr,instance,nullptr);
    if(!popup)return false;font=CreateFontW(-px(16),0,0,0,FW_NORMAL,FALSE,FALSE,FALSE,DEFAULT_CHARSET,0,0,CLEARTYPE_QUALITY,0,L"Segoe UI");
    auto control=[&](const wchar_t* cls,const wchar_t* title,DWORD style,int x,int y,int w,int h,int id){auto c=CreateWindowExW(WS_EX_CLIENTEDGE,cls,title,WS_VISIBLE|WS_CHILD|WS_TABSTOP|style,px(x),px(y),px(w),px(h),popup,reinterpret_cast<HMENU>(INT_PTR(id)),instance,nullptr);if(c){SendMessageW(c,WM_SETFONT,(WPARAM)font,TRUE);SetWindowSubclass(c,keys,1,0);}return c;};
    edit=control(L"EDIT",L"",ES_AUTOHSCROLL,10,10,290,32,101);list=control(L"LISTBOX",L"",LBS_NOTIFY|WS_VSCROLL,10,50,290,176,102);
    openButton=control(L"BUTTON",tr(L"Open",L"فتح"),BS_DEFPUSHBUTTON,100,236,110,32,103);if(!edit||!list||!openButton){close();return false;}
    SendMessageW(edit,EM_SETLIMITTEXT,128,0);SendMessageW(edit,EM_SETCUEBANNER,TRUE,(LPARAM)tr(L"Search favorites and open windows",L"ابحث في المفضلة والنوافذ المفتوحة"));filter();
    ShowWindow(popup,SW_SHOW);SetForegroundWindow(popup);SetFocus(edit);return IsWindowVisible(popup)&&GetForegroundWindow()==popup;
}
}
