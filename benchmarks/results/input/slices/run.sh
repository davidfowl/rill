#!/usr/bin/env bash
# Local pilot only. Run from the root after the input comparison, passing
# the directory containing the candidate's artifacts/peers and a new output.
set -euo pipefail
host=$(realpath "$1")
out=$(realpath -m "$2")
mkdir "$out"
dotnet build scripts/Placement.cs -c Release -o "$out/tools" -v:q
driver=benchmarks/Rill.Benchmarks/bin/Release/net11.0
app=$PWD/$driver/Rill.Benchmarks.dll
for name in "${!RILL_@}"; do unset "$name"; done
export RILL_WS_TIMER_SLACK_NS=1 RILL_WS_LANES=1 RILL_WS_IDLE_MS=3000 RILL_WS_PACED_WARMUP=1
export RILL_GC=server RILL_GC_REPORT=1 RILL_AOT_FINISH_BATCH=1 RILL_WS_ORDER=paired RILL_WS_COMPLETIONS=fifo
export RILL_SERVER_CPUS=0,1,2,3 RILL_WS_SENDER_CPUS=0,1,2,3 RILL_WS_WORKER_CPUS=0,1,2,3
export RILL_WS_TCPINFO=1 RILL_GROUP_SLOTS=0
{
  uname -srmo
  chrt --version
  sha256sum "$driver"/{Rill.Benchmarks,Rill}.dll
  cd "$host"
  sha256sum artifacts/peers/{librill_wire.so,aot-speed/RillAot}
} > "$out/manifest.txt"
echo "pair,requested_ns,$(dotnet "$app" pressure header)" > "$out/pressure.csv"
echo 'run,thread,cpu,policy,slice_ns' > "$out/threads.csv"
cd "$host"
run=0
for pair in 1 2 3 4; do
  requests=(0 100000)
  if ((pair%2==0)); then requests=(100000 0); fi
  for ns in "${requests[@]}"; do
    ((++run))
    options=(--batch)
    if ((ns)); then options+=(--sched-runtime "$ns"); fi
    log=$out/$run.log
    chrt "${options[@]}" 0 taskset -c "$RILL_SERVER_CPUS" dotnet "$app" pressure match-aot-speed-wheel \
      4096 4 2 "$run" 4 4 16 16 buffer 315000 pooled-sleep > "$log.row" 2> "$log" &
    client=$!
    # Snapshot this launch's threads before measurement. Require a verified
    # policy and affinity on each worker and sender, including inherited slices.
    if ! dotnet "$out/tools/Placement.dll" slices "$client" "$log" "$run" "$ns" >> "$out/threads.csv"
    then
      wait "$client"
      exit 1
    fi
    wait "$client"
    grep -qx 'PRIMED,39375' "$log"
    grep -qx 'RillAot GC=server processors=4' "$log"
    grep -qx 'RillAot finish=True timers=HierarchicalWheel' "$log"
    sed "s/^/$pair,$ns,/" "$log.row" >> "$out/pressure.csv"
  done
done
