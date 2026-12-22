#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
out="$1"
mkdir -p "$out/app"
x86_64-w64-mingw32-windres -I. -i Ouzen.Desktop.Launcher/Launcher.rc -O coff -o "$out/launcher.res"
"${CXX:-x86_64-w64-mingw32-g++-posix}" -std=c++20 -O1 -s -static -municode -mwindows -DUNICODE -D_UNICODE -IThirdParty -I. \
    -Wall -Wno-cast-function-type -Wno-missing-field-initializers -Wno-dangling-reference \
    Ouzen.Desktop.Launcher/main.cpp "$out/launcher.res" -o "$out/app/OuzenDesktop.exe" \
    -luser32 -lgdi32 -lshell32 -lole32 -ladvapi32 -lcomdlg32 -luuid
