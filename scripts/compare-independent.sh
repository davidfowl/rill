#!/usr/bin/env bash
# Four sender/worker pairs. Rotate client verification on a fixed arrival clock.
set -euo pipefail
cd "$(dirname "$0")/.."
profile=${1:?expected probe or plain}
[[ $profile == probe || $profile == plain ]]
cpus=${FOUR_CPUS:-$(python3 -c 'import os; print(",".join(map(str,sorted(os.sched_getaffinity(0))[:4])))')}
[[ $cpus =~ ^[0-9]+,[0-9]+,[0-9]+,[0-9]+$ ]]
IFS=, read -r a b c d <<< "$cpus"
[[ $(printf '%d\n' "$a" "$b" "$c" "$d" | sort -nu | wc -l) == 4 ]]
app=benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
out=artifacts/independent-$profile
if [[ -e $out ]]; then out=$(mktemp -d "$out.XXXXXXXX"); fi
mkdir -p "$out"
echo "Data in $out"
readelf -d artifacts/peers/librill_wire.so | grep 'NEEDED.*libnettle\.' >/dev/null
unset RILL_NET_CPUS RILL_WS_REPLICA_CPUS RILL_WS_READ_PROBES RILL_WS_GC RILL_WS_DRIVER
unset RILL_WS_TCPINFO RILL_LEAF_US RILL_GROUP_SLOTS RILL_WS_VERIFIER_CPUS RILL_POLL_TRIAL
export RILL_GC=server RILL_GC_REPORT=1 RILL_AOT_FINISH_BATCH=1 RILL_WS_IDLE_MS=3000 RILL_WS_PACED_WARMUP=1
unset RILL_WS_CLIENT_WORK_NS DOTNET_PROCESSOR_COUNT RILL_WS_ISOLATED_CPU
export RILL_WS_TIMER_SLACK_NS=1 RILL_WS_LANES=1 RILL_WS_ORDER=paired
export RILL_SERVER_CPUS=$cpus RILL_WS_WORKER_CPUS=$cpus RILL_WS_SENDER_CPUS=$cpus
stage=.
if [[ $profile == probe ]]; then
  # Diagnostic only. Keep the optimized server and generator untouched.
  case $(uname -m) in
    aarch64) rid=linux-arm64 ;;
    x86_64) rid=linux-x64 ;;
    *) exit 2 ;;
  esac
  stage=$out/stage
  mkdir -p "$stage/artifacts/peers"
  ln -s "$PWD"/artifacts/peers/{librill_wire.so,http.bin,redis.bin} "$stage/artifacts/peers/"
  dotnet publish benchmarks/peers/RillAot -c Release -r "$rid" -m:1 \
    -p:CppCompilerAndLinker=gcc -p:UseSharedCompilation=false -p:OptimizationPreference=Speed \
    -p:DefineConstants=RILL_REUSE_OUTPUT%3BRILL_DELAY_REPLY --artifacts-path "$PWD/$out/aot" \
    -o "$stage/artifacts/peers/aot-speed"
  dotnet build benchmarks/Rill.Benchmarks -c Release -m:1 -p:UseSharedCompilation=false \
    -p:DefineConstants=RILL_DELAY_REPLY --artifacts-path "$PWD/$out/client"
  app=$out/client/bin/Rill.Benchmarks/release/Rill.Benchmarks.dll
fi
{
  echo "revision=$(git rev-parse HEAD) profile=$profile cpus=$cpus rounds=3 warm=2 seconds=4"
  echo 'gc=server build=NativeAOT-Speed reuse=1 finish=1 timers=HierarchicalWheel wire=nettle'
  echo 'sessions=4096 paired=4 policy=batch window=16 idle_ms=3000 slack_ns=1'
  uname -srmo
  LC_ALL=C lscpu | grep -E '^(Architecture|Vendor ID|Model name|Thread\(s\) per core|Hypervisor vendor|Virtualization type):'
  lscpu -e=CPU,CORE,SOCKET,CACHE
  if [[ -r /sys/fs/cgroup/cpu.max ]]; then cat /sys/fs/cgroup/cpu.max; fi
  dotnet --version
  dotnet --list-runtimes | awk '/^Microsoft.NETCore.App / {print $1,$2}'
  rustc --version
  g++ -dumpfullversion
  pkg-config --modversion nettle
  sha256sum "$app" "${app%/*}/Rill.dll" "$stage/artifacts/peers/aot-speed/RillAot" artifacts/peers/librill_wire.so \
    scripts/compare-independent.sh benchmarks/Rill.Benchmarks/{ArrivalBatch,RefreshLab,Peer,MatchedProtocol}.cs
  if [[ $profile == plain ]]; then sha256sum artifacts/peers/{cpp-matched,rust/release/tokio-matched}; fi
} > "$out/manifest.txt"
echo "profile,mode,primer,held,released,$(dotnet "$app" pressure header)" > "$out/pressure.csv"
keys=profile,mode,engine,run,refill,completions
echo "$keys,lane,updates,dispatched,verified,cpu_ns,dispatch_p99_us,p99_us,scheduled_p99_us,dispatch_misses,scheduled_misses,max_dispatch_us,max_scheduled_us,prior_slack_ns,slack_ns,extra_ns,work_ns" > "$out/lanes.csv"
driver=$PWD/$app

