#pragma once
#include "WidgetEditModel.hpp"
#include "WidgetPreset.hpp"
#include "NativeMotion.hpp"
#include "../Ouzen.Desktop.Dock/DesktopDockWindows.hpp"
#include <cwchar>
#include <cstdlib>

namespace ouzen::panels::quickedit {
// Modeless, host-owned editor. It never references a Panel (which can be
// rebuilt while this window is open). Save re-resolves the exact widget ID.
enum class Kind { text, number, check, choice, color, when };
struct Field {
    int page = 0;
    string key;
    wstring label;
    Kind kind = Kind::text;
    HWND control = nullptr, caption = nullptr;
    J shown;
    int lo = 0, hi = 0;
    vector<string> values;
};
inline wstring editText(HWND w) {
    int n = GetWindowTextLengthW(w);
    wstring s(size_t(n) + 1, 0);
    int read = GetWindowTextW(w, s.data(), n + 1);
    s.resize(std::max(0, read));
    return s;
}
inline wstring lines(wstring s) {
    wstring result;
    for (size_t i=0;i<s.size();++i) {
        if (s[i] == L'\r') { result += L'\n'; if(i+1<s.size() && s[i+1]==L'\n') ++i; }
        else result += s[i];
    }
    return result;
}
inline wstring editLines(const wstring& s) {
    wstring result;
    for (auto c : lines(s)) { if(c == L'\n') result += L'\r'; result += c; }
    return result;
}
inline wstring whenText(const J& widget) {
    auto raw = str(widget,"until");
    char* end = nullptr;
    auto seconds = std::strtoll(raw.c_str(),&end,10);
    SYSTEMTIME localTime{};
    bool ok = false;
    // Limit to Windows-convertible 1970-9999; no integer overflow.
    if (!raw.empty() && end && !*end && seconds>=0 && seconds<=253402300799LL) {
        ULARGE_INTEGER ticks{};
        ticks.QuadPart = uint64_t(seconds)*10000000ULL + 116444736000000000ULL;
        FILETIME time{ticks.LowPart,ticks.HighPart};
        SYSTEMTIME utc{};
        ok = FileTimeToSystemTime(&time,&utc) && SystemTimeToTzSpecificLocalTime(nullptr,&utc,&localTime);
    }
    if(!ok) GetLocalTime(&localTime);
    wchar_t out[32]{};
    std::swprintf(out,32,L"%04d-%02d-%02d %02d:%02d",int(localTime.wYear),int(localTime.wMonth),
                  int(localTime.wDay),int(localTime.wHour),int(localTime.wMinute));
    return out;
}
inline std::optional<string> parseWhen(const wstring& s) {
    if(s.size()!=16 || s[4]!=L'-'||s[7]!=L'-'||s[10]!=L' '||s[13]!=L':') return {};
    auto y=widget_edit::integer(std::wstring_view(s).substr(0,4),1970,9999);
    auto m=widget_edit::integer(std::wstring_view(s).substr(5,2),1,12);
    auto d=widget_edit::integer(std::wstring_view(s).substr(8,2),1,31);
    auto h=widget_edit::integer(std::wstring_view(s).substr(11,2),0,23);
    auto n=widget_edit::integer(std::wstring_view(s).substr(14,2),0,59);
    if(!y||!m||!d||!h||!n) return {};
    SYSTEMTIME localTime{},utc{},check{};
    localTime.wYear=WORD(*y); localTime.wMonth=WORD(*m); localTime.wDay=WORD(*d);
    localTime.wHour=WORD(*h); localTime.wMinute=WORD(*n);
    FILETIME ft{};
    if(!TzSpecificLocalTimeToSystemTime(nullptr,&localTime,&utc) ||
       !SystemTimeToFileTime(&utc,&ft) || !SystemTimeToTzSpecificLocalTime(nullptr,&utc,&check) ||
       check.wYear!=localTime.wYear || check.wMonth!=localTime.wMonth || check.wDay!=localTime.wDay ||
       check.wHour!=localTime.wHour || check.wMinute!=localTime.wMinute) return {};
    ULARGE_INTEGER ticks{}; ticks.LowPart=ft.dwLowDateTime;ticks.HighPart=ft.dwHighDateTime;
    if(ticks.QuadPart<116444736000000000ULL)return {};
    return to_string((ticks.QuadPart-116444736000000000ULL)/10000000ULL);
}
struct Editor {
    string id, type;
    J initial;
    bool rtl;
    HWND dialog = nullptr,priorDesktop=nullptr;
    bool isDock()const{return type=="dock";}
    void restoreDesktopFocus(){
        if(!isDock()||closing||!priorDesktop||GetForegroundWindow()!=dialog||!IsWindow(priorDesktop))return;
        auto root=GetAncestor(priorDesktop,GA_ROOT);if(!root)root=priorDesktop;
        if(root==desktop_dock::desktopHost()||root==GetShellWindow())SetForegroundWindow(priorDesktop);
    }
    vector<Field> fields;
    vector<std::pair<int,HWND>> extras;
    HWND tabs[3]{};
    HWND sizePresets[3]{};
    int page = 0;
    Field* field(const char* key){for(auto& f:fields)if(f.key==key)return &f;return nullptr;}
    std::optional<widget_preset::Result> preset(int slots){
        auto numberValue=[&](const char* key)->std::optional<int>{
            auto f=field(key);return f?widget_edit::integer(editText(f->control),f->lo,f->hi):std::nullopt;
        };
        auto width=numberValue("width"),height=numberValue("height"),x=numberValue("x"),y=numberValue("y"),gap=numberValue("gridGap");
        auto monitor=field("screen"),locked=field("locked"),automatic=field("autoGrid");
        if(!width||!height||!x||!y||!gap||!monitor||!locked||!automatic)return {};
        auto selection=SendMessageW(monitor->control,CB_GETCURSEL,0,0);
        if(selection<0||size_t(selection)>=monitor->values.size())return {};
        auto id=monitor->values[size_t(selection)];
        auto it=std::find_if(displays.begin(),displays.end(),[&](const auto& d){return id.empty()?d.primary:d.id==id;});
        if(it==displays.end()||it->dpi<48||it->dpi>768)return {};
        int workW=(it->work.right-it->work.left)*96/int(it->dpi),workH=(it->work.bottom-it->work.top)*96/int(it->dpi);
        return widget_preset::place(type,slots,*gap,workW,workH,*width,*height,*x,*y,
            SendMessageW(automatic->control,BM_GETCHECK,0,0)==BST_CHECKED,SendMessageW(locked->control,BM_GETCHECK,0,0)==BST_CHECKED);
    }
    void refreshSizePresets(){
        if(isDock())return;
        for(int i=0;i<3;++i)if(sizePresets[i])EnableWindow(sizePresets[i],bool(preset(i+1)));
    }
    void chooseSizePreset(int slots){
        if(isDock())return;
        auto fit=preset(slots);
        if(!fit)return;
        auto set=[&](const char* key,int value){if(auto f=field(key))SetWindowTextW(f->control,to_wstring(value).c_str());};
        set("width",fit->width);set("height",fit->height);set("x",fit->x);set("y",fit->y);
        refreshSizePresets();
    }
    Editor(const J& item):id(str(item,"id")),type(str(item,"type")),initial(item),rtl(ar){}
    const wchar_t* l(const wchar_t* en,const wchar_t* arab) const {return rtl?arab:en;}
    HWND control(const wchar_t* cls, const wstring& title, DWORD style, int x,int y,int w,int h,int controlId=0,DWORD ex=0) {
        RECT rect{LONG(x),LONG(y),LONG(x+w),LONG(y+h)};
        if(!MapDialogRect(dialog,&rect)) throw std::runtime_error("Widget editor layout");
        auto c=CreateWindowExW(ex,cls,title.c_str(),WS_CHILD|style,rect.left,rect.top,
            rect.right-rect.left,rect.bottom-rect.top,dialog,reinterpret_cast<HMENU>(INT_PTR(controlId)),instance,nullptr);
        if(!c) throw std::runtime_error("Widget editor control");
        SendMessageW(c,WM_SETFONT,SendMessageW(dialog,WM_GETFONT,0,0),TRUE);
        return c;
    }
    void label(int pg, const wstring& s,int x,int y,int w,int h){
        extras.push_back({pg,control(L"STATIC",s,SS_LEFT,x,y,w,h)});
    }
    Field& add(int pg, const char* key,const wstring& label,Kind kind,int col,int row,int tall=13) {
        const int x=14+col*171,y=52+row*20;
        Field f{pg,key,label,kind};
        int cid=1000+int(fields.size());
        if(kind==Kind::check){
            f.control=control(L"BUTTON",label,WS_TABSTOP|BS_AUTOCHECKBOX,x,y,164,15,cid);
        }else{
            f.caption=control(L"STATIC",label,SS_LEFT,x,y+1,76,14);
            if(kind==Kind::choice)
                f.control=control(L"COMBOBOX",L"",WS_TABSTOP|CBS_DROPDOWNLIST|WS_VSCROLL,x+77,y,86,105,cid);
            else
                f.control=control(L"EDIT",L"",WS_TABSTOP|WS_BORDER|ES_AUTOHSCROLL|
                    (tall>13?DWORD(ES_MULTILINE|ES_AUTOVSCROLL|ES_WANTRETURN|WS_VSCROLL):0),
                    x+77,y,86,tall,cid,WS_EX_CLIENTEDGE);
        }
        fields.push_back(std::move(f));
        return fields.back();
    }
    void check(int pg,const char* k,const wstring& label,int col,int row,bool fallback=false) {
        auto& f=add(pg,k,label,Kind::check,col,row);
        f.shown=flag(initial,k,fallback);
        SendMessageW(f.control,BM_SETCHECK,f.shown.get<bool>()?BST_CHECKED:BST_UNCHECKED,0);
    }
    void number(int pg,const char* k,const wstring& label,int col,int row,int d,int lo,int hi) {
        auto& f=add(pg,k,label,Kind::number,col,row);
        f.lo=lo;f.hi=hi;f.shown=num(initial,k,d,lo,hi);
        SendMessageW(f.control,EM_SETLIMITTEXT,12,0);
        auto s=to_wstring(f.shown.get<int>());SetWindowTextW(f.control,s.c_str());
    }
    void textField(int pg,const char* k,const wstring& label,int col,int row,const string& fallback="",Kind kind=Kind::text,int tall=13) {
        auto& f=add(pg,k,label,kind,col,row,tall);
        auto s=kind==Kind::when?whenText(initial):lines(wide(initial,k,fallback));
        f.shown=utf(s);
        SendMessageW(f.control,EM_SETLIMITTEXT,kind==Kind::color?7:tall>13?16000:2048,0);
        SetWindowTextW(f.control,(tall>13?editLines(s):s).c_str());
    }
    void choice(int pg,const char* key,const wstring& label,int col,int row,vector<string> values,
                const vector<wstring>& names,const string& fallback) {
        auto& f=add(pg,key,label,Kind::choice,col,row);
        f.values=std::move(values);
        int pick=0;
        const auto chosen=str(initial,key,fallback);
        for(size_t i=0;i<f.values.size();++i){
            if(f.values[i]==chosen)pick=int(i);
            SendMessageW(f.control,CB_ADDSTRING,0,reinterpret_cast<LPARAM>(names[i].c_str()));
        }
        SendMessageW(f.control,CB_SETCURSEL,pick,0);
        f.shown=f.values[pick];
    }
    void showPage(int n) {
        page=n;
        for(int i=0;i<3;++i) if(tabs[i]) SendMessageW(tabs[i],BM_SETCHECK,i==n?BST_CHECKED:BST_UNCHECKED,0);
        for(auto& f:fields){ShowWindow(f.control,f.page==n?SW_SHOWNA:SW_HIDE);if(f.caption)ShowWindow(f.caption,f.page==n?SW_SHOWNA:SW_HIDE);}
        for(auto [p,h]:extras)ShowWindow(h,p==n?SW_SHOWNA:SW_HIDE);
    }
    void initDock(){
        const bool replacement=desktop_dock::replacementRequested(initial);
        SetWindowTextW(dialog,(wstring(l(L"Customize dock: ",L"تخصيص شريط أوزن: "))+wide(initial,"name","Dock")).c_str());
        control(L"STATIC",l(L"Only your Ouzen dock changes. Windows shortcuts and applications stay untouched.",L"يتغيّر شريط أوزن فقط؛ تبقى اختصارات ويندوز والتطبيقات كما هي."),WS_VISIBLE|SS_LEFT,14,10,326,14);
        const wchar_t* names[]={l(L"Appearance",L"المظهر"),l(L"Size and position",L"الحجم والموقع"),l(L"Behavior and clock",L"السلوك والساعة")};
        for(int i=0;i<3;++i)tabs[i]=control(L"BUTTON",names[i],WS_VISIBLE|WS_TABSTOP|BS_AUTORADIOBUTTON|BS_PUSHLIKE|(i==0?WS_GROUP:0),14+i*111,27,105,19,100+i);
        if(!replacement){
            choice(0,"style",l(L"Style",L"النمط"),0,0,{"modern","macOS","minimal","floating","transparent","glass","compact","rounded","classic","borderless","keycaps","ember","prism"},
                {l(L"Modern",L"حديث"),l(L"Mac",L"ماك"),l(L"Minimal",L"بسيط"),l(L"Floating",L"عائم"),l(L"Transparent",L"شفاف"),l(L"Glass",L"زجاجي"),l(L"Compact",L"مدمج"),l(L"Rounded",L"مستدير"),l(L"Classic",L"تقليدي"),l(L"Borderless",L"بلا حدود"),l(L"Charcoal keys",L"مفاتيح فحمية"),l(L"Orange ember",L"جمر برتقالي"),l(L"Prism glass",L"زجاج طيفي")},"modern");
            number(0,"opacity",l(L"Opacity %",L"نسبة الظهور"),0,1,98,12,100);
            number(0,"radius",l(L"Corners",L"الزوايا"),0,2,14,0,90);
            check(0,"capsule",l(L"Capsule shape",L"شكل الكبسولة"),0,3);
            check(0,"border",l(L"Border",L"الحدود"),0,4);
            check(0,"shadow",l(L"Shadow",L"الظل"),0,5);
            textField(0,"bg",l(L"Background color",L"لون الخلفية"),1,0,"",Kind::color);
            textField(0,"fg",l(L"Text color",L"لون النص"),1,1,"",Kind::color);
            label(0,l(L"Colors: #RRGGBB or blank for the default.",L"الألوان: ‎#RRGGBB‎ أو فارغ للقيمة الافتراضية."),14,206,333,28);
            choice(1,"side",l(L"Position",L"الموقع"),1,0,{"bottom","top","left","right"},
                {l(L"Bottom",L"أسفل"),l(L"Top",L"أعلى"),l(L"Left",L"يسار"),l(L"Right",L"يمين")},"bottom");
            number(1,"edge",l(L"Distance from edge",L"المسافة من الحافة"),1,1,10,0,300);
        }else label(0,l(L"Replacement stays opaque and at the Windows taskbar edge. Switch to desktop-only to restore Windows and edit floating styling.",L"يبقى وضع الاستبدال مصمتاً وعلى حافة شريط ويندوز. اختر سطح المكتب فقط لاستعادته وتعديل شكل الشريط العائم."),14,65,333,65);
        number(1,"icon",l(L"Icon size",L"حجم الأيقونات"),0,0,38,16,128);
        number(1,"spacing",l(L"Icon spacing",L"تباعد الأيقونات"),0,1,14,4,48);
        choice(1,"labelMode",l(L"App names",L"أسماء التطبيقات"),0,2,{"always","hover","hidden"},
            {l(L"Always",L"دائماً"),l(L"On hover",L"عند المرور"),l(L"Hidden",L"مخفي")},flag(initial,"labels")?"always":"hidden");
        check(1,"zoom",l(L"Magnify on hover",L"تكبير عند المرور"),0,3,true);
        check(2,"desktopOnly",l(L"Desktop only",L"سطح المكتب فقط"),0,0,true);
        if(!replacement)check(2,"autohide",l(L"Auto-hide",L"إخفاء تلقائي"),0,1);
        check(2,"running",l(L"Running apps",L"التطبيقات المفتوحة"),0,2,replacement);
        check(2,"groupRunning",l(L"Group app windows",L"تجميع نوافذ التطبيق"),0,3,true);
        check(2,"indicator",l(L"Running indicator",L"مؤشر التطبيقات"),0,4,true);
        if(!replacement)check(2,"showClock",l(L"Show dock clock",L"إظهار ساعة الشريط"),1,0);
        check(2,"clock12",l(L"12-hour clock",L"الساعة بنظام ١٢ ساعة"),1,1);
        check(1,"reorderDrag",l(L"Drag to reorder favorites",L"اسحب لترتيب المفضلة"),0,4,true);
        check(1,"separateRunning",l(L"Separate running apps",L"فصل التطبيقات المفتوحة"),0,5,true);
        check(2,"windowPreview",l(L"Open windows preview",L"معاينة النوافذ المفتوحة"),1,2,false);
        check(2,"thumbnailPreview",l(L"Allow safe live thumbnail",L"السماح بمعاينة آمنة مباشرة"),1,3,false);
        if(!replacement)check(2,"quickSearch",l(L"Show search button",L"إظهار زر البحث"),1,4,false);
        check(2,"showProgress",l(L"Opt-in download progress",L"تقدّم تنزيل مُبلّغ عنه"),1,5,false);
        if(!replacement)choice(0,"controlStrip",l(L"Control strip",L"شريط التحكم"),1,2,
            {"off","system","media","colorful"},{l(L"None",L"بلا شريط"),l(L"System",L"النظام"),l(L"Media",L"الوسائط"),l(L"Colorful",L"ملوّن")},"off");
        label(2,l(L"Desktop-only keeps the normal Windows taskbar and never overlays apps. Drag normal local app shortcuts here to pin.",L"سطح المكتب فقط يُبقي شريط ويندوز ويمنع الظهور فوق التطبيقات. اسحب الاختصارات المحلية للتثبيت."),14,192,333,42);
        control(L"BUTTON",l(L"Apply",L"تطبيق"),WS_VISIBLE|WS_TABSTOP|BS_DEFPUSHBUTTON,178,243,78,20,IDOK);
        control(L"BUTTON",l(L"Cancel",L"إلغاء"),WS_VISIBLE|WS_TABSTOP|BS_PUSHBUTTON,265,243,78,20,IDCANCEL);
        showPage(0);
    }
    void init() {
        if(isDock()){initDock();return;}
        // Localized, conventional native controls, two airy columns and three
        // short task-focused pages. Current edits stay when switching pages.
        auto title=wstring(l(L"Customize: ",L"تخصيص: "))+wide(initial,"name",type);
        SetWindowTextW(dialog,title.c_str());
        control(L"STATIC",l(L"Choose colors or opacity here; size is in the next tab. Apply changes only this widget.",L"اختر الألوان أو الشفافية هنا؛ الحجم في التبويب التالي. يغيّر التطبيق هذا الويدجت فقط."),
                WS_VISIBLE|SS_LEFT,14,8,333,17);
        const wchar_t* tabNames[]={l(L"Appearance",L"المظهر"),l(L"Size and position",L"الحجم والموقع"),l(L"Content",L"المحتوى")};
        for(int i=0;i<3;++i)tabs[i]=control(L"BUTTON",tabNames[i],WS_VISIBLE|WS_TABSTOP|BS_AUTORADIOBUTTON|BS_PUSHLIKE|(i==0?WS_GROUP:0),14+i*111,27,105,19,100+i);
        choice(0,"widgetTheme",l(L"Colors",L"الألوان"),0,0,{"light","dark","system"},
               {l(L"Light",L"فاتح"),l(L"Dark",L"داكن"),l(L"Follow Windows",L"حسب ويندوز")},flag(initial,"night",true)?"dark":"light");
        choice(0,"style",l(L"Style",L"النمط"),0,2,{"minimal","classic","modern","transparent","glass","compact","outline","solid"},
               {l(L"Minimal",L"بسيط"),l(L"Classic",L"تقليدي"),l(L"Modern",L"عصري"),l(L"Transparent",L"شفاف"),l(L"Glass",L"زجاجي"),l(L"Compact",L"مدمج"),l(L"Outline",L"إطار"),l(L"Solid",L"مصمت")},"modern");
        if(!liveFace(type))
            choice(0,"face",l(L"Design",L"التصميم"),0,3,{"studio","dots"},{l(L"Studio",L"ناعم"),l(L"Dots",L"منقّط")},"studio");
        number(0,"opacity",l(L"Opacity %",L"الشفافية ٪"),0,1,98,12,100);
        number(0,"radius",l(L"Corners (px)",L"الزوايا (بكسل)"),0,4,14,0,90);
        check(0,"island",l(L"Island shape",L"شكل الجزيرة"),0,5);
        check(0,"border",l(L"Border",L"إطار"),0,6);
        check(0,"shadow",l(L"Shadow",L"ظل"),0,7);
        textField(0,"name",l(L"Name",L"الاسم"),1,2,type);
        textField(0,"bg",l(L"Background color",L"لون الخلفية"),1,0,"",Kind::color);
        textField(0,"fg",l(L"Text color",L"لون النص"),1,1,"",Kind::color);
        if(!liveFace(type)||arabic_faces::kind(type)!=arabic_faces::Kind::none||collection_faces::kind(type)!=collection_faces::Kind::none){
            if(!liveFace(type))check(0,"title",l(L"Show title",L"عرض العنوان"),1,3,true);
            textField(0,"accent",l(L"Accent color",L"لون التمييز"),1,4,"",Kind::color);
            if(arabic_faces::kind(type)!=arabic_faces::Kind::none){
                vector<string> families{"Harmattan","Segoe UI"};vector<wstring> names{L"Harmattan",L"Segoe UI"};
                ComPtr<IDWriteFactory> factory;ComPtr<IDWriteFontCollection> system;
                if(SUCCEEDED(DWriteCreateFactory(DWRITE_FACTORY_TYPE_SHARED,__uuidof(IDWriteFactory),reinterpret_cast<IUnknown**>(factory.GetAddressOf())))&&SUCCEEDED(factory->GetSystemFontCollection(&system))){
                    for(auto name:{"Noto Naskh Arabic","Aref Ruqaa","Ruqaa","Diwan Thuluth","Thuluth"}){
                        J data={{"font",name}};const auto family=wide(data,"font");UINT32 idx=0;BOOL exists=FALSE;
                        if(SUCCEEDED(system->FindFamilyName(family.c_str(),&idx,&exists))&&exists){families.emplace_back(name);names.push_back(family);}
                    }
                }
                const auto existing=str(initial,"font","Harmattan");
                if(std::find(families.begin(),families.end(),existing)==families.end()){
                    families.push_back(existing);names.push_back(wide(initial,"font","Harmattan")+l(L" (saved)",L" (محفوظ)"));
                }
                choice(0,"font",l(L"Arabic widget font",L"خط الويدجت العربي"),1,5,std::move(families),names,"Harmattan");
            }else textField(0,"font",l(L"Font",L"الخط"),1,5,"Harmattan");
            number(0,"size",l(L"Text size",L"حجم الخط"),1,6,20,9,136);
        }
        if(native_motion::widgetButtons(type))choice(0,"controlStyle",l(L"Button shape",L"شكل الأزرار"),1,7,{"original","round","soft","outline"},{l(L"Original",L"أصلي"),l(L"Rounded",L"دائري"),l(L"Soft",L"ناعم"),l(L"Outline",L"إطار")},"original");
        label(0,l(L"Colors: #RRGGBB or blank for the theme. Choosing a different theme resets the old custom colors.",L"الألوان: ‎#RRGGBB‎ أو فارغ للثيم. اختيار ثيم مختلف يعيد الألوان المخصّصة السابقة."),14,215,333,24);
        number(1,"width",l(L"Width (px)",L"العرض (بكسل)"),0,0,260,96,1600);
        number(1,"height",l(L"Height (px)",L"الارتفاع (بكسل)"),0,1,120,52,1600);
        number(1,"x",l(L"Horizontal (X)",L"الموقع الأفقي X"),0,2,32,-8192,32768);
        number(1,"y",l(L"Vertical (Y)",L"الموقع الرأسي Y"),0,3,40,-8192,32768);
        check(1,"locked",l(L"Lock position",L"تثبيت الموقع"),0,4);
        check(1,"snap",l(L"Snap to grid",L"محاذاة للشبكة"),0,5,true);
        check(1,"smartSnap",l(L"Smart alignment guides",L"أدلة المحاذاة الذكية"),0,6,true);
        check(1,"autoGrid",l(L"Automatic desktop grid",L"ترتيب تلقائي ضمن شبكة سطح المكتب"),1,0);
        number(1,"gridGap",l(L"Grid spacing (px)",L"تباعد الشبكة (بكسل)"),1,1,12,0,64);
        check(1,"gridMotion",l(L"Animate arrival",L"حركة الظهور"),1,2,true);
        if(!liveFace(type)) {
            number(1,"pad",l(L"Inner spacing",L"هوامش داخلية"),1,3,12,0,50);
            number(1,"refresh",l(L"Refresh (seconds)",L"التحديث (ثوانٍ)"),1,4,1,1,3600);
        }
        // The monitor choice is based on actual detected IDs; retain a
        // disconnected monitor ID by showing it as a separate saved choice.
        vector<string> ids{""};vector<wstring> displaysList{l(L"Primary display",L"الشاشة الرئيسية")};
        for(size_t i=0;i<displays.size();++i) if(!displays[i].id.empty()){
            if(std::find(ids.begin(),ids.end(),displays[i].id)!=ids.end())continue;
            ids.push_back(displays[i].id);displaysList.push_back(wstring(l(L"Display ",L"الشاشة "))+to_wstring(i+1));
        }
        auto oldDisplay=str(initial,"screen");
        if(std::find(ids.begin(),ids.end(),oldDisplay)==ids.end()){ids.push_back(oldDisplay);displaysList.push_back(l(L"Saved display (offline)",L"الشاشة المحفوظة (غير متصلة)"));}
        choice(1,"screen",l(L"Display",L"الشاشة"),1,5,std::move(ids),displaysList,"");
        choice(1,"menuStyle",l(L"Right-click menu",L"قائمة الزر الأيمن"),1,6,{"full","compact","grouped"},{l(L"Full",L"كاملة"),l(L"Compact",L"مختصرة"),l(L"Grouped",L"مقسمة")},"full");
        const bool square=widget_preset::square(type);
        const wchar_t* sizeLabels[]={square?l(L"Small 1×1",L"صغير ١×١"):l(L"Small",L"صغير"),
            square?l(L"Medium 2×2",L"متوسط ٢×٢"):l(L"Medium",L"متوسط"),square?l(L"Large 3×3",L"كبير ٣×٣"):l(L"Large",L"كبير")};
        for(int i=0;i<3;++i){
            sizePresets[i]=control(L"BUTTON",sizeLabels[i],WS_TABSTOP|BS_PUSHBUTTON,14+i*111,192,105,19,210+i);
            extras.push_back({1,sizePresets[i]});
        }
        label(1,l(L"Sizes preserve shape; unreadable or off-screen sizes are disabled. Manual X/Y and Alt-drag remain available.",L"تحافظ الأحجام على الشكل وتُعطل الأحجام غير المقروءة أو الخارجة عن الشاشة. الموقع اليدوي والسحب مع Alt متاحان."),14,214,333,23);
        refreshSizePresets();
        bool specific=false;
        if(auto kind=arabic_faces::kind(type);kind!=arabic_faces::Kind::none){
            specific=true;
            check(2,"arabicDigits",l(L"Arabic-Indic numerals",L"أرقام عربية ١٢٣"),0,0,true);
            if(arabic_faces::clock(kind)){
                check(2,"clock12",l(L"12-hour time",L"نظام ١٢ ساعة"),0,1);
                check(2,"seconds",l(L"Show seconds",L"عرض الثواني"),0,2);
            }
            if(kind==arabic_faces::Kind::prayer)label(2,l(L"Configure city, location and calculation in the main widgets editor.",L"اضبط المدينة والإحداثيات وطريقة الحساب في محرر الويدجت الرئيسي."),14,90,333,42);
            if(kind==arabic_faces::Kind::dualDate)label(2,l(L"Civil Hijri calculation; local observation may differ.",L"الهجري حسابي وقد يختلف عن الرؤية المحلية."),14,90,333,25);
        }
        if(collection_faces::clock(collection_faces::kind(type))){check(2,"clock12",l(L"12-hour time",L"نظام ١٢ ساعة"),0,0);specific=true;}
        if(contains({"notes","todo","text","agenda","meeting"},type)){
            auto& f=textFieldForContent();(void)f;specific=true;
        }
        if(contains({"pomodoro","focus","glassfocus"},type)||collection_faces::timer(collection_faces::kind(type))){number(2,"minutes",l(L"Minutes",L"الدقائق"),0,0,collection_faces::kind(type)==collection_faces::Kind::none?25:collection_faces::defaultMinutes(collection_faces::kind(type)),1,180);specific=true;}
        if(type=="steps"){number(2,"count",l(L"Steps",L"الخطوات"),0,0,0,0,999999);number(2,"goal",l(L"Goal",L"الهدف"),0,1,10000,1,999999);specific=true;}
        if(type=="water"||type=="ref_water_color"){number(2,"amount",l(L"Water (ml)",L"الماء (مل)"),0,0,0,0,20000);number(2,"goal",l(L"Goal (ml)",L"الهدف (مل)"),0,1,2000,250,20000);specific=true;}
        if(type=="world"){number(2,"offset",l(L"UTC offset (minutes)",L"فرق UTC بالدقائق"),0,0,0,-720,840);specific=true;}
        if(type=="world"||type=="clock"){check(2,"seconds",l(L"Show seconds",L"عرض الثواني"),1,0,true);specific=true;}
        if(type=="countdown"||type=="meeting"){
            textField(2,"until",l(L"Target date/time",L"وقت وتاريخ الموعد"),0,type=="meeting"?5:0,"",Kind::when);
            label(2,l(L"Local time: YYYY-MM-DD HH:MM (24-hour)",L"الوقت المحلي بنظام 24 ساعة: YYYY-MM-DD HH:MM"),14,type=="meeting"?176:75,333,22);
            specific=true;
        }
        if(!specific)label(2,l(L"This widget has no editable content here. Its live data and existing gestures still work.",L"لا يوجد محتوى قابل للتحرير هنا. تبقى البيانات الحية والإيماءات الحالية كما هي."),14,54,333,38);
        if(type=="weather"||type=="forecast"||collection_faces::weather(collection_faces::kind(type))){
            label(2,l(L"Refresh the weather from the main app to explicitly fetch new data.",L"حدّث الطقس من البرنامج الرئيسي لجلب بيانات جديدة بطلبك."),14,97,333,29);specific=true;
        }
        control(L"BUTTON",l(L"Apply",L"تطبيق"),WS_VISIBLE|WS_TABSTOP|BS_DEFPUSHBUTTON,178,243,78,20,IDOK);
        control(L"BUTTON",l(L"Cancel",L"إلغاء"),WS_VISIBLE|WS_TABSTOP|BS_PUSHBUTTON,265,243,78,20,IDCANCEL);
        showPage(0);
    }
    Field& textFieldForContent(){
        Field f{2,"text",l(L"Content (one task per line)",L"المحتوى (كل مهمة في سطر)"),Kind::text};
        f.caption=control(L"STATIC",f.label,SS_LEFT,14,53,333,14);
        f.control=control(L"EDIT",L"",WS_TABSTOP|WS_BORDER|ES_MULTILINE|ES_WANTRETURN|ES_AUTOVSCROLL|WS_VSCROLL,
            14,69,329,66,1000+int(fields.size()),WS_EX_CLIENTEDGE);
        auto s=lines(wide(initial,"text")); f.shown=utf(s);
        SendMessageW(f.control,EM_SETLIMITTEXT,16000,0);SetWindowTextW(f.control,editLines(s).c_str());
        fields.push_back(std::move(f));return fields.back();
    }
    bool apply() {
        J changes=J::object();
        for(auto& f:fields){
            J value;
            bool ok=true;
            switch(f.kind) {
                case Kind::choice:{
                    auto n=SendMessageW(f.control,CB_GETCURSEL,0,0);
                    if(n<0 || size_t(n)>=f.values.size())ok=false;
                    else value=f.values[size_t(n)];
                    break;
                }
                case Kind::check: value=SendMessageW(f.control,BM_GETCHECK,0,0)==BST_CHECKED;break;
                case Kind::number:{
                    auto n=widget_edit::integer(editText(f.control),f.lo,f.hi);
                    ok=bool(n);if(n)value=*n;break;
                }
                default:value=utf(lines(editText(f.control)));break;
            }
            if(ok && value==f.shown) continue;
            if(ok && f.kind==Kind::color)ok=widget_edit::color(value.get<string>());
            if(ok && f.kind==Kind::when){
                auto when=parseWhen(editText(f.control));ok=bool(when);if(when)value=*when;
            }
            if(!ok){
                showPage(f.page);SetFocus(f.control);
                auto message=wstring(l(L"Check the value for: ",L"تحقّق من قيمة: "))+f.label;
                MessageBoxW(dialog,message.c_str(),l(L"Widget settings",L"إعدادات الويدجت"),MB_OK|MB_ICONWARNING);
                return false;
            }
            changes[f.key]=std::move(value);
        }
        if(changes.empty())return true;
        if(isDock()){
            auto match=desktop_dock::find(state,id);
            if(!match||safe||closing||!flag(state["docks"][*match],"enabled",true)){
                MessageBoxW(dialog,l(L"This dock is no longer editable.",L"هذا الشريط لم يعد قابلاً للتعديل."),L"Ouzen Desktop",MB_OK|MB_ICONWARNING);return false;
            }
            const J old=state["docks"][*match];
            if(!desktop_dock::merge(state,id,changes))return false;
            try{saveState();}catch(...){state["docks"][*match]=old;throw;}
            requestRefresh();return true;
        }
        const auto match=widget_edit::find(state,id,type);
        if(!match || safe || closing || !flag(state["widgets"][*match],"enabled",true)){
            MessageBoxW(dialog,l(L"This widget is no longer editable. Close this editor and select it again.",L"هذا الويدجت لم يعد قابلاً للتعديل. أغلق هذه النافذة واختره مجدداً."),l(L"Widget settings",L"إعدادات الويدجت"),MB_OK|MB_ICONWARNING);
            return false;
        }
        const J old=state["widgets"][*match];
        if(!widget_edit::merge(state,id,type,changes,initial))return false;
        try{ saveState(); }
        catch(...){state["widgets"][*match]=old;throw;}
        requestRefresh();
        return true;
    }
};
inline std::unique_ptr<Editor> active;
inline INT_PTR CALLBACK proc(HWND hwnd,UINT msg,WPARAM wp,LPARAM lp){
    auto* e=reinterpret_cast<Editor*>(GetWindowLongPtrW(hwnd,DWLP_USER));
    if(msg==WM_INITDIALOG){
        e=reinterpret_cast<Editor*>(lp);
        if(!e)return FALSE;
        e->dialog=hwnd;
        SetWindowLongPtrW(hwnd,DWLP_USER,reinterpret_cast<LONG_PTR>(e));
    }
    if(!e)return FALSE;
    try {
        if(msg==WM_INITDIALOG){e->init();return TRUE;}
        if(msg==WM_COMMAND&&(HIWORD(wp)==EN_CHANGE||HIWORD(wp)==CBN_SELCHANGE))e->refreshSizePresets();
        if(msg==WM_COMMAND && HIWORD(wp)==BN_CLICKED){
            const int id=LOWORD(wp);
            if(id>=100&&id<=102){e->showPage(id-100);return TRUE;}
            if(id>=210&&id<=212&&!e->isDock()){e->chooseSizePreset(id-209);return TRUE;}
            e->refreshSizePresets();
            if(id==IDCANCEL){e->restoreDesktopFocus();DestroyWindow(hwnd);return TRUE;}
            if(id==IDOK){if(e->apply()){e->restoreDesktopFocus();DestroyWindow(hwnd);}return TRUE;}
        }
        if(msg==WM_CLOSE){e->restoreDesktopFocus();DestroyWindow(hwnd);return TRUE;}
        if(msg==WM_NCDESTROY){e->dialog=nullptr;SetWindowLongPtrW(hwnd,DWLP_USER,0);return FALSE;}
    }catch(const std::exception& ex){
        logError(string("Widget editor: ")+ex.what());
        MessageBoxW(hwnd,e->l(L"Couldn't apply widget settings. The last saved values are preserved.",L"تعذّر تطبيق الإعدادات. القيم المحفوظة سابقاً محفوظة."),L"Ouzen Desktop",MB_OK|MB_ICONWARNING);
        if(msg==WM_INITDIALOG)DestroyWindow(hwnd);
        return TRUE;
    }
    return FALSE;
}
inline void close(){
    if(active && active->dialog && IsWindow(active->dialog))DestroyWindow(active->dialog);
    active.reset();
}
inline bool dispatch(MSG& msg){
    return active && active->dialog && IsWindow(active->dialog) && IsDialogMessageW(active->dialog,&msg);
}
inline void open(const J& widget,HWND sourceWindow){
    const bool dock=str(widget,"type")=="dock";
    const auto match=dock?desktop_dock::find(state,str(widget,"id")):widget_edit::find(state,str(widget,"id"),str(widget,"type"));
    if(safe||closing||!match)return;
    if(active && active->dialog && IsWindow(active->dialog)){
        if(active->id!=str(widget,"id"))
            MessageBoxW(active->dialog,active->l(L"Finish or cancel the current widget edit first.",L"أكمل تعديل الويدجت الحالي أو ألغِه أولاً."),L"Ouzen Desktop",MB_OK|MB_ICONINFORMATION);
        SetForegroundWindow(active->dialog);return;
    }
    close();
    active=std::make_unique<Editor>(state[dock?"docks":"widgets"][*match]);
    if(dock&&desktop_dock::visibleOnDesktop())active->priorDesktop=GetForegroundWindow();
    // A standard zero-control dialog template; controls are created in
    // WM_INITDIALOG and scale using MapDialogRect and Segoe UI.
    vector<WORD> tmpl;
    auto word=[&](WORD v){tmpl.push_back(v);};
    auto dword=[&](DWORD v){word(LOWORD(v));word(HIWORD(v));};
    dword(WS_POPUP|WS_CAPTION|WS_SYSMENU|DS_SETFONT|DS_MODALFRAME);
    dword(WS_EX_TOOLWINDOW|(active->rtl?WS_EX_LAYOUTRTL|WS_EX_RTLREADING:0));
    word(0);word(0);word(0);word(358);word(274);
    word(0);word(0);
    for(auto c:wstring(dock?L"Ouzen Dock":L"Ouzen Widget"))word(WORD(c));word(0);
    word(9);for(auto c:wstring(L"Segoe UI"))word(WORD(c));word(0);
    HWND hwnd=CreateDialogIndirectParamW(instance,reinterpret_cast<LPCDLGTEMPLATEW>(tmpl.data()),host,proc,reinterpret_cast<LPARAM>(active.get()));
    if(!hwnd||!IsWindow(hwnd)){close();return;}
    RECT w{};GetWindowRect(hwnd,&w);
    MONITORINFO mi{sizeof(mi)};
    if(GetMonitorInfoW(MonitorFromWindow(sourceWindow,MONITOR_DEFAULTTONEAREST),&mi)){
        RECT a=mi.rcWork;
        SetWindowPos(hwnd,HWND_TOP,a.left+std::max(0L,(a.right-a.left-(w.right-w.left))/2),
                     a.top+std::max(0L,(a.bottom-a.top-(w.bottom-w.top))/2),0,0,SWP_NOSIZE|SWP_NOACTIVATE);
    }
    BOOL osMotion=TRUE;SystemParametersInfoW(SPI_GETCLIENTAREAANIMATION,0,&osMotion,0);
    bool animate=native_motion::allowed(flag(state,"reduceMotion"),policy.low,ctx.battery,ctx.full,ctx.locked,ctx.game,num(stats,"cpu",0)>=85,osMotion!=FALSE);
    if(!animate||!AnimateWindow(hwnd,120,AW_BLEND))ShowWindow(hwnd,SW_SHOW);
    SetForegroundWindow(hwnd);
}
} // namespace ouzen::panels::quickedit
