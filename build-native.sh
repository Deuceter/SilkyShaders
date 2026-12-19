#!/usr/bin/env bash
set -euo pipefail
DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
N="$DIR/src/SilkyShaders.Core/Native"
CXX="${CXX:-x86_64-w64-mingw32-g++}"
FLAGS=(-O2 -s -std=c++20 -static -static-libgcc -static-libstdc++)

echo "== d3d12.dll (recorder)"
"$CXX" "${FLAGS[@]}" -shared -o "$N/d3d12.dll" "$N/recorder.cpp" "$N/d3d12.def" -lbcrypt -ldxguid -luuid

echo "== silkyshaders.exe (warmer)"
"$CXX" "${FLAGS[@]}" -municode -I"$DIR/upstream/proxy" -o "$N/silkyshaders.exe" "$N/warmer.cpp" "$DIR/upstream/proxy/warm11.cpp" \
    -ld3d12 -ld3d11 -ldxgi -ld3dcompiler -lbcrypt -ldxguid -luuid -lole32

echo "done"
