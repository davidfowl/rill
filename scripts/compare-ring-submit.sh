#!/usr/bin/env bash
# Use the same AOT binary across all timed Rill trials. Run either the
# submission study or the private epoll study. Never time the probes here.
set -euo pipefail
cd "$(dirname "$0")/.."
root=$PWD
case ${1:-} in
  '') study=ring-submit; profiles=(epoll ring batch tokio cpp)
      sources=(artifacts/ring-probe/artifacts/peers/aot-speed/RillAot src/Rill/{UringPoll,PollRing}.cs)
      export BLIND_RING=1 BLIND_LEVEL=0 ;;
  --epoll) study=edge-prefix; profiles=(level edge-prefix short short-prefix tokio cpp)
      sources=(src/Rill/{Poller,Scheduler,Transport}.cs scripts/profile-prefix.sh)
      export BLIND_LEVEL=1 BLIND_RING=0 ;;
  *) exit 2 ;;
esac
out=$root/artifacts/$study
mkdir "$out"
app=benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
for name in "${!RILL_@}"; do unset "$name"; done
unset DOTNET_PROCESSOR_COUNT DOTNET_gcServer COMPlus_gcServer WIRE_TIMESTAMPS DOTNET_TieredCompilation COMPlus_TieredCompilation
rounds=3
export RILL_GC=server RILL_GC_REPORT=1 RILL_AOT_FINISH_BATCH=1 RILL_GROUP_SLOTS=0
export RILL_WS_IDLE_MS=3000 RILL_WS_PACED_WARMUP=1 RILL_WS_TCPINFO=1 RILL_WS_LANES=1
export RILL_WS_ORDER=paired RILL_WS_COMPLETIONS=fifo
cpus=${FOUR_CPUS:-$(python3 -c 'import os; print(",".join(map(str,sorted(os.sched_getaffinity(0))[:4])))')}
[[ $cpus =~ ^[0-9]+,[0-9]+,[0-9]+,[0-9]+$ ]]
IFS=, read -r a b c d <<< "$cpus"
[[ $(printf '%d\n' "$a" "$b" "$c" "$d" | sort -nu | wc -l) == 4 ]]
readelf -d artifacts/peers/librill_wire.so | grep 'NEEDED.*libnettle\.' >/dev/null
export RILL_WS_TIMER_SLACK_NS=1
{
  echo "revision=$(git rev-parse HEAD) cpus=$cpus rounds=$rounds warm=2 seconds=4"
  echo 'gc=server build=NativeAOT-Speed reuse=1 finish=1 timers=HierarchicalWheel wire=nettle'
  echo "sessions=4096 policy=batch paired=1 slack_ns=1 offers=150000,315000 loaded_ns=1000"
  if [[ $study == edge-prefix ]]; then echo 'study=edge-prefix'; fi
  uname -srmo
  LC_ALL=C lscpu | grep -E '^(Architecture|Vendor ID|Model name|Thread\(s\) per core|Hypervisor vendor|Virtualization type):'
  lscpu -e=CPU,CORE,SOCKET,CACHE
  if [[ -r /sys/fs/cgroup/cpu.max ]]; then cat /sys/fs/cgroup/cpu.max; fi
  dotnet --version
  dotnet --list-runtimes | awk '/^Microsoft.NETCore.App / {print $1,$2}'
  rustc --version
  g++ -dumpfullversion
  pkg-config --modversion nettle
  sha256sum "$app" "${app%/*}/Rill.dll" artifacts/peers/{librill_wire.so,http.bin,redis.bin,aot-speed/RillAot,cpp-matched,rust/release/tokio-matched} \
    scripts/compare-ring-submit.sh "${sources[@]}" benchmarks/Rill.Benchmarks/RefreshLab.cs
} > "$out/manifest.txt"
export RILL_SERVER_CPUS=$cpus RILL_WS_WORKER_CPUS=$cpus RILL_WS_SENDER_CPUS=$cpus RILL_NET_CPUS=$cpus
BLIND_OUTPUT="$out/blind" FOUR_CPUS="$cpus" bash scripts/blind-baseline.sh --paired-built
sha256sum --check --status "$out/blind/binaries.sha256"
echo "profile,mode,primer,$(dotnet "$app" pressure header)" > "$out/pressure.csv"
keys=profile,mode,engine,run,window
echo "$keys,lane,updates,dispatched,verified,cpu_ns,dispatch_p99_us,p99_us,scheduled_p99_us,dispatch_misses,scheduled_misses,max_dispatch_us,max_scheduled_us,prior_slack_ns,slack_ns,extra_ns,work_ns" > "$out/lanes.csv"
echo "$keys,sockets,updates,sent,received,resent,requests,replies,segments_out,segments_in,retransmits,window_us,buffer_us" > "$out/tcp.csv"
for kind in network resident; do
  echo "profile,$(dotnet "$app" "$kind" header)" > "$out/$kind.csv"
