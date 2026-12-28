#!/usr/bin/env bash
# Give the server one logical CPU and give the client the other three.
# Compare client capacity at fixed total credit before offering paced work.
set -euo pipefail
cd "$(dirname "$0")/.."
cpus=${FOUR_CPUS:-$(python3 -c 'import os; print(",".join(map(str,sorted(os.sched_getaffinity(0))[:4])))')}
[[ $cpus =~ ^[0-9]+,[0-9]+,[0-9]+,[0-9]+$ ]]
IFS=, read -r a b c d <<< "$cpus"
[[ $(printf '%d\n' "$a" "$b" "$c" "$d" | sort -u | wc -l) == 4 ]]
app=benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
out=artifacts/one-worker
if [[ -e $out ]]; then out=$(mktemp -d "$out.XXXXXXXX"); fi
mkdir -p "$out"
echo "Data in $out"
readelf -d artifacts/peers/librill_wire.so | grep 'NEEDED.*libnettle\.' >/dev/null
unset RILL_WS_WORKER_CPUS RILL_NET_CPUS RILL_WS_REPLICA_CPUS RILL_WS_READ_PROBES RILL_WS_GC RILL_WS_DRIVER
unset RILL_WS_TCPINFO RILL_LEAF_US RILL_GROUP_SLOTS RILL_WS_VERIFIER_CPUS
# Server GC needs two processors visible to .NET even on a single CPU.
# Every server thread's actual OS affinity is checked at both endpoints.
export RILL_GC=server RILL_GC_REPORT=1 DOTNET_PROCESSOR_COUNT=2 RILL_AOT_FINISH_BATCH=1
export RILL_WS_ORDER=shuffle RILL_WS_COMPLETIONS=fifo RILL_WS_IDLE_MS=3000
export RILL_SERVER_CPUS=$d RILL_WS_ISOLATED_CPU=$d RILL_WS_PACED_WARMUP=1
{
  echo "revision=$(git rev-parse HEAD) client=$a,$b,$c server=$d rounds=3 warm=2 seconds=4 policy=SCHED_OTHER"
  echo 'gc=server processors=2 build=NativeAOT-Speed reuse=1 finish=1 timers=HierarchicalWheel wire=nettle'
  echo 'sessions=4096 credit=48 idle_ms=3000 slack_ns=1 loaded_ns=1000'
  uname -srmo
  LC_ALL=C lscpu | grep -E '^(Architecture|Vendor ID|Model name|Thread\(s\) per core|Hypervisor vendor|Virtualization type):'
  lscpu -e=CPU,CORE,SOCKET,CACHE
  if [[ -r /sys/fs/cgroup/cpu.max ]]; then cat /sys/fs/cgroup/cpu.max; fi
  dotnet --version
  dotnet --list-runtimes | awk '/^Microsoft.NETCore.App / {print $1,$2}'
  rustc --version
  g++ -dumpfullversion
  pkg-config --modversion nettle
  sha256sum "$app" "${app%/*}/Rill.dll" artifacts/peers/{librill_wire.so,aot-speed/RillAot,cpp-matched,rust/release/tokio-matched} \
    scripts/compare-one-worker.sh benchmarks/Rill.Benchmarks/{RefreshLab,RunQueue,RuntimePeer}.cs
} > "$out/manifest.txt"
echo "mode,primer,$(dotnet "$app" pressure header)" > "$out/pressure.csv"
echo 'mode,engine,run,lane,updates,dispatched,verified,cpu_ns,dispatch_p99_us,p99_us,scheduled_p99_us,dispatch_misses,scheduled_misses,max_dispatch_us,max_scheduled_us,prior_slack_ns,slack_ns,extra_ns,work_ns' > "$out/lanes.csv"
echo 'mode,engine,run,side,server_cpu,start_tasks,end_tasks,common_tasks,cpu_ns,delay_ns,slices,busiest_ns,busiest_delay_ns' > "$out/tasks.csv"

trial() {
  local mode=$1 engine=$2 run=$3 senders=3 rate=0 refill=1
  local log=$out/$run-$mode-$engine.log
  local -a pace=()
  export RILL_WS_SENDER_CPUS=$a,$b,$c
  unset RILL_WS_LANES RILL_WS_TIMER_SLACK_NS RILL_WS_CLIENT_WORK_NS
  case $mode in
    two) senders=2; export RILL_WS_SENDER_CPUS=$a,$b ;;
    three) ;;
    r*|x*)
      rate=$((${mode:1}*1000))
      refill=16
      pace=(pooled-sleep)
      export RILL_WS_LANES=1 RILL_WS_TIMER_SLACK_NS=1
      if [[ $mode == x* ]]; then export RILL_WS_CLIENT_WORK_NS=1000; fi ;;
    *) exit 2 ;;
  esac
  echo "Trial $run $mode $engine"
  if ! chrt --other 0 taskset -c "$a,$b,$c" dotnet "$app" pressure "$engine" 4096 4 2 "$run" \
      1 "$senders" "$((48/senders))" "$refill" buffer "$rate" "${pace[@]}" > "$log.row" 2> "$log"; then
    cat "$log" >&2
    exit 1
  fi
  if [[ $engine == match-aot-speed-wheel ]]; then
    grep -qx 'RillAot GC=server processors=2' "$log"
    grep -qx 'RillAot finish=True timers=HierarchicalWheel' "$log"
  fi
  local primer
  primer=$(awk -F, '/^PRIMED,/{n++;p=$2} END{if(n>1)exit 1;print p+0}' "$log")
  [[ $primer == $((rate/8)) && $(grep -c '^RUNQUEUE,' "$log") == 2 ]]
  sed -n "s/^RUNQUEUE,/$mode,$engine,$run,/p" "$log" >> "$out/tasks.csv"
  awk -F, -v id="$mode,$engine,$run" '
    /^SLACK,/{prior[$2]=$3; slack[$2]=$4}
    /^WORK,/{cost[$2]=$4; work[$2]=$5; count[$2]=$3}
    /^LANE,/{
      if ($2 in count && count[$2]!=$3) exit 1
      print id "," substr($0,6) "," prior[$2] "," slack[$2] "," cost[$2]+0 "," work[$2]+0
    }' "$log" >> "$out/lanes.csv"
  sed "s/^/$mode,$primer,/" "$log.row" >> "$out/pressure.csv"
}
# Rotate each profile through all three server positions. Interleave extra
# CPU work and normal offers. No trial inherits another trial's backlog.
engines=(match-aot-speed-wheel match-tokio match-cpp)
modes=(three r90 x120 r60 two r120 x90 r150)
for run in 1 2 3; do
  for ((i=0;i<8;i++)); do
    j=$(((i+3*(run-1))%8))
    for k in 0 1 2; do
      trial "${modes[j]}" "${engines[(j+run-1+k)%3]}" "$run"
    done
  done
done
echo "Finished $out"
