#!/usr/bin/env bash
# Linux, after the matched build. Keep the server and client CPU sets disjoint.
set -euo pipefail
cd "$(dirname "$0")/.."
app=benchmarks/Rill.Benchmarks/bin/Release/net10.0/Rill.Benchmarks.dll
out=artifacts/arrivals
if [[ -e $out ]]; then out=$(mktemp -d artifacts/arrivals.XXXXXXXX); fi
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
  for position in 0 1 2 3 4 5; do
    scenario=${cases[(order[position]+2*(run-1))%6]}
    rate=300000 refill=1 pacing=()
    case $scenario in
      saturation) rate=0 ;;
      fixed) ;;
      batch) refill=8 pacing=(batch) ;;
      pooled) pacing=(pooled) ;;
      pooled-batch) refill=8 pacing=(pooled-batch) ;;
      reserve) rate=360000 refill=8 pacing=(pooled-batch) ;;
    esac
    for slot in "${slots[@]}"; do
      profile=${profiles[(slot+order[position]+4*(run-1))%${#profiles[@]}]}
      engine=match-$profile
      if [[ $profile == rill ]]; then engine=match-aot-speed-wheel; fi
      echo "Trial $run $scenario $profile"
      log=$out/$run-$scenario-$profile.log
      if ! chrt --other 0 taskset -c "$RILL_WS_SENDER_CPUS" dotnet "$app" pressure \
        "$engine" 4096 4 2 "$run" 2 2 16 "$refill" buffer "$rate" "${pacing[@]}" 2>"$log" \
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
    done
  done
done
node scripts/arrival-report.mjs "$out"
cat "$out/summary.md"
