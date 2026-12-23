#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
out="$PWD/artifacts"
app="$out/app"
mkdir -p "$app"
g++ -std=c++20 -O1 -IThirdParty Ouzen.Desktop.Tests/RulesTests.cpp -o "$out/RulesTests"
"$out/RulesTests"
x86_64-w64-mingw32-windres -I. -i Ouzen.Desktop.Core/Core.rc -O coff -o "$out/core.res"
"${CXX:-x86_64-w64-mingw32-g++-posix}" -std=c++20 -O1 -s -static -municode -mwindows -DUNICODE -D_UNICODE -IThirdParty -I. \
  Ouzen.Desktop.Core/main.cpp "$out/core.res" -o "$app/Ouzen.Desktop.Core.exe" \
  -luser32 -lgdi32 -lshell32 -lole32 -loleaut32 -luuid -ladvapi32 -lcomctl32 -lshlwapi -lwtsapi32 -liphlpapi \
  -lpdh -ldwmapi -ld2d1 -ldwrite -ld3d11 -ldxgi -ldcomp -lwindowscodecs -lgdiplus -lmfuuid -lpsapi -lshcore -lpropsys -lwinmm -lwinhttp
bash build/launcher.sh "$out"
