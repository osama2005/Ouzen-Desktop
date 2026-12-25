#pragma once
#include <algorithm>
#include <array>
#include <string_view>
#include <vector>
namespace ouzen::control_strip {
enum class Mode { off, system, media, colorful };
enum class Action { volumeDown, volume, volumeUp, mute, settings, explorer, previous, playPause, next, home, wallpapers, widgets, files, monitor, themes };
constexpr Mode mode(std::string_view value) {
    if(value=="system")return Mode::system;
    if(value=="media")return Mode::media;
    if(value=="colorful")return Mode::colorful;
    return Mode::off;
}
constexpr bool valid(std::string_view value){return value=="off"||mode(value)!=Mode::off;}
constexpr Mode effective(std::string_view value,bool desktopOnly,bool replacement){
    return desktopOnly&&!replacement?mode(value):Mode::off;
}
inline std::vector<Action> actions(Mode mode) {
    switch(mode){
      case Mode::system:return {Action::volumeDown,Action::volume,Action::volumeUp,Action::mute,Action::settings,Action::explorer};
      case Mode::media:return {Action::previous,Action::playPause,Action::next,Action::volumeDown,Action::volume,Action::volumeUp,Action::mute};
      case Mode::colorful:return {Action::home,Action::wallpapers,Action::widgets,Action::files,Action::monitor,Action::themes};
      default:return {};
    }
}
constexpr bool transport(Action a){return a==Action::previous||a==Action::playPause||a==Action::next;}
constexpr bool audio(Action a){return a==Action::volumeDown||a==Action::volume||a==Action::volumeUp||a==Action::mute;}
constexpr bool actionable(Action a,bool endpoint,bool mediaCapability=false){
    if(transport(a))return mediaCapability;
    if(audio(a))return a!=Action::volume&&endpoint;
    return true;
}
constexpr int cellWidth(Action a,bool vertical){
    if(vertical)return 46;
    switch(a){
      case Action::volume:return 56;
      case Action::previous:case Action::playPause:case Action::next:return 42;
      case Action::volumeDown:case Action::volumeUp:case Action::mute:return 44;
      default:return 76;
    }
}
struct Cell {Action action;int begin,end;};
inline std::vector<Cell> layout(Mode mode,bool vertical,float scale,int available){
    std::vector<Cell> result;
    if(mode==Mode::off||scale<=0||available<=0)return result;
    int cursor=0;
    // Atomic fit: never cut off or silently remove controls. On unusually
    // small work areas the saved preference remains but normal pins win.
    for(auto a:actions(mode)){
        int step=std::max(1,int(cellWidth(a,vertical)*scale+.5f));
        if(step>available-cursor)return {};
        result.push_back({a,cursor,cursor+step});cursor+=step;
    }
    return result;
}
inline int extent(const std::vector<Cell>& cells){return cells.empty()?0:cells.back().end;}
inline const Cell* hit(const std::vector<Cell>& cells,int offset){
    for(auto& cell:cells)if(offset>=cell.begin&&offset<cell.end)return &cell;
    return nullptr;
}
enum class Face { original, keycaps, ember, prism };
constexpr Face face(std::string_view name){
    return name=="keycaps"?Face::keycaps:name=="ember"?Face::ember:name=="prism"?Face::prism:Face::original;
}
struct Palette {int background,foreground,tile,edge,end;};
constexpr Palette palette(Face face){
    switch(face){
        case Face::keycaps:return {0x25272D,0xF4F5F7,0x3C4048,0x7C818C,0x25272D};
        case Face::ember:return {0xD96B24,0xFFFFFF,0x32231C,0xFFD39B,0xD96B24};
        case Face::prism:return {0xECA2B8,0x22243A,0xFAD7E4,0xFFF2EE,0x9F9CE4};
        default:return {0x20242E,0xF4F5F7,0x20242E,0x20242E,0x20242E};
    }
}
struct Audio {bool available=false;int percent=0;bool muted=false;friend bool operator==(const Audio&,const Audio&)=default;};
constexpr float steppedVolume(float value,Action a){return std::clamp(value+(a==Action::volumeDown?-.05f:.05f),0.f,1.f);}
}