done
if [[ $study == ring-submit ]]; then
  echo "profile,reads,enters,waits,groups,largest" > "$out/counts.csv"
fi
trial() {
  local run=$1 mode=$2 profile=$3 engine=match-aot-speed-wheel rate=315000 dir=$root file=pressure
  local log=$out/$run-$mode-$profile.log
  unset RILL_WS_CLIENT_WORK_NS RILL_AOT_IO RILL_POLL_TRIAL
  case $profile in
    tokio|cpp) engine=match-$profile ;;
    level|edge-prefix|short|short-prefix) export RILL_POLL_TRIAL=$profile ;;
    *) export RILL_AOT_IO=$profile ;;
  esac
  if [[ $mode == *-loaded ]]; then export RILL_WS_CLIENT_WORK_NS=1000; fi
  if [[ $mode == low* ]]; then rate=150000; fi
  if [[ $mode == probe ]]; then dir=$root/artifacts/ring-probe; fi
  local id=$profile,$mode,$engine,$run,16
  case $mode in
    http|redis) file=network; args=(network "$engine" "$mode" 4 4 2 "$run") ;;
    idle) file=resident; args=(runtime "$engine" resident-timed 4 1 1 "$run") ;;
    *) args=(pressure "$engine" 4096 4 2 "$run" 4 4 16 16 buffer "$rate" pooled-sleep) ;;
  esac
  echo "Trial $id"
  if ! (cd "$dir" && chrt --batch 0 taskset -c "$cpus" dotnet "$root/$app" "${args[@]}") > "$log.row" 2> "$log"; then
    cat "$log" >&2
    exit 1
  fi
  if [[ $engine == match-aot-speed-wheel ]]; then
    grep -qx "RillAot GC=server processors=4" "$log"
    grep -qx 'RillAot finish=True timers=HierarchicalWheel' "$log"
    if [[ $study == edge-prefix ]]; then grep -qx "RillAot poll=$profile" "$log"
    else grep -qx "RillAot io=$profile" "$log"; fi
  fi
  if [[ $mode == probe ]]; then
    [[ $(grep -c '^RING,' "$log") == 4 ]]
    sed -n "s/^RING,/$profile,/p" "$log" >> "$out/counts.csv"
    return
  fi
  if grep -q '^RING,' "$log"; then exit 1; fi
  if [[ $file != pressure ]]; then
    sed "s/^/$profile,/" "$log.row" >> "$out/$file.csv"
    return
  fi
  grep -qx "PRIMED,$((rate/8))" "$log"
  sed -n "s/^TCPINFO,/$id,/p" "$log" >> "$out/tcp.csv"
  awk -F, -v id="$id" '
    /^SLACK,/{prior[$2]=$3; slack[$2]=$4}
    /^WORK,/{cost[$2]=$4; work[$2]=$5; count[$2]=$3}
    /^LANE,/{
      if ($2 in count && count[$2]!=$3) exit 1
      print id "," substr($0,6) "," prior[$2] "," slack[$2] "," cost[$2]+0 "," work[$2]+0
    }' "$log" >> "$out/lanes.csv"
  sed "s/^/$profile,$mode,$((rate/8)),/" "$log.row" >> "$out/pressure.csv"
}
modes=(low high http low-loaded high-loaded redis idle)
for run in 1 2 3; do
  for i in {0..6}; do
    j=$(((i+2*run-2)%7))
    for k in "${!profiles[@]}"; do
      trial "$run" "${modes[j]}" "${profiles[(k+j+2*run-2)%${#profiles[@]}]}"
    done
  done
done
sha256sum --check --status "$out/blind/binaries.sha256"
if [[ $study == ring-submit ]]; then
  for profile in ring batch; do trial 1 probe "$profile"; done
else
  bash scripts/profile-prefix.sh "$out" "$cpus"
fi
