#include "../Ouzen.Desktop.Wallpapers/GifWakePolicy.hpp"
#include <iostream>
#include <stdexcept>
using ouzen::walls::gifWakeDelay;
int main(){
 int n=0;auto check=[&](bool ok,const char* label){if(!ok)throw std::runtime_error(label);++n;std::cout<<"PASS "<<label<<"\n";};
 check(gifWakeDelay(100,100)==10,"already due uses Win32 minimum");
 check(gifWakeDelay(150,100)==10,"overdue frame wakes promptly without unsigned wrap");
 check(gifWakeDelay(100,101)==10,"sub-minimum timer delay");
 check(gifWakeDelay(100,116)==16,"60 FPS short interval unchanged");
 check(gifWakeDelay(100,133)==33,"30 FPS interval unchanged");
 check(gifWakeDelay(100,500)==400,"long GIF delay avoids rapid polling");
 check(gifWakeDelay(100,1100)==1000,"one second wake");
 check(gifWakeDelay(100,60000)==1000,"very long duration remains periodically observable");
 auto due=std::min<std::uint64_t>(600,130);
 check(gifWakeDelay(100,due)==30,"multiple live GIFs choose earliest frame");
 check(gifWakeDelay(100,std::numeric_limits<std::uint64_t>::max())==1000,"bounded timer value");
 std::cout<<n<<" checks passed\n";
}
