#pragma once
#include "ControlStrip.hpp"
#include "../Ouzen.Desktop.Core/Common.hpp"
namespace ouzen::control_strip {
inline ComPtr<IAudioEndpointVolume> endpoint(){
    ComPtr<IMMDeviceEnumerator> e;ComPtr<IMMDevice> d;ComPtr<IAudioEndpointVolume> v;
    if(SUCCEEDED(CoCreateInstance(__uuidof(MMDeviceEnumerator),nullptr,CLSCTX_INPROC_SERVER,IID_PPV_ARGS(&e)))&&
       SUCCEEDED(e->GetDefaultAudioEndpoint(eRender,eMultimedia,&d)))
        d->Activate(__uuidof(IAudioEndpointVolume),CLSCTX_INPROC_SERVER,nullptr,(void**)v.GetAddressOf());
    return v;
}
inline Audio readAudio(){
    auto v=endpoint();float level=0;BOOL mute=FALSE;
    if(v&&SUCCEEDED(v->GetMasterVolumeLevelScalar(&level))&&std::isfinite(level)&&
       SUCCEEDED(v->GetMute(&mute)))return {true,std::clamp(int(std::lround(level*100)),0,100),mute!=FALSE};
    return {};
}
inline bool changeAudio(Action a){
    auto v=endpoint();if(!v)return false;
    if(a==Action::mute){BOOL mute=FALSE;return SUCCEEDED(v->GetMute(&mute))&&SUCCEEDED(v->SetMute(!mute,nullptr));}
    if(a!=Action::volumeDown&&a!=Action::volumeUp)return false;
    float f=0;return SUCCEEDED(v->GetMasterVolumeLevelScalar(&f))&&std::isfinite(f)&&
        SUCCEEDED(v->SetMasterVolumeLevelScalar(steppedVolume(f,a),nullptr));
}
inline bool invoke(Action a){
    switch(a){
      case Action::volumeDown:case Action::volumeUp:case Action::mute:return changeAudio(a);
      // The existing native engine cannot verify GSMTC transport capability.
      // Do not issue blind APPCOMMANDs or label a guessed media state.
      case Action::previous:case Action::playPause:case Action::next:case Action::volume:return false;
      case Action::settings:return (INT_PTR)ShellExecuteW(nullptr,L"open",L"ms-settings:",nullptr,nullptr,SW_SHOW)>32;
      case Action::explorer:return (INT_PTR)ShellExecuteW(nullptr,L"open",L"explorer.exe",nullptr,nullptr,SW_SHOW)>32;
      case Action::home:launchUI(L"--full home");return true;
      case Action::wallpapers:launchUI(L"--full walls");return true;
      case Action::widgets:launchUI(L"--full widgets");return true;
      case Action::files:launchUI(L"--full files");return true;
      case Action::monitor:launchUI(L"--full monitor");return true;
      case Action::themes:launchUI(L"--full themes");return true;
    }
    return false;
}
inline wstring caption(Action a,const Audio& audio,bool vertical){
    switch(a){
      case Action::volumeDown:return L"−";
      case Action::volume:return audio.available?to_wstring(audio.percent)+L"%":L"—";
      case Action::volumeUp:return L"+";
      case Action::mute:return audio.available?(audio.muted?tr(L"Unmute",L"إلغاء الكتم"):tr(L"Mute",L"كتم")):L"—";
      case Action::previous:return L"\u23EE";
      case Action::playPause:return L"\u23EF";
      case Action::next:return L"\u23ED";
      case Action::settings:return vertical?L"\u2699":tr(L"Settings",L"الإعدادات");
      case Action::explorer:return vertical?L"\u25A3":tr(L"Explorer",L"المستكشف");
      case Action::home:return tr(L"Home",L"رئيسية");
      case Action::wallpapers:return tr(L"Walls",L"خلفيات");
      case Action::widgets:return tr(L"Widgets",L"ويدجت");
      case Action::files:return tr(L"Files",L"ملفات");
      case Action::monitor:return tr(L"Stats",L"موارد");
      case Action::themes:return tr(L"Themes",L"ثيمات");
    }
    return {};
}
inline int color(Action a){
    switch(a){
      case Action::home:return 0xA73C52;case Action::wallpapers:return 0x8453B8;
      case Action::widgets:return 0x3B64A4;case Action::files:return 0x17798C;
      case Action::monitor:return 0x277F71;case Action::themes:return 0x737C28;
      default:return 0x333A46;
    }
}
}
