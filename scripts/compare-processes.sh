#!/usr/bin/env bash
# Linux. Build all six matched peers and the optimized Rill server first.
# Use one client process, four distinct CPUs and one worker per CPU.
set -euo pipefail
cd "$(dirname "$0")/.."
cpus=${FOUR_CPUS:-$(python3 -c 'import os; print(",".join(map(str, sorted(os.sched_getaffinity(0))[:4])))')}
[[ $cpus =~ ^[0-9]+,[0-9]+,[0-9]+,[0-9]+$ ]]
[[ $(tr , '\n' <<< "$cpus" | sort -nu | wc -l) == 4 ]]
app=benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
out=artifacts/process-placement
if [[ -e $out ]]; then out=$(mktemp -d "$out.XXXXXXXX"); fi
mkdir -p "$out"
echo "Data in $out"
readelf -d artifacts/peers/librill_wire.so | grep 'NEEDED.*libnettle\.' >/dev/null
unset DOTNET_PROCESSOR_COUNT RILL_WS_DRIVER RILL_WS_GC RILL_WS_TCPINFO RILL_WS_READ_PROBES
unset RILL_WS_VERIFIER_CPUS RILL_WS_IDLE_PROBE RILL_HTTP_OFFSET RILL_HTTP_SOURCE RILL_TRACE_NETWORK
export RILL_GC=server RILL_GC_REPORT=1 RILL_AOT_FINISH_BATCH=1 RILL_GROUP_SLOTS=0
export RILL_WS_ORDER=paired RILL_WS_COMPLETIONS=fifo RILL_WS_SENDER_CPUS=$cpus
export RILL_WS_IDLE_MS=3000 RILL_WS_PACED_WARMUP=1
{
  echo "revision=$(git rev-parse HEAD) cpus=$cpus rounds=3 warm=2 seconds=4 policy=SCHED_BATCH"
  echo 'workers=4 senders=4 sessions=4096 offer=315000 group=16 slack_ns=1 extra_ns=1000'
  echo 'gc=server build=NativeAOT-Speed reuse=1 finish=1 timers=HierarchicalWheel wire=nettle'
  uname -srmo
  LC_ALL=C lscpu | grep -E '^(Architecture|Vendor ID|Model name|Thread\(s\) per core|Hypervisor vendor|Virtualization type):'
  lscpu -e=CPU,CORE,SOCKET,CACHE
  if [[ -r /sys/fs/cgroup/cpu.max ]]; then cat /sys/fs/cgroup/cpu.max; fi
  dotnet --version
  dotnet --list-runtimes | awk '/^Microsoft.NETCore.App / {print $1,$2}'
  rustc --version
  g++ -dumpfullversion
  java -version 2>&1
  pkg-config --modversion nettle
  if [[ -n ${UV_SOURCE:-} ]]; then
    grep -E '^#define UV_VERSION_(MAJOR|MINOR|PATCH) ' "$UV_SOURCE/include/uv/version.h"
    (cd "$UV_SOURCE" && sha256sum libuv.a)
  else echo "libuv $(pkg-config --modversion libuv)"; fi
  sha256sum "$app" "${app%/*}/Rill.dll" benchmarks/peers/Kestrel/bin/Release/net11.0/Rill.KestrelPeer.dll \
    artifacts/peers/{librill_wire.so,http.bin,redis.bin,aot-speed/RillAot,cpp-matched,rust/release/tokio-matched,uv-matched,libnetty_wire.so,netty/Matched*.class,netty/*.jar} \
    scripts/compare-processes.sh benchmarks/Rill.Benchmarks/{RefreshLab,RuntimePeer,RuntimeHosts}.cs
} > "$out/manifest.txt"
for kind in network pressure resident; do
  echo "deployment,mode,$(dotnet "$app" "$kind" header)" > "$out/$kind.csv"
done
echo 'deployment,mode,engine,run,replicas,admission_us,primer' > "$out/setup.csv"
echo 'deployment,mode,engine,run,lane,updates,dispatched,verified,cpu_ns,dispatch_p99_us,p99_us,scheduled_p99_us,dispatch_misses,scheduled_misses,max_dispatch_us,max_scheduled_us,prior_slack_ns,slack_ns,extra_ns,work_ns' > "$out/lanes.csv"

trial() {
  local deployment=$1 engine=$2 mode=$3 r=$4 suffix='' expected=1 kind
  local log=$out/$r-$deployment-$mode-$engine.log
  local -a args
  unset RILL_WS_LANES RILL_WS_TIMER_SLACK_NS RILL_WS_CLIENT_WORK_NS
  unset RILL_SERVER_CPUS RILL_WS_WORKER_CPUS RILL_NET_CPUS RILL_WS_REPLICA_CPUS RILL_REPLICA_CPUS
  if [[ $deployment == replicas ]]; then
    export RILL_WS_REPLICA_CPUS=$cpus RILL_REPLICA_CPUS=$cpus
    suffix=-shards expected=4
  else
    export RILL_SERVER_CPUS=$cpus RILL_WS_WORKER_CPUS=$cpus RILL_NET_CPUS=$cpus
  fi
  case $mode in
    scheduled|loaded)
      export RILL_WS_LANES=1 RILL_WS_TIMER_SLACK_NS=1
      if [[ $mode == loaded ]]; then export RILL_WS_CLIENT_WORK_NS=1000; fi
      kind=pressure
      args=("pressure$suffix" "$engine" 4096 4 2 "$r" 4 4 16 16 buffer 315000 pooled-sleep) ;;
    saturated)
      kind=pressure
      args=("pressure$suffix" "$engine" 4096 4 2 "$r" 4 4 16 1 buffer 0) ;;
    http|redis)
      kind=network
      args=("network$suffix" "$engine" "$mode" 4 4 2 "$r") ;;
    idle)
      kind=resident
      args=("runtime$suffix" "$engine" resident-timed 4 1 1 "$r") ;;
  esac
  echo "Trial $r $mode $deployment $engine"
  if ! chrt --batch 0 taskset -c "$cpus" dotnet "$app" "${args[@]}" >"$log.row" 2>"$log"; then
    cat "$log" >&2
    exit 1
  fi
  if [[ $engine == match-aot-speed-wheel ]]; then
    [[ $(grep -c '^RillAot GC=server ' "$log") == "$expected" ]]
    [[ $(grep -cx 'RillAot finish=True timers=HierarchicalWheel' "$log") == "$expected" ]]
  elif [[ $engine == match-kestrel ]]; then
    [[ $(grep -c '^kestrel GC=server ' "$log") == "$expected" ]]
  fi
  if [[ $deployment == replicas ]]; then
    [[ $(awk -F, '/^REPLICA,/{print $2}' "$log" | paste -sd, -) == "$cpus" ]]
  fi
  awk -F, -v id="$deployment,$mode,$engine,$r" '
    /^REPLICA,/{n++}
    /^ADMISSION_US,/{us=$2}
    /^PRIMED,/{p=$2}
    END{print id "," n+0 "," us "," p+0}' "$log" >>"$out/setup.csv"
  awk -F, -v id="$deployment,$mode,$engine,$r" '
    /^SLACK,/{prior[$2]=$3; slack[$2]=$4}
    /^WORK,/{cost[$2]=$4; work[$2]=$5; count[$2]=$3}
    /^LANE,/{
      if ($2 in count && count[$2]!=$3) exit 1
      print id "," substr($0,6) "," prior[$2] "," slack[$2] "," cost[$2]+0 "," work[$2]+0
    }' "$log" >>"$out/lanes.csv"
  sed "s/^/$deployment,$mode,/" "$log.row" >>"$out/$kind.csv"
}

# Interleave one single-process control after each pair of replicas. Each
# profile takes three different positions and the starting workload rotates.
peers=(match-aot-speed-wheel match-tokio match-cpp match-libuv match-netty match-kestrel)
modes=(scheduled http loaded redis saturated idle)
for r in 1 2 3; do
  for ((i=0; i<6; i++)); do
    mode=${modes[(i+2*r-2)%6]}
    n=0
    for pos in 0 1 5 2 4 3; do
      trial replicas "${peers[(pos+4*r-4+i)%6]}" "$mode" "$r"
      if ((n%2)); then trial single "${peers[(n/2+r-1+i)%3]}" "$mode" "$r"; fi
      n=$((n+1))
    done
  done
done
echo "Finished measurements in $out"
