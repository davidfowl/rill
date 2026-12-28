#!/usr/bin/env bash
# Four sender/worker pairs. Rotate client verification on a fixed arrival clock.
set -euo pipefail
cd "$(dirname "$0")/.."
profile=${1:?expected probe, plain or recovery}
[[ $profile == probe || $profile == plain || $profile == recovery ]]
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
windows=16
unset RILL_RECOVERY_PAUSE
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
elif [[ $profile == recovery ]]; then
  windows=16,32
  unset DOTNET_gcServer COMPlus_gcServer WIRE_TIMESTAMPS
  export RILL_GROUP_SLOTS=0
  dotnet build benchmarks/Rill.Benchmarks -c Release -m:1 -p:UseSharedCompilation=false \
    -p:DefineConstants=RILL_SENDER_TRACE%3BRILL_SENDER_WAITS%3BRILL_REFILL_TRACE%3BRILL_RECOVERY \
    --artifacts-path "$PWD/$out/client"
  trace=$PWD/$out/client/bin/Rill.Benchmarks/release/Rill.Benchmarks.dll
fi
{
  echo "revision=$(git rev-parse HEAD) profile=$profile cpus=$cpus rounds=3 warm=2 seconds=4"
  echo 'gc=server build=NativeAOT-Speed reuse=1 finish=1 timers=HierarchicalWheel wire=nettle'
  echo "sessions=4096 paired=4 policy=batch window=$windows idle_ms=3000 slack_ns=1"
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
  if [[ $profile != probe ]]; then sha256sum artifacts/peers/{cpp-matched,rust/release/tokio-matched}; fi
  if [[ $profile == recovery ]]; then
    sha256sum "${trace#"$PWD/"}" benchmarks/Rill.Benchmarks/{SenderGaps,SenderTrace,RefillTrace,RecoveryProbe}.cs
  fi
} > "$out/manifest.txt"
echo "profile,mode,primer,held,released,$(dotnet "$app" pressure header)" > "$out/pressure.csv"
keys=profile,mode,engine,run,refill,completions
if [[ $profile == recovery ]]; then
  keys=$keys,window,pacing
  echo "$keys,lane,groups,expanded" > "$out/catchup.csv"
  echo "$keys,lane,inside,prior,prior_late,following,following_late,following_dispatch" > "$out/recovery.csv"
  echo "$keys,lane,updates,groups,busy_ns,prior_start,prior_finish,between,sending,verifying" > "$out/refills.csv"
  echo "$keys,lane,work,hz,ticks,long_count,long_ticks,max_ticks,onsets,late,longest" > "$out/phases.csv"
  echo "$keys,lane,work,count,gap_ns,bracket_ns,cpu_ns,runnable_ns,voluntary,involuntary,with_voluntary,with_involuntary" > "$out/gaps.csv"
fi
echo "$keys,lane,updates,dispatched,verified,cpu_ns,dispatch_p99_us,p99_us,scheduled_p99_us,dispatch_misses,scheduled_misses,max_dispatch_us,max_scheduled_us,prior_slack_ns,slack_ns,extra_ns,work_ns" > "$out/lanes.csv"
driver=$PWD/$app

trial() {
  local run=$1 mode=$2 engine=$3 order=$4 refill=8 rate=315000 window=16 pacing=pooled-sleep client=$driver
  export RILL_WS_DELAY=0 RILL_WS_CLIENT_WORK_NS=0 RILL_WS_COMPLETIONS=$order RILL_RECOVERY_PAUSE=0
  if [[ $mode == low* ]]; then rate=150000; fi
  if [[ $mode == *-delay ]]; then export RILL_WS_DELAY=1; fi
  if [[ $mode == *-loaded ]]; then export RILL_WS_CLIENT_WORK_NS=1000; fi
  if [[ $order == full ]]; then refill=16; export RILL_WS_COMPLETIONS=fifo; fi
  if [[ $profile == recovery ]]; then
    export RILL_WS_COMPLETIONS=fifo
    case $order in
      full) refill=16 ;;
      wide) window=32; refill=32 ;;
      catchup) window=32; refill=16; pacing=pooled-catchup ;;
      *) exit 1 ;;
    esac
    if [[ $mode == *-trace || $mode == *-pause ]]; then client=$trace; fi
    if [[ $mode == *-pause ]]; then export RILL_RECOVERY_PAUSE=1; fi
  fi
  local log=$out/$run-$mode-$engine-$order.log id=$profile,$mode,$engine,$run,$refill,$RILL_WS_COMPLETIONS
  if [[ $profile == recovery ]]; then id=$id,$window,$pacing; fi
  echo "Trial $id"
  if ! (cd "$stage" && chrt --batch 0 taskset -c "$cpus" dotnet "$client" pressure "$engine" 4096 4 2 "$run" \
      4 4 "$window" "$refill" buffer "$rate" "$pacing") > "$log.row" 2> "$log"; then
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
  elif [[ $profile == recovery ]]; then
    sed -n "s/^CATCHUP,/$id,/p" "$log" >> "$out/catchup.csv"
    sed -n "s/^RECOVERY,/$id,/p" "$log" >> "$out/recovery.csv"
    sed -n "s/^REFILL,/$id,/p" "$log" >> "$out/refills.csv"
    sed -n "s/^TRACE,/$id,/p" "$log" >> "$out/phases.csv"
    sed -n "s/^GAP,/$id,/p" "$log" >> "$out/gaps.csv"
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
if [[ $profile == recovery ]]; then
  BLIND_OUTPUT="$PWD/$out/blind" FOUR_CPUS="$cpus" bash scripts/blind-baseline.sh --paired-built
  sha256sum --check --status "$out/blind/binaries.sha256"
  # Check the same rate with and without the pause. Run the optimized
  # comparison separately, without per-phase sampling or artificial delays.
  modes=(low-trace low-pause high-trace high-pause)
  orders=(full catchup)
  for run in 1 2 3; do
    for i in {0..3}; do
      j=$(((i+run-1)%4))
      for k in 0 1; do trial "$run" "${modes[j]}" "${engines[0]}" "${orders[(k+j+run-1)%2]}"; done
    done
  done
  orders=(full catchup wide)
  modes=(high high-loaded)
  for run in 1 2 3; do
    for i in 0 1; do
      j=$(((i+run-1)%2))
      for k in 0 1 2; do
        for n in 0 1 2; do
          trial "$run" "${modes[j]}" "${engines[(j+run-1+k)%3]}" "${orders[(n+run-1+j+k)%3]}"
        done
      done
    done
  done
  sha256sum --check --status "$out/blind/binaries.sha256"
  echo "Finished $out"
  exit 0
fi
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
