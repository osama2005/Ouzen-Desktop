#pragma once
#include "../Ouzen.Desktop.Core/Common.hpp"
#include <knownfolders.h>

namespace ouzen::windowsPins {
struct Pin { wstring shortcut, label, matchExe; };
// Compatibility snapshot: Windows doesn't expose a universal taskbar pin enumeration API.
// Read only local .lnk entries in Explorer's per-user taskbar shortcut directory.
inline vector<Pin> read() {
    vector<Pin> pins;
    PWSTR roaming=nullptr;
    if(FAILED(SHGetKnownFolderPath(FOLDERID_RoamingAppData,KF_FLAG_DONT_VERIFY,nullptr,&roaming)))return pins;
    fs::path dir=fs::path(roaming)/L"Microsoft"/L"Internet Explorer"/L"Quick Launch"/L"User Pinned"/L"TaskBar";
    CoTaskMemFree(roaming);
    if(dir.native().size()<3 || dir.native()[1]!=L':' || dir.native()[2]!=L'\\' ||
       GetDriveTypeW(dir.root_path().c_str())!=DRIVE_FIXED)return pins;
    DWORD dirAttributes=GetFileAttributesW(dir.c_str());
    if(dirAttributes==INVALID_FILE_ATTRIBUTES || (dirAttributes&FILE_ATTRIBUTE_REPARSE_POINT))return pins;
    std::error_code error;
    fs::directory_iterator it(dir,fs::directory_options::skip_permission_denied,error),end;
    for(unsigned seen=0;!error&&it!=end&&seen<256&&pins.size()<80;++seen,it.increment(error)){
        const auto path=it->path();
        if(_wcsicmp(path.extension().c_str(),L".lnk"))continue;
        DWORD attrs=GetFileAttributesW(path.c_str());
        if(attrs==INVALID_FILE_ATTRIBUTES || (attrs&(FILE_ATTRIBUTE_DIRECTORY|FILE_ATTRIBUTE_REPARSE_POINT)))continue;
        ComPtr<IShellLinkW> link;
        ComPtr<IPersistFile> persist;
        if(FAILED(CoCreateInstance(CLSID_ShellLink,nullptr,CLSCTX_INPROC_SERVER,IID_PPV_ARGS(&link))) ||
           FAILED(link.As(&persist)) || FAILED(persist->Load(path.c_str(),STGM_READ)))continue;
        wchar_t exe[MAX_PATH]{}, args[2048]{};
        // Read the local shortcut metadata without calling Resolve or changing arguments.
        wstring match;
        if(SUCCEEDED(link->GetPath(exe,MAX_PATH,nullptr,SLGP_RAWPATH)) &&
           SUCCEEDED(link->GetArguments(args,2048)) && !*args &&
           wcslen(exe)>4 && exe[1]==L':' && exe[2]==L'\\' &&
           !_wcsicmp(fs::path(exe).extension().c_str(),L".exe"))match=exe;
        pins.push_back({path.wstring(),path.stem().wstring(),std::move(match)});
    }
    std::stable_sort(pins.begin(),pins.end(),[](const auto& a,const auto& b){return _wcsicmp(a.label.c_str(),b.label.c_str())<0;});
    return pins;
}
}
