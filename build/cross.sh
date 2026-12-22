#!/usr/bin/env bash
# WinUI and the resources.pri index are built on Windows. Only C++ is cross-built.
set -euo pipefail
cd "$(dirname "$0")/.."
bash build/native.sh
echo "Copy the two artifacts/app executables to Windows and run Build.ps1 -NativeDirectory <folder>."
