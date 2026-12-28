#!/usr/bin/env bash
# After the Nettle shared build and speed-optimized Native AOT publish.
set -euo pipefail
cd "$(dirname "$0")/.."
cpus=${FOUR_CPUS:-$(python3 -c 'import os; print(",".join(map(str,sorted(os.sched_getaffinity(0))[:4])))')}
[[ $cpus =~ ^[0-9]+,[0-9]+,[0-9]+,[0-9]+$ ]]
IFS=, read -r a b c d <<< "$cpus"
[[ $(printf '%d\n' "$a" "$b" "$c" "$d" | sort -u | wc -l) == 4 ]]
app=benchmarks/Rill.Benchmarks/bin/Release/net10.0/Rill.Benchmarks.dll
study=${1:-verification}
case $study in
  verification) client=$a,$b workers=2 policy=other ;;
  ownership) client=$cpus workers=4 policy=batch ;;
  *) echo "Expected verification or ownership" >&2; exit 1 ;;
esac
out=artifacts/$study
if [[ -e $out ]]; then out=$(mktemp -d "$out.XXXXXXXX"); fi
mkdir -p "$out"
echo "Data in $out"
export RILL_GC=server RILL_GC_REPORT=1 RILL_AOT_FINISH_BATCH=1 RILL_WS_PACED_WARMUP=1
export RILL_WS_IDLE_MS=3000 RILL_WS_COMPLETIONS=fifo RILL_WS_ORDER=shuffle RILL_SERVER_CPUS=$c,$d
unset RILL_WS_WORKER_CPUS RILL_WS_REPLICA_CPUS RILL_NET_CPUS RILL_WS_READ_PROBES DOTNET_PROCESSOR_COUNT
if [[ $study == ownership ]]; then
  export RILL_WS_SENDER_CPUS=$cpus RILL_WS_WORKER_CPUS=$cpus RILL_SERVER_CPUS=$cpus
  unset RILL_WS_VERIFIER_CPUS
fi
readelf -d artifacts/peers/librill_wire.so | grep 'NEEDED.*libnettle\.' >/dev/null
{
  echo "revision=$(git rev-parse HEAD) client=$client server=$RILL_SERVER_CPUS workers=$workers rounds=3 warm=2 seconds=4"
  uname -srmo
  LC_ALL=C lscpu | grep -E '^(Architecture|Vendor ID|Model name|Thread\(s\) per core|Hypervisor vendor|Virtualization type):'
  lscpu -e=CPU,CORE,SOCKET,CACHE
  if [[ -r /sys/fs/cgroup/cpu.max ]]; then cat /sys/fs/cgroup/cpu.max; fi
  dotnet --version
  pkg-config --modversion nettle
  rustc --version
  g++ -dumpfullversion
  java -version 2>&1
  sha256sum "$app" artifacts/peers/{librill_wire.so,aot-speed/RillAot,cpp-matched,rust/release/tokio-matched,uv-matched,libnetty_wire.so,netty/Matched*.class} \
    benchmarks/peers/Kestrel/bin/Release/net10.0/Rill.KestrelPeer.dll
} | tee "$out/manifest.txt"
echo "scenario,profile,$(dotnet "$app" pressure header)" | tee "$out/pressure.csv"
if [[ $study == verification ]]; then
  echo "scenario,profile,run,updates,posted,return_p99_us,after_write_p99_us,peak,waits,wait_ns,longest_wait_ns,writer_cpu_ns,reader_cpu_ns,write_ns,write_p99_us,write_max_us,return_miss_500us" | tee "$out/split.csv"
  cases=(batch low elastic split burst grouped reserve)
else
  cases=(paired315 shuffle360 paired300 shuffle315 paired360 shuffle300)
fi
# Three independent processes per cell. Rotate order within each scenario.
profiles=(rill cpp tokio libuv netty kestrel)
for run in 1 2 3; do
  for i in "${!cases[@]}"; do
    which=$(( (i + (run-1)*2) % ${#cases[@]} ))
    scenario=${cases[which]}
    count=6 rate=300000 window=256 refill=1 pacing=split
    case $scenario in
      low) rate=120000 count=1 ;;
      split) count=3 ;;
      grouped) refill=16 count=1 ;;
      burst) rate=360000 count=3 ;;
      batch) rate=315000 pacing=pooled-batch window=16 refill=8 ;;
      elastic) rate=315000 pacing=pooled-elastic refill=8 ;;
      reserve) rate=360000 pacing=pooled-elastic refill=8 ;;
      paired*|shuffle*)
        export RILL_WS_ORDER=${scenario%???}
        rate=$(( ${scenario: -3} * 1000 ))
        count=3 window=16 pacing=fixed ;;
    esac
    mode=("$pacing")
    if [[ $pacing == fixed ]]; then
      senders=4
      mode=()
    elif [[ $pacing == split ]]; then
      senders=1
      export RILL_WS_SENDER_CPUS=$a RILL_WS_VERIFIER_CPUS=$b
    else
      senders=2
      export RILL_WS_SENDER_CPUS=$a,$b
      unset RILL_WS_VERIFIER_CPUS
    fi
    for ((j=0; j<count; j++)); do
      profile=${profiles[(j+run-1+which)%count]}
      engine=match-$profile
      if [[ $profile == rill ]]; then engine=match-aot-speed-wheel; fi
      log=$out/$run-$scenario-$profile.log
      echo "Trial $run $scenario $profile"
      if ! chrt --"$policy" 0 taskset -c "$client" dotnet "$app" pressure "$engine" 4096 4 2 "$run" "$workers" "$senders" "$window" "$refill" buffer "$rate" "${mode[@]}" \
        >"$log.row" 2>"$log"; then cat "$log"; exit 1; fi
      grep -qx "PRIMED,$((rate/8))" "$log"
      if [[ $profile == rill ]]; then
        grep -qx "RillAot GC=server processors=$workers" "$log"
        grep -qx 'RillAot finish=True timers=HierarchicalWheel' "$log"
      fi
      if [[ $profile == kestrel ]]; then grep -q '^kestrel GC=server ' "$log"; fi
      if [[ $pacing == split ]]; then
        [[ $(grep -c '^SPLIT,' "$log") == 1 ]]
        sed -n "s/^SPLIT,/$scenario,$profile,$run,/p" "$log" | tee -a "$out/split.csv"
      fi
      sed "s/^/$scenario,$profile,/" "$log.row" | tee -a "$out/pressure.csv"
    done
  done
done
if [[ $study == verification ]]; then
  node scripts/verification-report.mjs "$out"
  cat "$out/summary.md"
fi
