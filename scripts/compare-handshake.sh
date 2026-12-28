#!/usr/bin/env bash
# Linux memory attribution. Build with MATCH_SHARED=1 first.
set -euo pipefail
cd "$(dirname "$0")/.."
root=$PWD
app=benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
out=artifacts/handshake
if [[ -e $out ]]; then out=$(mktemp -d artifacts/handshake.XXXXXXXX); fi
mkdir -p "$out"
out=$(realpath "$out")
echo "Data in $out"
stage=$(mktemp -d "$root/artifacts/handshake.XXXXXXXX")
rid=linux-x64
if [[ $(uname -m) == aarch64 ]]; then rid=linux-arm64; fi
dotnet publish benchmarks/peers/RillAot -c Release -r "$rid" -m:1 \
  -p:CppCompilerAndLinker=gcc -p:UseSharedCompilation=false -p:OptimizationPreference=Speed \
  -p:DefineConstants=RILL_SLOT_STUDY%3BRILL_REUSE_OUTPUT \
  --artifacts-path "$stage/build" -o "$stage/aot-speed"
export RILL_GC=server RILL_GC_REPORT=1 RILL_AOT_FINISH_BATCH=1 RILL_GROUP_SLOTS=0
export RILL_SERVER_CPUS=${FOUR_CPUS:-$(python3 -c 'import os; print(",".join(map(str, sorted(os.sched_getaffinity(0))[:4])))')}
[[ $RILL_SERVER_CPUS =~ ^[0-9]+,[0-9]+,[0-9]+,[0-9]+$ ]] || { echo "Need four logical CPUs" >&2; exit 1; }
unset RILL_WS_WORKER_CPUS RILL_NET_CPUS RILL_WS_REPLICA_CPUS RILL_WS_SENDER_CPUS
providers=(openssl nettle)
for lib in "${providers[@]}"; do
  dir=$stage/$lib/artifacts/peers
  MATCH_HANDSHAKE=$lib bash scripts/build-wire.sh "$dir"
  ln -s "$root/benchmarks" "$stage/$lib/benchmarks"
  ln -s "$root"/artifacts/peers/{http.bin,redis.bin,cpp-matched,rust,uv-matched,libnetty_wire.so,netty} \
    "$stage/aot-speed" "$dir/"
  echo "Checking $lib"
  (cd "$stage/$lib" && RILL_TIMERS=HierarchicalWheel node "$root/tests/matched.mjs" --shared --aot-speed)
done
{
  echo "revision=$(git rev-parse HEAD) cpus=$RILL_SERVER_CPUS rounds=4 policy=SCHED_OTHER"
  uname -srmo
  LC_ALL=C lscpu | grep -E '^(Architecture|Vendor ID|Model name|Thread\(s\) per core|Hypervisor vendor|Virtualization type):'
  lscpu -e=CPU,CORE,SOCKET,CACHE
  if [[ -r /sys/fs/cgroup/cpu.max ]]; then cat /sys/fs/cgroup/cpu.max; fi
  dotnet --version
  java -version 2>&1
  rustc --version
  for lib in libuv libcrypto nettle; do echo "$lib $(pkg-config --modversion "$lib")"; done
  sha256sum artifacts/peers/{cpp-matched,rust/release/tokio-matched,uv-matched,libnetty_wire.so,netty/Matched*.class} \
    "$app" benchmarks/peers/Kestrel/bin/Release/net11.0/Rill.KestrelPeer.dll
  (cd "$stage" && sha256sum aot-speed/RillAot {openssl,nettle}/artifacts/peers/librill_wire.so)
} | tee "$out/manifest.txt"
echo "provider,$(dotnet "$app" resident header)" | tee "$out/idle.csv"
app=$root/$app
peers=(aot-speed-wheel tokio cpp libuv netty kestrel)
for ((r=1;r<=4;r++)); do
  for ((p=0;p<6;p++)); do
    name=${peers[(p+r-1)%6]}
    for ((v=0;v<2;v++)); do
      lib=${providers[(v+r-1)%2]}
      echo "Trial $r $name $lib"
      log=$out/$name-$lib-$r.log
      if ! (cd "$stage/$lib" && chrt --other 0 taskset -c "$RILL_SERVER_CPUS" dotnet "$app" \
          runtime "match-$name" resident-timed 4 1 1 "$r" 2>"$log") | sed "s/^/$lib,/" | tee -a "$out/idle.csv"; then
        cat "$log" >&2
        exit 1
      fi
      if [[ $name == aot-speed-wheel ]]; then
        grep -q '^READY,1,' "$log"
        grep -q '^RillAot GC=server ' "$log"
      fi
      if [[ $name == kestrel ]]; then grep -q '^kestrel GC=server ' "$log"; fi
    done
  done
done
node scripts/handshake-report.mjs "$out"
cat "$out/summary.md"
