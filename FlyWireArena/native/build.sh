#!/usr/bin/env bash
# Builds FlySim (native/flysim.c) next to FlyWireArena.exe:
#   libflysim.so  for Mono on Linux        (needs clang or gcc)
#   flysim.dll    for .NET on Windows/Wine (needs clang plus an LLVM linker: lld-link, ld.lld's
#                 lld-link flavour, or the rust-lld that ships with rustup). The DLL has no C runtime
#                 dependency, so it runs on any 64-bit Windows; it is committed so Windows needs no compiler.
#
#   native/build.sh          both
#   native/build.sh so       only the Linux library
#   native/build.sh dll      only the Windows DLL
set -euo pipefail
cd "$(dirname "$(readlink -f "$0")")/.."
what=${1:-all}
src=native/flysim.c
# No fused multiply-add and no fast-math: every operation must round exactly like the managed step.
flags=(-O2 -ffp-contract=off -fno-fast-math -fno-strict-aliasing)

if [ "$what" = all ] || [ "$what" = so ]; then
    cc=$(command -v clang || command -v gcc || true)
    [ -n "$cc" ] || { echo "flysim: no C compiler (clang or gcc), the managed brain step will be used" >&2; exit 1; }
    "$cc" "${flags[@]}" -fPIC -shared -fvisibility=hidden -o libflysim.so.tmp "$src"
    mv -f libflysim.so.tmp libflysim.so
    echo "built libflysim.so with $(basename "$cc")"
fi

if [ "$what" = all ] || [ "$what" = dll ]; then
    command -v clang >/dev/null || { echo "flysim.dll needs clang" >&2; exit 1; }
    link=$(command -v lld-link || true)
    if [ -z "$link" ]; then
        rl=$(ls "$HOME"/.rustup/toolchains/*/lib/rustlib/*/bin/rust-lld 2>/dev/null | head -1 || true)
        [ -n "$rl" ] && link="$rl -flavor link"
    fi
    [ -n "$link" ] || { echo "flysim.dll needs lld-link (pacman -S lld) or rustup's rust-lld" >&2; exit 1; }
    obj=$(mktemp --suffix=.obj)
    clang --target=x86_64-pc-windows-msvc "${flags[@]}" -ffreestanding -fno-builtin -fno-stack-protector -c "$src" -o "$obj"
    $link /nologo /dll /noentry /nodefaultlib /machine:x64 /opt:ref /out:flysim.dll.tmp "$obj"
    rm -f "$obj" flysim.dll.lib flysim.dll.tmp.lib flysim.lib
    mv -f flysim.dll.tmp flysim.dll
    echo "built flysim.dll"
fi