trial() {
  local run=$1 mode=$2 engine=$3 order=$4 refill=8 rate=315000
  export RILL_WS_DELAY=0 RILL_WS_CLIENT_WORK_NS=0 RILL_WS_COMPLETIONS=$order
  if [[ $mode == low* ]]; then rate=150000; fi
  if [[ $mode == *-delay ]]; then export RILL_WS_DELAY=1; fi
  if [[ $mode == *-loaded ]]; then export RILL_WS_CLIENT_WORK_NS=1000; fi
  if [[ $order == full ]]; then refill=16; export RILL_WS_COMPLETIONS=fifo; fi
  local log=$out/$run-$mode-$engine-$order.log id=$profile,$mode,$engine,$run,$refill,$RILL_WS_COMPLETIONS
  echo "Trial $id"
  if ! (cd "$stage" && chrt --batch 0 taskset -c "$cpus" dotnet "$driver" pressure "$engine" 4096 4 2 "$run" \
      4 4 16 "$refill" buffer "$rate" pooled-sleep) > "$log.row" 2> "$log"; then
    cat "$log" >&2
    exit 1
  fi
  if [[ $engine == match-aot-speed-wheel ]]; then
    grep -q '^RillAot GC=server ' "$log"
    grep -qx 'RillAot finish=True timers=HierarchicalWheel' "$log"
  fi
  local primer
  primer=$(awk -F, '/^PRIMED,/{n++;p=$2} END{if(n>1)exit 1;print p+0}' "$log")
  [[ $primer == $((rate/8)) ]]
  local holds=,
  if [[ $profile == probe ]]; then
    local expected=$((rate*4*RILL_WS_DELAY/2048))
    grep -qx "HOLDS,2048,2000,$expected,$expected" "$log"
    holds=$(awk -F, '/^HOLDS,/{print $4 "," $5}' "$log")
  fi
  awk -F, -v id="$id" '
    /^SLACK,/{prior[$2]=$3; slack[$2]=$4}
    /^WORK,/{cost[$2]=$4; work[$2]=$5; count[$2]=$3}
    /^LANE,/{
      if ($2 in count && count[$2]!=$3) exit 1
      print id "," substr($0,6) "," prior[$2] "," slack[$2] "," cost[$2]+0 "," work[$2]+0
    }' "$log" >> "$out/lanes.csv"
  sed "s/^/$profile,$mode,$primer,$holds,/" "$log.row" >> "$out/pressure.csv"
}

engines=(match-aot-speed-wheel match-tokio match-cpp)
if [[ $profile == probe ]]; then
  orders=(full fifo ready ready-all)
  modes=(low low-delay high high-delay)
  for run in 1 2 3; do
    for i in {0..3}; do
      j=$(((i+run-1)%4))
      for k in {0..3}; do
        trial "$run" "${modes[j]}" "${engines[0]}" "${orders[(k+j+run-1)%4]}"
      done
    done
  done
else
  orders=(full ready-all)
  modes=(high high-loaded)
  for run in 1 2 3; do
    for i in 0 1; do
      j=$(((i+run-1)%2))
      for k in 0 1 2; do
        for n in 0 1; do
          trial "$run" "${modes[j]}" "${engines[(j+run-1+k)%3]}" "${orders[(n+run+j+k)%2]}"
        done
      done
    done
  done
fi
echo "Finished $out"
