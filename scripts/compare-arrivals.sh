#!/usr/bin/env bash
# Linux, after the matched build. Keep the server and client CPU sets disjoint.
set -euo pipefail
cd "$(dirname "$0")/.."
app=benchmarks/Rill.Benchmarks/bin/Release/net10.0/Rill.Benchmarks.dll
lab=${1:-arrivals}
[[ $lab == arrivals || $lab == fifo ]] || exit 1
out=artifacts/$lab
if [[ -e $out ]]; then out=$(mktemp -d "$out.XXXXXXXX"); fi
mkdir -p "$out"
echo "Data in $out"
cpus=${FOUR_CPUS:-$(python3 -c 'import os; print(",".join(map(str, sorted(os.sched_getaffinity(0))[:4])))')}
[[ $cpus =~ ^[0-9]+,[0-9]+,[0-9]+,[0-9]+$ ]] || exit 1
IFS=, read -r a b c d <<< "$cpus"
[[ $(printf '%d\n' "$a" "$b" "$c" "$d" | sort -u | wc -l) == 4 ]] || exit 1
export RILL_GC=server RILL_GC_REPORT=1 RILL_AOT_FINISH_BATCH=1
export RILL_WS_IDLE_MS=3000 RILL_WS_ORDER=shuffle RILL_WS_COMPLETIONS=fifo
export RILL_WS_SENDER_CPUS=$a,$b RILL_SERVER_CPUS=$c,$d
unset RILL_WS_WORKER_CPUS RILL_WS_REPLICA_CPUS RILL_NET_CPUS RILL_WS_READ_PROBES
unset RILL_LEAF_US RILL_GROUP_SLOTS DOTNET_PROCESSOR_COUNT
profiles=(rill cpp tokio libuv netty kestrel)
order=(0 1 5 2 4 3)
slots=("${order[@]}")
cases=(saturation fixed batch pooled pooled-batch reserve)
if [[ $lab == fifo ]]; then
  cases=(saturation short wide elastic reserve-short reserve-wide reserve-elastic trace-short trace-wide trace-elastic)
  trace=artifacts/waits/bin/Rill.Benchmarks/release/Rill.Benchmarks.dll
  dotnet build benchmarks/Rill.Benchmarks -c Release -m:1 -p:UseSharedCompilation=false \
    --artifacts-path "$PWD/artifacts/waits" -p:DefineConstants=RILL_SENDER_TRACE%3BRILL_SENDER_WAITS
  echo "scenario,run,lane,phase,gaps,ns,bracket_ns,cpu_ns,runnable_ns,voluntary,involuntary,with_voluntary,with_involuntary" | tee "$out/gaps.csv"
  echo "scenario,run,lane,phase,frequency,ticks,gaps,gap_ticks,max_ticks,onsets,late,longest" | tee "$out/phases.csv"
fi
study=${STUDY:-six}
case $study in
  six) ;;
  client) profiles=(rill); slots=(0) ;;
  *) echo 'Expected STUDY=six or client' >&2; exit 1 ;;
