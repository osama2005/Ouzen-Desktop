#include "../Ouzen.Desktop.Dock/DockIntelligence.hpp"
#include <cassert>
#include <iostream>
using namespace ouzen::dock_intelligence;
int main(){
    std::vector<Slot> favorites{{L"C:\\Apps\\A.lnk",L"Favorite A",L"C:\\Apps\\a.exe",0,false,{}},{L"C:\\Notes\\readme.txt",L"Readme",L"",1,false,{}}};
    std::vector<Running> actual{{40,4,L"C:\\Apps\\b.exe",L"Second b",L"B",false},{12,2,L"c:\\apps\\A.EXE",L"Window two",L"A",true},{10,2,L"C:\\Apps\\a.exe",L"Window one",L"A",false},{35,4,L"C:\\Apps\\b.exe",L"First b",L"B",false},{10,2,L"C:\\Apps\\a.exe",L"duplicate",L"A",false},{0,7,L"C:\\Apps\\bad.exe",L"bad",L"bad",false}};
    auto grouped=makeSlots(favorites,actual,true,true);
    assert(grouped.size()==3&&grouped[0].favoriteIndex==0&&grouped[1].favoriteIndex==1);
    assert(grouped[0].windows.size()==2&&preferredWindow(grouped[0])==1&&grouped[0].windows[1].handle==12);
    assert(grouped[2].file==L"C:\\Apps\\b.exe"&&grouped[2].windows.size()==2);
    auto separate=makeSlots(favorites,actual,true,false);
    assert(separate.size()==5&&separate[0].windows.size()==1);
    assert(separate[2].windows.size()==1&&separate[2].windows[0].handle==12);
    assert(separate[3].windows[0].handle==35&&separate[4].windows[0].handle==40);
    auto pinnedOnly=makeSlots(favorites,actual,false,false);
    assert(pinnedOnly.size()==2&&pinnedOnly[0].windows.size()==2&&pinnedOnly[1].windows.empty());
    assert(makeSlots(favorites,actual,true,true,2).size()==2);
    std::reverse(actual.begin(),actual.end());
    assert(makeSlots(favorites,actual,true,true)==grouped);
    assert(safeMenuLabel(L"A&B\nApp")==L"A&&B App");
    assert(safeMenuLabel(std::wstring(300,L'a')).size()==129);
    std::cout<<"Dock intelligence: favorites order, real window groups, ungroup, hidden running apps, dedup, limits and stable order OK.\n";
}
