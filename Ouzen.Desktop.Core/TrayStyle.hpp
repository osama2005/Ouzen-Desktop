#pragma once
namespace ouzen::trayStyle {
// Keep native popup menus for keyboard navigation, focus and submenu handling.
struct Entry { std::wstring label; wchar_t glyph; bool separator; };
inline std::vector<Entry> entries;
inline int dpi=96;
inline int px(int n) { return MulDiv(n,dpi,96); }
inline bool light=false;
inline void decorate(HMENU m,bool nested=false) {
    static constexpr wchar_t icons[]={0,0xE7F4,0xEB9F,0xE893,0xE769,0xECA5,0xE7F4,0xE890,0xE895,0xEA18,0xE713,0xE8BB};
    for(int i=0;i<GetMenuItemCount(m);++i) {
        MENUITEMINFOW info{sizeof(info)};
        info.fMask=MIIM_FTYPE|MIIM_ID|MIIM_SUBMENU;
        if(!GetMenuItemInfoW(m,i,TRUE,&info)) continue;
        wchar_t label[300]{};
        GetMenuStringW(m,i,label,299,MF_BYPOSITION);
        wchar_t glyph=info.hSubMenu?0xE945:(nested?0xE77B:(info.wID<12?icons[info.wID]:0));
        entries.push_back({label,glyph,bool(info.fType&MFT_SEPARATOR)});
        info.fMask=MIIM_FTYPE|MIIM_DATA;
        info.fType=MFT_OWNERDRAW;
        info.dwItemData=entries.size();
        SetMenuItemInfoW(m,i,TRUE,&info);
    }
}
inline void prepare(HMENU main,HMENU profiles,HWND w,bool useLight) {
    HIGHCONTRASTW hc{sizeof(hc)};
    if (SystemParametersInfoW(SPI_GETHIGHCONTRAST,sizeof(hc),&hc,0) && (hc.dwFlags&HCF_HIGHCONTRASTON)) return;
    dpi=GetDpiForWindow(w);
    if(dpi<96) dpi=96;
    light=useLight;
    entries.clear();
    decorate(main);
    decorate(profiles,true);
}
inline bool measure(MEASUREITEMSTRUCT* d) {
    if(!d || d->CtlType!=ODT_MENU || !d->itemData || d->itemData>entries.size()) return false;
    d->itemHeight=px(entries[d->itemData-1].separator?9:33);
    d->itemWidth=px(254);
    return true;
}
inline bool paint(DRAWITEMSTRUCT* d) {
    if(!d || d->CtlType!=ODT_MENU || !d->itemData || d->itemData>entries.size()) return false;
    auto& entry=entries[d->itemData-1];
    HDC dc=d->hDC;
    auto r=d->rcItem;
    int before=SaveDC(dc);
    SetBkMode(dc,TRANSPARENT);
    auto box=[&](COLORREF c,RECT rect){auto brush=CreateSolidBrush(c);FillRect(dc,&rect,brush);DeleteObject(brush);};
    box((d->itemState&ODS_SELECTED)&&!entry.separator?(light?RGB(206,226,253):RGB(36,65,112)):
         (light?RGB(245,247,250):RGB(23,30,43)),r);
    if(entry.separator) {
        r.left+=px(10); r.right-=px(10);r.top+=px(4);r.bottom=r.top+1;
        box(light?RGB(206,213,226):RGB(51,63,86),r);
    } else {
        auto write=[&](const wchar_t *text,RECT rect,bool icon) {
            auto f=CreateFontW(-px(icon?15:14),0,0,0,d->itemID==1?FW_SEMIBOLD:FW_NORMAL,FALSE,FALSE,FALSE,
                DEFAULT_CHARSET,OUT_DEFAULT_PRECIS,CLIP_DEFAULT_PRECIS,CLEARTYPE_QUALITY,DEFAULT_PITCH,
                icon?L"Segoe MDL2 Assets":L"Segoe UI");
            auto old=SelectObject(dc,f);
            SetTextColor(dc,(d->itemState&ODS_CHECKED)&&icon?RGB(51,141,255):
                (light?RGB(27,38,56):RGB(239,244,255)));
            DrawTextW(dc,text,-1,&rect,DT_VCENTER|DT_SINGLELINE|DT_END_ELLIPSIS|DT_NOPREFIX|(icon?DT_CENTER:DT_LEFT));
            SelectObject(dc,old);
            DeleteObject(f);
        };
        RECT ir=r;ir.left+=px(6);ir.right=ir.left+px(27);
        wchar_t icon[]={static_cast<wchar_t>((d->itemState&ODS_CHECKED)?0xE73E:entry.glyph),0};
        write(icon,ir,true);
        r.left+=px(42);r.right-=px(24);
        write(entry.label.c_str(),r,false);
    }
    RestoreDC(dc,before);
    return true;
}
}