esac
readelf -d artifacts/peers/librill_wire.so | grep 'NEEDED.*libnettle\.' >/dev/null
{
  echo "revision=$(git rev-parse HEAD) study=$study client=$RILL_WS_SENDER_CPUS server=$RILL_SERVER_CPUS rounds=3 warm=2 seconds=4 policy=SCHED_OTHER"
  uname -srmo
  LC_ALL=C lscpu | grep -E '^(Architecture|Vendor ID|Model name|Thread\(s\) per core|Hypervisor vendor|Virtualization type):'
  lscpu -e=CPU,CORE,SOCKET,CACHE
  if [[ -r /sys/fs/cgroup/cpu.max ]]; then cat /sys/fs/cgroup/cpu.max; fi
  dotnet --version
  pkg-config --modversion nettle
  sha256sum "$app" artifacts/peers/{librill_wire.so,aot-speed/RillAot}
  if [[ $lab == fifo ]]; then sha256sum "$trace"; fi
  if [[ $study == six ]]; then
    rustc --version
    g++ -dumpfullversion
    java -version 2>&1
    sha256sum artifacts/peers/{cpp-matched,rust/release/tokio-matched,uv-matched,libnetty_wire.so,netty/Matched*.class} \
      benchmarks/peers/Kestrel/bin/Release/net10.0/Rill.KestrelPeer.dll
  fi
} | tee "$out/manifest.txt"
echo "scenario,profile,$(dotnet "$app" pressure header)" | tee "$out/pressure.csv"
# Rotate both case and peer order. Each server uses a fresh process per row.
for run in 1 2 3; do
  for position in "${!cases[@]}"; do
    if [[ $lab == fifo ]]; then
      # Rotate each trio of FIFO policies. Only the first four cases
      # compare all transports. Keep counter probes out of those runs.
      turn=$position
      if (( position > 0 )); then turn=$((1+(position-1)/3*3+(position-1+run-1)%3)); fi
    else
      turn=$(( (order[position]+2*(run-1))%6 ))
    fi
    scenario=${cases[turn]}
    rate=300000 refill=1 window=16 client=$app pacing=()
    case $scenario in
      saturation) rate=0 ;;
      fixed) ;;
      batch) refill=8 pacing=(batch) ;;
      pooled) pacing=(pooled) ;;
      pooled-batch) refill=8 pacing=(pooled-batch) ;;
      reserve) rate=360000 refill=8 pacing=(pooled-batch) ;;
      short|wide|elastic|reserve-*|trace-*)
        refill=8 pacing=(pooled-batch)
        if [[ $scenario != *short ]]; then window=64; fi
        if [[ $scenario == *elastic ]]; then pacing=(pooled-elastic); fi
        if [[ $scenario == reserve-* ]]; then rate=360000; fi
        if [[ $scenario == trace-* ]]; then client=$trace; fi ;;
    esac
    for slot in "${slots[@]}"; do
      if [[ $lab == fifo ]]; then
        profile=${profiles[(slot+turn+2*(run-1))%${#profiles[@]}]}
        if (( turn >= 4 )) && [[ $profile != rill ]]; then continue; fi
      else
        profile=${profiles[(slot+order[position]+4*(run-1))%${#profiles[@]}]}
      fi
      engine=match-$profile
      if [[ $profile == rill ]]; then engine=match-aot-speed-wheel; fi
      echo "Trial $run $scenario $profile"
      log=$out/$run-$scenario-$profile.log
      if ! chrt --other 0 taskset -c "$RILL_WS_SENDER_CPUS" dotnet "$client" pressure \
        "$engine" 4096 4 2 "$run" 2 2 "$window" "$refill" buffer "$rate" "${pacing[@]}" 2>"$log" \
        | sed "s/^/$scenario,$profile,/" | tee -a "$out/pressure.csv"; then
        cat "$log" >&2
        exit 1
      fi
      if [[ $profile == rill ]]; then
        grep -q '^RillAot GC=server processors=2$' "$log"
        grep -q '^RillAot finish=True timers=HierarchicalWheel$' "$log"
        if grep -q '^READY,' "$log"; then exit 1; fi
      fi
      if [[ $profile == kestrel ]]; then grep -q '^kestrel GC=server ' "$log"; fi
      if [[ $scenario == trace-* ]]; then
        sed -n "s/^GAP,/$scenario,$run,/p" "$log" | tee -a "$out/gaps.csv"
        sed -n "s/^TRACE,/$scenario,$run,/p" "$log" | tee -a "$out/phases.csv"
      elif grep -qE '^(TRACE|GAP),' "$log"; then exit 1; fi
    done
  done
done
if [[ $lab == fifo ]]; then
  node scripts/fifo-report.mjs "$out"
else
  node scripts/arrival-report.mjs "$out"
fi
cat "$out/summary.md"
