#!/usr/bin/env bash
# Builds the detector for this machine into tools/race/bin.
#
# The profiler interfaces are declared in headers of dotnet/runtime that no
# package ships, so they're fetched from there once, at a fixed version. Set
# RACE_RUNTIME_SOURCE to use a copy you have.
set -euo pipefail
here=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
version=v11.0.1
source=${RACE_RUNTIME_SOURCE:-$here/obj/runtime-$version}
if [ ! -d "$source/src/coreclr/inc" ]; then
    mkdir -p "$(dirname "$source")"
    rm -rf "$source.part"
    git -c advice.detachedHead=false clone -q --depth 1 --branch "$version" --filter=blob:none --no-checkout \
        https://github.com/dotnet/runtime "$source.part"
    git -C "$source.part" sparse-checkout set --no-cone \
        /src/coreclr/inc /src/coreclr/pal/inc /src/coreclr/pal/prebuilt/inc /src/native/minipal
    git -C "$source.part" checkout -q
    mv "$source.part" "$source"
fi

case $(uname -s) in
    Darwin) extension=dylib strict= os=-DHOST_OSX\ -DTARGET_OSX\ -DTARGET_APPLE\ -DHOST_APPLE ;;
    *) extension=so strict=-Wl,-z,defs os=-DHOST_LINUX\ -DTARGET_LINUX ;;
esac
case $(uname -m) in
    x86_64) arch=-DHOST_AMD64\ -DHOST_64BIT\ -DTARGET_AMD64\ -DTARGET_64BIT ;;
    arm64 | aarch64) arch=-DHOST_ARM64\ -DHOST_64BIT\ -DTARGET_ARM64\ -DTARGET_64BIT ;;
    *) echo "race: 64-bit x64 and Arm64 only" >&2; exit 1 ;;
esac

mkdir -p "$here/obj" "$here/bin"
runtime=$source/src/coreclr
flags="-std=c++20 -O2 -g -fPIC -fvisibility=hidden -fno-omit-frame-pointer -fno-exceptions -fno-rtti -fms-extensions
    -Wall -Wno-null-arithmetic -Wno-unknown-pragmas -Wno-unused-function
    -DSOS_INCLUDE -DHOST_UNIX -DTARGET_UNIX $os $arch
    -isystem $runtime/pal/prebuilt/inc -isystem $runtime/pal/inc/rt -isystem $runtime/pal/inc -isystem $runtime/inc
    -isystem $source/src/native"
pids=()
objects=()
for file in "$here"/native/*.cpp; do
    object=$here/obj/$(basename "$file" .cpp).o
    objects+=("$object")
    # shellcheck disable=SC2086
    ${CXX:-clang++} $flags -c "$file" -o "$object" & pids+=($!)
done
for pid in "${pids[@]}"; do wait "$pid"; done
${CXX:-clang++} -shared -o "$here/bin/librace.$extension" "${objects[@]}" -lpthread -ldl $strict
if [ -d "$here/cli" ] && ls "$here"/cli/*.csproj >/dev/null 2>&1; then
    dotnet build "$here/cli" -c Release -o "$here/bin" --nologo -v q
fi
