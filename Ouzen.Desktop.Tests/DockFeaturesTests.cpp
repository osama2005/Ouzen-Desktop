#include "../Ouzen.Desktop.Dock/DockFeatures.hpp"
#include <iostream>
using namespace ouzen;
int main(){
 int n=0;auto check=[&](bool x,const char* what){if(!x){std::cerr<<"FAIL "<<what<<"\n";exit(1);}++n;};
 auto equal=[](const string& a,const string& b){return a==b;};
 J dock={{"items",J::array({"C:\\a.exe","C:\\b.lnk","C:\\c.exe","https://example.com"})}};
 check(dock_features::labelMode(dock)=="hidden","legacy default hidden");dock["labels"]=true;check(dock_features::labelMode(dock)=="always","legacy always");dock["labelMode"]="hover";
 check(dock_features::reserveLabels(dock)&&!dock_features::showLabel(dock,false)&&dock_features::showLabel(dock,true),"hover reserve/show");dock["labelMode"]="hidden";check(!dock_features::reserveLabels(dock)&&!dock_features::showLabel(dock,true),"hidden override");
 dock["appFolders"]=J::array({J{{"id","g1"},{"name","Group"},{"items",J::array({"C:\\a.exe","C:\\b.lnk","C:\\gone.exe","https://example.com","C:\\a.exe"})}},J{{"id","g2"},{"name","Bad"},{"items",J::array({"C:\\a.exe","C:\\c.exe"})}}});
 auto f=dock_features::folders(dock,equal);check(f.size()==1&&f[0].paths.size()==2,"folder uses two actual saved unique apps, refuses overlap");
 auto block=dock;auto blockBefore=get(block,"items");check(dock_features::reorderBlock(block,blockBefore,{0,1},2,equal)&&get(block,"items")==J::array({"C:\\c.exe","C:\\a.exe","C:\\b.lnk","https://example.com"}),"move folder block preserving order");
 auto original=dock;auto before=get(dock,"items");check(dock_features::reorder(dock,before,0,2,equal),"reorder actual saved favorite");
 check(get(dock,"items")==J::array({"C:\\b.lnk","C:\\c.exe","C:\\a.exe","https://example.com"}),"preserves remainder/order");check(get(dock,"appFolders")==get(original,"appFolders"),"group membership survives order");check(!dock_features::reorder(dock,before,0,1,equal),"reject stale order");
 dock_intelligence::Slot pinned{L"a",L"a",L"a",0,false,{}};auto transient=pinned;transient.favoriteIndex=-1;
 check(!dock_features::transient(pinned)&&dock_features::transient(transient),"pin vs running");transient.imported=true;check(!dock_features::transient(transient),"imported pin");
 check(dock_features::matches(L"Sample App",L"aMPLE")&&dock_features::matches(L"أوزن",L"وز")&&!dock_features::matches(L"App",L"Other"),"quick search");
 J p={{"operation","download"},{"pid",uint64_t(17)},{"processStart",uint64_t(223344)},{"percent",37},{"state","normal"}};
 check(dock_features::progress(p,17,223344,21).percent==37,"published progress");check(dock_features::progress(p,18,223344,21).percent<0,"reject wrong process");check(dock_features::progress(p,17,22,21).percent<0,"reject reused process");check(dock_features::progress(p,17,223344,15001).percent<0,"reject stale");p["percent"]=101;check(dock_features::progress(p,17,223344,0).percent<0,"reject invalid percent");p["percent"]=20;p["operation"]="copy";check(dock_features::progress(p,17,223344,0).percent<0,"no copy/download confusion");
 J state={{"docks",J::array({J{{"id","dock"},{"type","dock"},{"desktopOnly",true},{"items",J::array()}}})}};
 check(desktop_dock::merge(state,"dock",J{{"labelMode","hover"},{"windowPreview",true},{"showProgress",true}}),"native direct merge new flat fields");check(!desktop_dock::merge(state,"dock",J{{"labelMode","unsafe"}}),"reject unknown label mode");
 std::cout<<"PASS "<<n<<" dock feature model checks\n";
}
