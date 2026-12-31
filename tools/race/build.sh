#!/usr/bin/env bash
# Builds the detector for this machine into tools/race/bin. Needs clang, git
# and the .NET SDK, and on Windows also Visual Studio's C++ tools and Git Bash.
#
# The profiler interfaces are declared in headers of dotnet/runtime that no
# package ships, so they're fetched from there once, at a fixed version. Set
# RACE_RUNTIME_SOURCE to use a copy you have.
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")"
version=v11.0.1
source=${RACE_RUNTIME_SOURCE:-obj/runtime-$version}
if [ ! -d "$source/src/coreclr/inc" ]; then
    mkdir -p "$(dirname "$source")"
    rm -rf "$source.part"
    git -c advice.detachedHead=false clone -q --depth 1 --branch "$version" --filter=blob:none --no-checkout \
        https://github.com/dotnet/runtime "$source.part"
    MSYS2_ARG_CONV_EXCL='*' git -C "$source.part" sparse-checkout set --no-cone \
        /src/coreclr/inc /src/coreclr/pal/inc /src/coreclr/pal/prebuilt/inc /src/native/minipal
    git -C "$source.part" checkout -q
    mv "$source.part" "$source"
fi

runtime=$source/src/coreclr
unix="-fPIC -fvisibility=hidden -DHOST_UNIX -DTARGET_UNIX -isystem $runtime/pal/prebuilt/inc
    -isystem $runtime/pal/inc/rt -isystem $runtime/pal/inc"
case $(uname -s) in
    Darwin)
        library=librace.dylib
        export MACOSX_DEPLOYMENT_TARGET=${MACOSX_DEPLOYMENT_TARGET:-13.0}
        os="$unix -DHOST_OSX -DTARGET_OSX -DTARGET_APPLE -DHOST_APPLE"
        link= ;;
    Linux)
        library=librace.so
        os="$unix -DHOST_LINUX -DTARGET_LINUX"
        # The C++ library goes in, so that it runs where there is none or an older one.
        link="-static-libstdc++ -static-libgcc -lpthread -ldl -Wl,-z,defs -Wl,--version-script=native/librace.map -Wl,--strip-debug" ;;
    MINGW* | MSYS* | CYGWIN*)
        library=librace.dll
        os="-fms-runtime-lib=static -DUNICODE -D_UNICODE -DNOMINMAX -D_HAS_EXCEPTIONS=0 -D_ALLOW_COMPILER_AND_STL_VERSION_MISMATCH -D_CRT_SECURE_NO_WARNINGS -DHOST_WINDOWS -DTARGET_WINDOWS
            -isystem $runtime/pal/prebuilt/inc -Wno-ignored-attributes"
        link="-fms-runtime-lib=static -Wl,/DEF:native/librace.def -luuid -lole32 -ladvapi32" ;;
    *) echo "race: $(uname -s) isn't supported" >&2; exit 1 ;;
esac
# Not from uname, which doesn't say what .NET runs as on Windows.
rid=$(dotnet --info | tr -d '\r' | sed -n 's/^ *RID: *//p' | head -1)
case $rid in
    *-x64) arch="-DHOST_AMD64 -DTARGET_AMD64" triple=x86_64 ;;
    *-arm64) arch="-DHOST_ARM64 -DTARGET_ARM64" triple=aarch64 ;;
    *) echo "race: 64-bit x64 and Arm64 only, not $rid" >&2; exit 1 ;;
esac
[ $library = librace.dll ] && target=--target=$triple-pc-windows-msvc || target=

mkdir -p obj bin
flags="$target -std=c++20 -O2 -fno-omit-frame-pointer -fno-exceptions -fno-rtti -fms-extensions
    -Wall -Wno-null-arithmetic -Wno-unknown-pragmas -Wno-unused-function
    -DSOS_INCLUDE -DHOST_64BIT -DTARGET_64BIT $arch $os -isystem $runtime/inc -isystem $source/src/native"
pids=()
objects=()
for file in native/*.cpp; do
    object=obj/$(basename "$file" .cpp).o
    objects+=("$object")
    # shellcheck disable=SC2086
    ${CXX:-clang++} $flags -c "$file" -o "$object" & pids+=($!)
done
for pid in "${pids[@]}"; do wait "$pid"; done
# shellcheck disable=SC2086
MSYS2_ARG_CONV_EXCL='*' ${CXX:-clang++} $target -shared -o bin/$library "${objects[@]}" $link
dotnet build cli -c Release -o bin --nologo -v q
