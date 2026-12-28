#!/usr/bin/env bash
# Run after MATCH_HANDSHAKE=nettle bash scripts/build-matched.sh.
# Use three independent source trees and leave the application package alone.
set -euo pipefail
cd "$(dirname "$0")/.."
root=$PWD
stage=$(realpath "$1")
probe=benchmarks/peers/SocketCalls
case $(uname -m) in
  x86_64) rid=linux-x64 ;;
  aarch64) rid=linux-arm64 ;;
  *) exit 1 ;;
esac
mkdir -p "$stage"
gcc -std=c11 -Wall -Wextra -Werror -O3 -fPIC -c "$probe/bridge.c" -o "$stage/bridge.o"
for build in binder direct bridge; do
  dir=$stage/$build
  mkdir "$dir"
  git archive HEAD Directory.Build.props global.json src samples benchmarks/peers/RillAot benchmarks/Rill.Benchmarks |
    tar -x -C "$dir"
  mkdir -p "$dir/$probe"
  cp "$probe"/{Program.cs,SocketCalls.csproj} "$dir/$probe"
  (
    cd "$dir"
    if [[ $build == bridge ]]; then
      patch -p1 --fuzz=0 --batch < "$root/$probe/bridge.patch"
    fi
    common=(-c Release -r "$rid" -m:1 -p:CppCompilerAndLinker=gcc -p:UseSharedCompilation=false
      -p:OptimizationPreference=Speed -p:DefineConstants=RILL_REUSE_OUTPUT
      -p:CustomAfterMicrosoftCommonTargets="$root/$probe/Calls.targets" -p:SocketCalls="$build"
      -p:BridgeObject="$stage/bridge.o" --artifacts-path "$dir/build")
    dotnet publish "$probe" "${common[@]}" -o probe
    DOTNET_PROCESSOR_COUNT=2 taskset -c "$2" probe/SocketCalls "$build" 0
    dotnet publish benchmarks/peers/RillAot "${common[@]}" -o artifacts/peers/aot-speed
    ln -s "$root"/artifacts/peers/{librill_wire.so,http.bin,redis.bin} artifacts/peers/
  )
done
