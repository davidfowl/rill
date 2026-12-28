#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
source scripts/ws-checkpoints.sh
stage=$(realpath "$1")
out=$(realpath "$2")
test ! -e "$out/lifetime.csv"
(cd "$stage" && grep '/artifacts/peers/aot/RillAot$' "$out/manifest.txt" | sha256sum -c -)
cpus=$(sed -n '1s/^.* cpus=//p' "$out/manifest.txt")
[[ $cpus =~ ^[0-9]+,[0-9]+,[0-9]+,[0-9]+$ ]]
IFS=, read -r a b c d <<< "$cpus"
export RILL_SERVER_CPUS=$c,$d RILL_WS_SENDER_CPUS=$a RILL_WS_WORKER_CPUS=$c
export RILL_GC=server RILL_GC_REPORT=1 RILL_WS_GC=1 RILL_AOT_FINISH_BATCH=1 RILL_SAMPLE_WHEEL=1
unset DOTNET_PROCESSOR_COUNT
dotnet build benchmarks/Rill.Benchmarks -c Release -m:1 -p:UseSharedCompilation=false \
  --artifacts-path "$stage/life-build" -o "$stage/life-client"
app=$stage/life-client/Rill.Benchmarks.dll
(cd "$stage" && sha256sum life-client/Rill.Benchmarks.dll) | tee "$out/lifetime-client.txt"
echo 'profile,work,cpu_ticks,phase,allocated_B,gen0,gen1,gen2,pause_ticks,heap_B,rss_B,peak_working_set_B,control_B' | tee "$out/lifetime.csv"
for work in ascii deflate; do
  for name in baseline candidate; do
    log=$out/lifetime-$work-$name.log
    if ! cpu=$(cd "$stage/$name" && taskset -c "$a,$b" dotnet "$app" echo-lifetime "$work" 2>"$log"); then
      cat "$log" >&2; exit 1
    fi
    grep -qx 'RillAot GC=server processors=2' "$log"
    grep -qx 'RillAot finish=True timers=HierarchicalWheel' "$log"
    ws_checkpoints "$log" "$name,$work,$cpu" init blank ready first fourth closed | tee -a "$out/lifetime.csv"
  done
done
node scripts/ws-cost-report.mjs "$out"
