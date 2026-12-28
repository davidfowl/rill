#!/usr/bin/env bash
# Pass the stage and results directories printed by compare-ws-cost.sh.
# Use those exact server binaries with a separately built client.
set -euo pipefail
cd "$(dirname "$0")/.."
source scripts/ws-checkpoints.sh
stage=$(realpath "$1")
out=$(realpath "$2")
(cd "$stage" && grep '/artifacts/peers/aot/RillAot$' "$out/manifest.txt" | sha256sum -c -)
cpus=$(sed -n '1s/^.* cpus=//p' "$out/manifest.txt")
[[ $cpus =~ ^[0-9]+,[0-9]+,[0-9]+,[0-9]+$ ]]
IFS=, read -r a b c d <<< "$cpus"
prefix=echo
if [[ ${3:-} == reverse ]]; then
  prefix=reverse
  IFS=, read -r c d a b <<< "$cpus"
fi
test ! -e "$out/$prefix.csv"
export RILL_SERVER_CPUS=$c,$d RILL_WS_SENDER_CPUS=$a RILL_WS_WORKER_CPUS=$c
export RILL_GC=server RILL_GC_REPORT=1 RILL_WS_GC=1 RILL_AOT_FINISH_BATCH=1 RILL_SAMPLE_WHEEL=1
unset DOTNET_PROCESSOR_COUNT
if [[ $prefix == reverse ]]; then
  (cd "$stage" && sha256sum -c "$out/echo-client.txt")
else
  dotnet build benchmarks/Rill.Benchmarks -c Release -m:1 -p:UseSharedCompilation=false \
    --artifacts-path "$stage/echo-build" -o "$stage/echo-client"
fi
app=$stage/echo-client/Rill.Benchmarks.dll
(cd "$stage" && sha256sum echo-client/Rill.Benchmarks.dll) | tee "$out/$prefix-client.txt"
echo 'profile,work,run,seconds,messages,messages_s,server_us,client_us,p50_us,p99_us,p999_us,max_us,wire_payload_B' | tee "$out/$prefix.csv"
echo 'profile,work,run,phase,allocated_B,gen0,gen1,gen2,pause_ticks,heap_B,rss_B,peak_working_set_B,control_B' | tee "$out/$prefix-gc.csv"
for r in {1..4}; do
  for work in ping binary ascii utf8 deflate; do
    names=(baseline candidate)
    if ((r%2==0)); then names=(candidate baseline); fi
    for name in "${names[@]}"; do
      log=$out/$prefix-$r-$work-$name.log
      if ! (cd "$stage/$name" && taskset -c "$a,$b" dotnet "$app" echo-cost "$work" "$r" 2>"$log") \
        | sed "s/^/$name,/" | tee -a "$out/$prefix.csv"; then cat "$log" >&2; exit 1; fi
      grep -qx 'RillAot GC=server processors=2' "$log"
      grep -qx 'RillAot finish=True timers=HierarchicalWheel' "$log"
      ws_checkpoints "$log" "$name,$work,$r" init blank ready admitted warm verified | tee -a "$out/$prefix-gc.csv"
    done
  done
done
node scripts/ws-cost-report.mjs "$out"
