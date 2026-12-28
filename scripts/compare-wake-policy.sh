#!/usr/bin/env bash
# Server class first, client class second. Same four CPUs and executable
# across all policies. Keep the scheduler trace out of the timed rotation.
set -euo pipefail
cd "$(dirname "$0")/.."
case ${1:-} in
  '') study=wake-policy ;;
  --workers) study=worker-policy ;;
  *) exit 2 ;;
esac
out=$PWD/artifacts/$study
mkdir "$out"
dotnet build scripts/Placement.cs -c Release -o "$out/tools" -v:q
app=benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
for name in "${!RILL_@}"; do unset "$name"; done
unset DOTNET_PROCESSOR_COUNT DOTNET_gcServer COMPlus_gcServer WIRE_TIMESTAMPS DOTNET_TieredCompilation COMPlus_TieredCompilation
export RILL_GC=server RILL_GC_REPORT=1 RILL_AOT_FINISH_BATCH=1 RILL_GROUP_SLOTS=0
export RILL_WS_IDLE_MS=3000 RILL_WS_PACED_WARMUP=1 RILL_WS_TCPINFO=1 RILL_WS_LANES=1
export RILL_WS_ORDER=paired RILL_WS_COMPLETIONS=fifo
cpus=${FOUR_CPUS:-$(dotnet "$out/tools/Placement.dll" cpus 4)}
[[ $cpus =~ ^[0-9]+,[0-9]+,[0-9]+,[0-9]+$ ]]
IFS=, read -r a b c d <<< "$cpus"
[[ $(printf '%d\n' "$a" "$b" "$c" "$d" | sort -nu | wc -l) == 4 ]]
readelf -d artifacts/peers/librill_wire.so | grep 'NEEDED.*libnettle\.' >/dev/null
export RILL_WS_TIMER_SLACK_NS=1
{
  echo "revision=$(git rev-parse HEAD) cpus=$cpus rounds=3 warm=2 seconds=4"
  echo 'gc=server build=NativeAOT-Speed reuse=1 finish=1 timers=HierarchicalWheel wire=nettle'
  echo "study=$study profiles=server-client paired=1 slack_ns=1 offers=150000,315000 loaded_ns=1000"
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
    scripts/{compare-wake-policy.sh,Placement.cs,trace-handoffs.sh,WakeTrace.cs} \
    benchmarks/Rill.Benchmarks/{RefreshLab,RuntimePeer,ThreadPlacement,HandoffTrace}.cs
} > "$out/manifest.txt"
export RILL_SERVER_CPUS=$cpus RILL_WS_WORKER_CPUS=$cpus RILL_WS_SENDER_CPUS=$cpus RILL_NET_CPUS=$cpus
normal=0
if [[ $study == worker-policy ]]; then normal=1; fi
BLIND_NORMAL=$normal BLIND_RING=0 BLIND_LEVEL=0 BLIND_OUTPUT="$out/blind" FOUR_CPUS="$cpus" bash scripts/blind-baseline.sh --paired-built
sha256sum --check --status "$out/blind/binaries.sha256"
echo "profile,mode,primer,$(dotnet "$app" pressure header)" > "$out/pressure.csv"
keys=profile,mode,engine,run,window
echo "$keys,lane,updates,dispatched,verified,cpu_ns,dispatch_p99_us,p99_us,scheduled_p99_us,dispatch_misses,scheduled_misses,max_dispatch_us,max_scheduled_us,prior_slack_ns,slack_ns,extra_ns,work_ns" > "$out/lanes.csv"
echo "$keys,sockets,updates,sent,received,resent,requests,replies,segments_out,segments_in,retransmits,window_us,buffer_us" > "$out/tcp.csv"
echo "profile,$(dotnet "$app" network header)" > "$out/network.csv"
echo 'profile,mode,engine,run,server_policy,client_policy,workers,clients,main_policy' > "$out/placement.csv"

trial() {
  local run=$1 mode=$2 profile=$3 engine=$4 rate=315000 log="$out/$1-$2-$3-$4"
  local server=${profile%-*} client=${profile#*-}
  local id=$profile,$mode,$engine,$run
  unset RILL_WORKER_SCHED
  if [[ $server == workers ]]; then
    export RILL_SERVER_SCHED=other RILL_WORKER_SCHED=batch
  else
    export RILL_SERVER_SCHED=$server
  fi
  unset RILL_WS_CLIENT_WORK_NS
  if [[ $mode == high-loaded ]]; then export RILL_WS_CLIENT_WORK_NS=1000; fi
  if [[ $mode == low ]]; then rate=150000; fi
  case $mode in
    http|redis) args=(network "$engine" "$mode" 4 4 2 "$run") ;;
    *) args=(pressure "$engine" 4096 4 2 "$run" 4 4 16 16 buffer "$rate" pooled-sleep) ;;
  esac
  echo "Trial $id"
  chrt "--$client" 0 taskset -c "$cpus" dotnet "$app" "${args[@]}" > "$log.row" 2> "$log.log" &
  local pid=$! sampled=0
  sleep 1
  dotnet "$out/tools/Placement.dll" check "$pid" "$cpus" "$profile" "$mode" > "$log.tasks" || sampled=$?
  if ! wait "$pid" || (( sampled )); then cat "$log.log" >&2; exit 1; fi
  awk -v id="$id" '{print id "," $4 "," $5 "," $6 "," $7 "," $8}' "$log.tasks" >> "$out/placement.csv"
  if [[ $engine == match-aot-speed-wheel ]]; then
    grep -qx "RillAot GC=server processors=4" "$log.log"
    grep -qx 'RillAot finish=True timers=HierarchicalWheel' "$log.log"
  fi
  case $mode in
    http|redis) sed "s/^/$profile,/" "$log.row" >> "$out/network.csv"; return ;;
  esac
  id=$id,16
  grep -qx "PRIMED,$((rate/8))" "$log.log"
  sed -n "s/^TCPINFO,/$id,/p" "$log.log" >> "$out/tcp.csv"
  awk -F, -v id="$id" '
    /^SLACK,/{prior[$2]=$3; slack[$2]=$4}
    /^WORK,/{cost[$2]=$4; work[$2]=$5; count[$2]=$3}
    /^LANE,/{
      if ($2 in count && count[$2]!=$3) exit 1
      print id "," substr($0,6) "," prior[$2] "," slack[$2] "," cost[$2]+0 "," work[$2]+0
    }' "$log.log" >> "$out/lanes.csv"
  sed "s/^/$profile,$mode,$((rate/8)),/" "$log.row" >> "$out/pressure.csv"
}
profiles=(batch-batch batch-other other-other other-batch)
peers=(match-aot-speed-wheel match-tokio match-cpp)
modes=(low high http high-loaded redis)
if [[ $study == worker-policy ]]; then
  profiles=(other-other workers-other batch-other)
  peers=(match-aot-speed-wheel)
fi
for run in 1 2 3; do
  for i in "${!modes[@]}"; do
    j=$(((i+2*run-2)%5))
    for k in "${!peers[@]}"; do
      p=$(((k+j+run-1)%${#peers[@]}))
      for l in "${!profiles[@]}"; do
        q=$(((l+p+j+run-1)%${#profiles[@]}))
        trial "$run" "${modes[j]}" "${profiles[q]}" "${peers[p]}"
      done
    done
  done
done
sha256sum --check --status "$out/blind/binaries.sha256"
if [[ $study == wake-policy ]]; then bash scripts/trace-handoffs.sh "$out" "$cpus"; fi
