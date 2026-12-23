#include "../Ouzen.Desktop.Dock/ReplacementOptions.hpp"
using namespace ouzen::taskbar;
static_assert(replacementHit(-1, 20, 800, 48, 53, 116, 112)==BarHit::Outside);
static_assert(replacementHit(10, -1, 800, 48, 53, 116, 112)==BarHit::Outside);
static_assert(replacementHit(10, 48, 800, 48, 53, 116, 112)==BarHit::Outside);
static_assert(replacementHit(800, 20, 800, 48, 53, 116, 112)==BarHit::Outside);
static_assert(replacementHit(0, 0, 800, 48, 53, 116, 112)==BarHit::Start);
static_assert(replacementHit(52, 47, 800, 48, 53, 116, 112)==BarHit::Start);
static_assert(replacementHit(53, 20, 800, 48, 53, 116, 112)==BarHit::Ouzen);
static_assert(replacementHit(116, 20, 800, 48, 53, 116, 112)==BarHit::Links);
static_assert(replacementHit(687, 20, 800, 48, 53, 116, 112)==BarHit::Links);
static_assert(replacementHit(688, 20, 800, 48, 53, 116, 112)==BarHit::Restore);
static_assert(replacementIconSize(48, 44, 10, 24, false)==38);
static_assert(replacementIconSize(48, 44, 10, 24, true)==24);
static_assert(replacementIconSize(72, 30, 15, 36, true)==30);
static_assert(replacementIconSize(20, 44, 10, 24, true)==1);
int main(){}
