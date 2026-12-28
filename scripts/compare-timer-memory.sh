#!/usr/bin/env bash
# Reuse the isolated gate study sources. Publish both .NET 11 AOT servers
# privately so the matched peer binaries used by other studies never change.
set -euo pipefail
cd "$(dirname "$0")/.."
input=$(realpath "${1:-artifacts/timer-gate}")
out=$input/memory
mkdir "$out"
grep -qx 'study=gate' "$input/manifest.txt"
revision=$(sed -n '1s/^revision=\([^ ]*\).*/\1/p' "$input/manifest.txt")
wire=$PWD/artifacts/peers/librill_wire.so
readelf -d "$wire" | grep 'NEEDED.*libnettle\.' >/dev/null
rid=linux-x64
if [[ $(uname -m) == aarch64 ]]; then rid=linux-arm64; fi
cpus=${FOUR_CPUS:-$(python3 -c 'import os; print(",".join(map(str, sorted(os.sched_getaffinity(0))[:4])))')}
[[ $cpus =~ ^[0-9]+,[0-9]+,[0-9]+,[0-9]+$ && $(tr , '\n' <<< "$cpus" | sort -nu | wc -l) == 4 ]]
profiles=(stock explicit)
for profile in "${profiles[@]}"; do
  dir=$input/$profile
  git archive "$revision" benchmarks/peers/RillAot | tar -x -C "$dir"
  (
    cd "$dir"
    dotnet publish benchmarks/peers/RillAot -c Release -r "$rid" -m:1 -p:CppCompilerAndLinker=gcc \
      -p:UseSharedCompilation=false -p:OptimizationPreference=Speed -p:DefineConstants=RILL_REUSE_OUTPUT \
      --artifacts-path "$dir/aot" -o artifacts/peers/aot-speed
    cp "$wire" artifacts/peers/
  )
done
export RILL_GC=server RILL_GC_REPORT=1 RILL_AOT_FINISH_BATCH=1 RILL_SERVER_CPUS=$cpus
unset RILL_WS_IDLE_PROBE RILL_NET_CPUS RILL_WS_WORKER_CPUS DOTNET_PROCESSOR_COUNT
app=$input/stock/build/bin/Rill.Benchmarks/release/Rill.Benchmarks.dll
{
  echo "revision=$revision rid=$rid cpus=$cpus rounds=4 workers=4 idle_ms=300000"
  echo 'gc=server build=NativeAOT-Speed reuse=1 finish=1 timers=HierarchicalWheel wire=nettle'
  (cd "$input" && sha256sum {stock,explicit}/artifacts/peers/{librill_wire.so,aot-speed/RillAot} && \
    stat -c '%n %s' {stock,explicit}/artifacts/peers/aot-speed/RillAot)
} > "$out/manifest.txt"
echo "profile,$(dotnet "$app" resident header)" > "$out/resident.csv"
for run in 1 2 3 4; do
  for k in 0 1; do
    profile=${profiles[(run-1+k)%2]}
    log=$out/$run-$profile.log
    (cd "$input/$profile" && taskset -c "$cpus" dotnet "$app" runtime match-aot-speed-wheel resident-timed 4 1 1 "$run") \
      2>"$log" | sed "s/^/$profile,/" >> "$out/resident.csv" || { cat "$log"; exit 1; }
    grep -q '^RillAot GC=server ' "$log"
    grep -qx 'RillAot finish=True timers=HierarchicalWheel' "$log"
  done
done
[[ $(wc -l < "$out/resident.csv") == 25 ]]
node scripts/timer-gate-report.mjs "$input"
