#pragma once
#include "../Ouzen.Desktop.Core/Common.hpp"
#include <knownfolders.h>

namespace ouzen::startPanel {
struct PidlFree { void operator()(ITEMIDLIST* id) const { CoTaskMemFree(id); } };
using Pidl = std::unique_ptr<ITEMIDLIST,PidlFree>;
struct Entry { wstring name; Pidl id; };
inline vector<Entry> apps;
inline vector<size_t> rows;
inline HWND popup=nullptr, edit=nullptr, list=nullptr, status=nullptr, openButton=nullptr;
inline HFONT font=nullptr;
inline HWND from=nullptr;
inline bool (*restoreBar)()=nullptr;
constexpr int Search=101, Apps=102, Open=103, Restore=104;

inline bool collect() {
    apps.clear();
    PIDLIST_ABSOLUTE folderId=nullptr;
    if (FAILED(SHGetKnownFolderIDList(FOLDERID_AppsFolder,0,nullptr,&folderId))) return false;
    Pidl root(folderId);
    ComPtr<IShellFolder> desktop,shell;
    ComPtr<IEnumIDList> entries;
    if (FAILED(SHGetDesktopFolder(&desktop)) ||
        FAILED(desktop->BindToObject(root.get(),nullptr,IID_PPV_ARGS(&shell))) ||
        shell->EnumObjects(nullptr,SHCONTF_NONFOLDERS,&entries)!=S_OK || !entries) return false;
    for (unsigned n=0; n<2048; ++n) {
        PITEMID_CHILD childId=nullptr;
        if (entries->Next(1,&childId,nullptr)!=S_OK) break;
        Pidl child(childId);
        Pidl full(ILCombine(root.get(),child.get()));
        PWSTR name=nullptr;
        if (full && SUCCEEDED(SHGetNameFromIDList(full.get(),SIGDN_NORMALDISPLAY,&name)) && name) {
            if (*name) apps.push_back({name,std::move(full)});
            CoTaskMemFree(name);
        }
    }
    std::stable_sort(apps.begin(),apps.end(),[](const auto& a,const auto& b){
        return CompareStringEx(LOCALE_NAME_USER_DEFAULT,NORM_IGNORECASE,a.name.c_str(),-1,b.name.c_str(),-1,
                               nullptr,nullptr,0)==CSTR_LESS_THAN;
    });
    return !apps.empty();
}
inline void filter() {
    wchar_t q[128]{};
    const int len=GetWindowTextW(edit,q,128);
    rows.clear();
    SendMessageW(list,WM_SETREDRAW,FALSE,0);
    SendMessageW(list,LB_RESETCONTENT,0,0);
    for(size_t i=0;i<apps.size();++i) {
        auto &name=apps[i].name;
        if(len && FindNLSStringEx(LOCALE_NAME_USER_DEFAULT,FIND_FROMSTART|NORM_IGNORECASE|NORM_IGNORENONSPACE,
                                 name.c_str(),int(name.size()),q,len,nullptr,nullptr,nullptr,0)<0) continue;
        const auto index=SendMessageW(list,LB_ADDSTRING,0,(LPARAM)name.c_str());
        if(index>=0) rows.push_back(i);
    }
    if(!rows.empty()) SendMessageW(list,LB_SETCURSEL,0,0);
    SendMessageW(list,WM_SETREDRAW,TRUE,0);
    InvalidateRect(list,nullptr,TRUE);
    EnableWindow(openButton,!rows.empty());
    SetWindowTextW(status,rows.empty()?tr(L"No apps found.",L"ما في تطبيقات مطابقة."):L"");
}
inline void launchSelected() {
    const auto index=SendMessageW(list,LB_GETCURSEL,0,0);
    if(index<0 || size_t(index)>=rows.size()) return;
    SHELLEXECUTEINFOW se{sizeof(se)};
    se.fMask=SEE_MASK_INVOKEIDLIST|SEE_MASK_FLAG_NO_UI;
    se.hwnd=popup;se.lpVerb=L"open";se.lpIDList=apps[rows[size_t(index)]].id.get();se.nShow=SW_SHOWNORMAL;
    if(ShellExecuteExW(&se)) ShowWindow(popup,SW_HIDE);
    else SetWindowTextW(status,tr(L"Windows couldn't open this app.",L"ويندوز ما قدر يفتح التطبيق."));
}
inline LRESULT CALLBACK controlKeys(HWND w,UINT msg,WPARAM wp,LPARAM lp,UINT_PTR,DWORD_PTR) {
    if(msg==WM_GETDLGCODE && lp) {
        auto k=reinterpret_cast<MSG*>(lp)->wParam;
        if(k==VK_ESCAPE || k==VK_TAB || k==VK_RETURN || (w==edit && k==VK_DOWN)) return DLGC_WANTMESSAGE;
    }
    if(msg==WM_KEYDOWN) {
        if(wp==VK_ESCAPE) { ShowWindow(popup,SW_HIDE); return 0; }
        if(wp==VK_RETURN && (w==edit || w==list)) { launchSelected(); return 0; }
        if(wp==VK_DOWN && w==edit) { if(!rows.empty())SetFocus(list); return 0; }
        if(wp==VK_TAB) { SetFocus(GetNextDlgTabItem(popup,w,(GetKeyState(VK_SHIFT)&0x8000)!=0));return 0; }
    }
    return DefSubclassProc(w,msg,wp,lp);
}
inline LRESULT CALLBACK windowProc(HWND wnd,UINT msg,WPARAM wp,LPARAM lp) {
    if(msg==WM_COMMAND) {
        switch(LOWORD(wp)) {
        case Search: if(HIWORD(wp)==EN_CHANGE && list && status && openButton)filter(); break;
        case Apps: if(HIWORD(wp)==LBN_DBLCLK)launchSelected();break;
        case Open: if(HIWORD(wp)==BN_CLICKED)launchSelected();break;
        case Restore: if(HIWORD(wp)==BN_CLICKED && restoreBar){ ShowWindow(wnd,SW_HIDE);restoreBar(); }break;
        }
        return 0;
    }
    if(msg==WM_CLOSE || (msg==WM_ACTIVATE && LOWORD(wp)==WA_INACTIVE)) {
        ShowWindow(wnd,SW_HIDE); return 0;
    }
    return DefWindowProcW(wnd,msg,wp,lp);
}
inline void dismiss() { if(popup) ShowWindow(popup,SW_HIDE); }
inline void destroy() {
    if(popup) DestroyWindow(popup);
    if(font) DeleteObject(font);
    popup=edit=list=status=openButton=nullptr;
    font=nullptr;from=nullptr;restoreBar=nullptr;rows.clear();apps.clear();
}
inline bool prepare(HWND anchor,bool(*restore)()) {
    destroy();
    WNDCLASSW wc{};wc.hInstance=instance;wc.lpfnWndProc=windowProc;
    wc.hCursor=LoadCursorW(nullptr,IDC_ARROW);wc.hbrBackground=(HBRUSH)(COLOR_WINDOW+1);wc.lpszClassName=L"OuzenStartPanel";
    if(!RegisterClassW(&wc) && GetLastError()!=ERROR_CLASS_ALREADY_EXISTS)return false;
    const auto dpi=GetDpiForWindow(anchor);
    auto p=[&](int x){return MulDiv(x,dpi?dpi:96,96);};
    RECT anchorBounds{};
    MONITORINFO mon{sizeof(mon)};
    if(!GetWindowRect(anchor,&anchorBounds) ||
       !GetMonitorInfoW(MonitorFromWindow(anchor,MONITOR_DEFAULTTONEAREST),&mon) ||
       anchorBounds.top-mon.rcMonitor.top<p(408) ||
       anchorBounds.right-anchorBounds.left<p(378))return false;
    const DWORD rtl=ar?WS_EX_LAYOUTRTL|WS_EX_RTLREADING:0;
    popup=CreateWindowExW(WS_EX_TOOLWINDOW|WS_EX_TOPMOST|rtl,L"OuzenStartPanel",
                          tr(L"Ouzen Start",L"قائمة أوزن"),WS_POPUP|WS_BORDER|WS_CLIPCHILDREN,
                          0,0,p(378),p(408),host,nullptr,instance,nullptr);
    if(!popup)return false;
    from=anchor;restoreBar=restore;
    font=CreateFontW(-p(17),0,0,0,FW_NORMAL,FALSE,FALSE,FALSE,DEFAULT_CHARSET,
                     OUT_DEFAULT_PRECIS,CLIP_DEFAULT_PRECIS,CLEARTYPE_QUALITY,DEFAULT_PITCH,L"Harmattan");
    auto control=[&](DWORD ex,LPCWSTR klass,LPCWSTR title,DWORD style,int x,int y,int w,int h,int id) {
        HWND control=CreateWindowExW(ex,klass,title,WS_CHILD|WS_VISIBLE|style,p(x),p(y),p(w),p(h),popup,
                                     reinterpret_cast<HMENU>(INT_PTR(id)),instance,nullptr);
        if(control && font) SendMessageW(control,WM_SETFONT,(WPARAM)font,TRUE);
        if(control && id && !SetWindowSubclass(control,controlKeys,1,0)) {DestroyWindow(control);return (HWND)nullptr;}
        return control;
    };
    const auto heading=control(0,L"STATIC",tr(L"Ouzen Start",L"قائمة أوزن"),0,12,8,354,26,0);
    edit=control(WS_EX_CLIENTEDGE,L"EDIT",L"",WS_TABSTOP|ES_AUTOHSCROLL,12,39,352,34,Search);
    list=control(WS_EX_CLIENTEDGE,L"LISTBOX",L"",WS_TABSTOP|WS_VSCROLL|LBS_NOTIFY|LBS_NOINTEGRALHEIGHT,12,80,352,241,Apps);
    status=control(0,L"STATIC",L"",0,12,326,352,28,0);
    openButton=control(0,L"BUTTON",tr(L"Open app",L"افتح التطبيق"),WS_TABSTOP,12,358,122,34,Open);
    const auto restoreButton=control(0,L"BUTTON",tr(L"Restore Windows taskbar",L"استعد شريط ويندوز"),WS_TABSTOP,143,358,220,34,Restore);
    if(!heading||!edit||!list||!status||!openButton||!restoreButton){destroy();return false;}
    SendMessageW(edit,EM_SETLIMITTEXT,127,0);
    SendMessageW(edit,EM_SETCUEBANNER,TRUE,(LPARAM)tr(L"Search installed apps",L"ابحث في التطبيقات المثبتة"));
    return true;
}
inline bool show(bool animate=false) {
    if(!popup || !IsWindow(from))return false;
    if(IsWindowVisible(popup)){dismiss();return true;}
    // Re-enumerate on opening, not on the dock timer. Only installed app IDs are invoked.
    if(!collect())return false;
    SetWindowTextW(edit,L"");filter();
    RECT anchor{}, panel{};
    if(!GetWindowRect(from,&anchor)||!GetWindowRect(popup,&panel))return false;
    int width=panel.right-panel.left, height=panel.bottom-panel.top;
    MONITORINFO mon{sizeof(mon)};
    if(!GetMonitorInfoW(MonitorFromWindow(from,MONITOR_DEFAULTTONEAREST),&mon) ||
       mon.rcMonitor.right-mon.rcMonitor.left<width || anchor.top-mon.rcMonitor.top<height)return false;
    int x=ar?anchor.right-width:anchor.left;
    if(!SetWindowPos(popup,HWND_TOPMOST,x,anchor.top-height,width,height,SWP_NOACTIVATE))return false;
    // Native popup fade is brief and optional; all controls keep their actual
    // Win32 focus, keyboard and accessibility semantics.
    if(!animate||!AnimateWindow(popup,120,AW_BLEND|AW_ACTIVATE))ShowWindow(popup,SW_SHOW);
    SetForegroundWindow(popup);SetFocus(edit);
    return IsWindowVisible(popup) && GetForegroundWindow()==popup;
}
}
