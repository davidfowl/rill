#!/usr/bin/env bash
# Linux. Run after the matched Nettle build and speed-optimized AOT publish.
set -euo pipefail
cd "$(dirname "$0")/.."
plain=benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
timed=artifacts/timeline/bin/Rill.Benchmarks/release/Rill.Benchmarks.dll
layout=${1:-rates}
cpus=${FOUR_CPUS:-$(python3 -c 'import os; print(",".join(map(str,sorted(os.sched_getaffinity(0))[:4])))')}
[[ $cpus =~ ^[0-9]+,[0-9]+,[0-9]+,[0-9]+$ ]]
IFS=, read -r a b c d <<< "$cpus"
[[ $(printf '%d\n' "$a" "$b" "$c" "$d" | sort -u | wc -l) == 4 ]]
export RILL_GC=server RILL_GC_REPORT=1 RILL_AOT_FINISH_BATCH=1
export RILL_WS_IDLE_MS=3000 RILL_WS_COMPLETIONS=fifo
unset RILL_WS_WORKER_CPUS RILL_WS_REPLICA_CPUS RILL_NET_CPUS RILL_WS_READ_PROBES
unset RILL_LEAF_US RILL_GROUP_SLOTS DOTNET_PROCESSOR_COUNT
case $layout in
  rates)
    export RILL_WS_ORDER=shuffle RILL_WS_SENDER_CPUS=$a,$b RILL_SERVER_CPUS=$c,$d
    profiles=(rill cpp tokio libuv netty kestrel)
    order=(0 1 5 2 4 3)
    workers=2 window=16 refill=8 policy=other pacing=(pooled-batch) ;;
  rates-paired)
    export RILL_WS_ORDER=paired RILL_WS_SENDER_CPUS=$cpus RILL_SERVER_CPUS=$cpus RILL_WS_WORKER_CPUS=$cpus
    profiles=(rill cpp tokio)
    order=(0 1 2)
    workers=4 window=8 refill=1 policy=batch pacing=() ;;
  *) echo "Expected rates or rates-paired" >&2; exit 1 ;;
esac
out=artifacts/$layout
if [[ -e $out ]]; then out=$(mktemp -d "$out.XXXXXXXX"); fi
mkdir -p "$out"
echo "Data in $out"
readelf -d artifacts/peers/librill_wire.so | grep 'NEEDED.*libnettle\.' >/dev/null
dotnet build benchmarks/Rill.Benchmarks -c Release -m:1 -p:UseSharedCompilation=false \
  --artifacts-path "$PWD/artifacts/timeline" -p:DefineConstants=RILL_PACE_TIMELINE
{
  echo "revision=$(git rev-parse HEAD) layout=$layout cpus=$cpus rounds=3 warm=2 seconds=4 policy=SCHED_${policy^^}"
  echo "client=$RILL_WS_SENDER_CPUS server=$RILL_SERVER_CPUS workers=$workers senders=$workers window=$window refill=$refill"
  uname -srmo
  LC_ALL=C lscpu | grep -E '^(Architecture|Vendor ID|Model name|Thread\(s\) per core|Hypervisor vendor|Virtualization type):'
  lscpu -e=CPU,CORE,SOCKET,CACHE
  if [[ -r /sys/fs/cgroup/cpu.max ]]; then cat /sys/fs/cgroup/cpu.max; fi
  dotnet --version
  pkg-config --modversion nettle
  rustc --version
  g++ -dumpfullversion
  sha256sum "$plain" "$timed" artifacts/peers/{librill_wire.so,aot-speed/RillAot,cpp-matched,rust/release/tokio-matched}
  if [[ $layout == rates ]]; then
    java -version 2>&1
    sha256sum artifacts/peers/{uv-matched,libnetty_wire.so,netty/Matched*.class} \
      benchmarks/peers/Kestrel/bin/Release/net11.0/Rill.KestrelPeer.dll
  fi
} | tee "$out/manifest.txt"
echo "scenario,profile,primed,$(dotnet "$plain" pressure header)" | tee "$out/pressure.csv"
printf 'scenario,profile,run,kind,lane,first_lag_ns%s\n' "$(printf ',ms%d' {250..4000..250})" | tee "$out/timeline.csv"
# Interleave the controls and rate steps. Do not inherit a backlog or an
# established connection from a preceding rate. Each row gets a fresh pair.
cases=(r300 r120 cold r360 r180 plain r240)
for run in 1 2 3; do
  for position in "${!cases[@]}"; do
    turn=$(( (position+2*(run-1))%7 ))
    scenario=${cases[turn]}
    app=$timed
    export RILL_WS_PACED_WARMUP=1
    case $scenario in
      cold) rate=300000; export RILL_WS_PACED_WARMUP=0 ;;
      plain) rate=300000; app=$plain ;;
      *) rate=$(( ${scenario#r} * 1000 )) ;;
    esac
    expected=$(( RILL_WS_PACED_WARMUP * rate / 8 ))
    for slot in "${order[@]}"; do
      profile=${profiles[(slot+turn+(run-1)*(${#profiles[@]}/3))%${#profiles[@]}]}
      engine=match-$profile
      if [[ $profile == rill ]]; then engine=match-aot-speed-wheel; fi
      echo "Trial $run $scenario $profile"
      log=$out/$run-$scenario-$profile.log
      if ! chrt --"$policy" 0 taskset -c "$RILL_WS_SENDER_CPUS" dotnet "$app" pressure \
        "$engine" 4096 4 2 "$run" "$workers" "$workers" "$window" "$refill" buffer "$rate" "${pacing[@]}" \
        2>"$log" >"$log.row"; then cat "$log" >&2; exit 1; fi
      if [[ $profile == rill ]]; then
        grep -q "^RillAot GC=server processors=$workers$" "$log"
        grep -q '^RillAot finish=True timers=HierarchicalWheel$' "$log"
      fi
      if [[ $profile == kestrel ]]; then grep -q '^kestrel GC=server ' "$log"; fi
      if grep -qE '^(GAP|TRACE|READY),' "$log"; then exit 1; fi
      if (( expected )); then grep -qx "PRIMED,$expected" "$log"
      elif grep -q '^PRIMED,' "$log"; then exit 1; fi
      if [[ $scenario == plain ]]; then
        if grep -q '^PACE,' "$log"; then exit 1; fi
      else
        [[ $(grep -c '^PACE,' "$log") == "$((2*workers))" ]]
        sed -n "s/^PACE,/$scenario,$profile,$run,/p" "$log" | tee -a "$out/timeline.csv"
      fi
      sed "s/^/$scenario,$profile,$expected,/" "$log.row" | tee -a "$out/pressure.csv"
    done
  done
done
node scripts/rate-report.mjs "$out"
cat "$out/summary.md"
