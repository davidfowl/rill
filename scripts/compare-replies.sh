#!/usr/bin/env bash
# Linux loopback. Vary the order of blocking reads or how many previous
# replies may still be pending during the next send. Default is reply order.
set -euo pipefail
cd "$(dirname "$0")/.."
study=${1:-reply-waits}
[[ $study == reply-waits || $study == overlap ]]
cpus=${FOUR_CPUS:-$(python3 -c 'import os; print(",".join(map(str,sorted(os.sched_getaffinity(0))[:4])))')}
[[ $cpus =~ ^[0-9]+,[0-9]+,[0-9]+,[0-9]+$ ]]
IFS=, read -r a b c d <<< "$cpus"
[[ $(printf '%d\n' "$a" "$b" "$c" "$d" | sort -nu | wc -l) == 4 ]]
app=benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
probe=artifacts/reply-build/bin/Rill.Benchmarks/release/Rill.Benchmarks.dll
out=artifacts/$study
if [[ -e $out ]]; then out=$(mktemp -d "$out.XXXXXXXX"); fi
mkdir -p "$out"
echo "Data in $out"
readelf -d artifacts/peers/librill_wire.so | grep 'NEEDED.*libnettle\.' >/dev/null
unset RILL_NET_CPUS RILL_WS_REPLICA_CPUS RILL_WS_READ_PROBES RILL_WS_GC RILL_WS_DRIVER
unset RILL_WS_TCPINFO RILL_LEAF_US RILL_GROUP_SLOTS RILL_WS_VERIFIER_CPUS RILL_POLL_TRIAL
export RILL_GC=server RILL_GC_REPORT=1 RILL_AOT_FINISH_BATCH=1 RILL_WS_IDLE_MS=3000 RILL_WS_PACED_WARMUP=1
if [[ $study == overlap ]]; then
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
    -p:DefineConstants=RILL_REUSE_OUTPUT%3BRILL_POLL_PAIR --artifacts-path "$PWD/$out/aot" \
    -o "$stage/artifacts/peers/aot-speed"
fi
{
  echo "revision=$(git rev-parse HEAD) cpus=$cpus rounds=3 probes=2 warm=2 seconds=4"
  echo 'gc=server build=NativeAOT-Speed reuse=1 finish=1 timers=HierarchicalWheel wire=nettle'
  if [[ $study == overlap ]]; then
    echo "sessions=4096 client=$a,$c server=$b,$d policy=other idle_ms=3000 offers=180000,315000 refill=16 windows=16,24 slack_ns=1 loaded_ns=1000"
    (cd "$out" && sha256sum stage/artifacts/peers/aot-speed/RillAot)
  else
    echo 'sessions=4096 one_credit=48 idle_ms=3000 offer=315000 group=16 slack_ns=1 loaded_ns=1000'
  fi
  uname -srmo
  LC_ALL=C lscpu | grep -E '^(Architecture|Vendor ID|Model name|Thread\(s\) per core|Hypervisor vendor|Virtualization type):'
  lscpu -e=CPU,CORE,SOCKET,CACHE
  if [[ -r /sys/fs/cgroup/cpu.max ]]; then cat /sys/fs/cgroup/cpu.max; fi
  dotnet --version
  dotnet --list-runtimes | awk '/^Microsoft.NETCore.App / {print $1,$2}'
  rustc --version
  g++ -dumpfullversion
  pkg-config --modversion nettle
  sha256sum "$app" "$probe" "${app%/*}/Rill.dll" artifacts/peers/{librill_wire.so,aot-speed/RillAot,cpp-matched,rust/release/tokio-matched} \
    scripts/compare-replies.sh benchmarks/Rill.Benchmarks/{ArrivalBatch,RefreshLab,ReplyWaits,ThreadSwitches}.cs
} > "$out/manifest.txt"
echo "profile,mode,primer,$(dotnet "$app" pressure header)" > "$out/pressure.csv"
keys=profile,mode,engine,run,refill,completions
if [[ $study == overlap ]]; then
  keys=$keys,window
  echo "$keys,turns,polls,events,repeats,blocks,read_B,written_B,allocated_B,gen0,gen1,gen2,pause_ticks,control_B" > "$out/poll.csv"
fi
echo "$keys,lane,updates,groups,switched_groups,first_switched,switched,voluntary,involuntary" > "$out/replies.csv"
echo "$keys,side,server_cpu,start_tasks,end_tasks,common_tasks,cpu_ns,delay_ns,slices,busiest_ns,busiest_delay_ns" > "$out/tasks.csv"
echo "$keys,lane,updates,dispatched,verified,cpu_ns,dispatch_p99_us,p99_us,scheduled_p99_us,dispatch_misses,scheduled_misses,max_dispatch_us,max_scheduled_us,prior_slack_ns,slack_ns,extra_ns,work_ns" > "$out/lanes.csv"

trial() {
  local profile=$1 mode=$2 engine=$3 run=$4 order=$5 driver=$app rate=0 policy=--other
  local client=$a,$b,$c workers=1 senders=3 window=${6:-16} refill=16 dir=$PWD
  local -a pace=()
  unset RILL_WS_LANES RILL_WS_TIMER_SLACK_NS RILL_WS_CLIENT_WORK_NS RILL_WS_WORKER_CPUS
  unset DOTNET_PROCESSOR_COUNT RILL_WS_ISOLATED_CPU RILL_WS_GC RILL_POLL_TRIAL
  if [[ $profile == probe ]]; then driver=$probe; fi
  if [[ $mode == two || $mode == three ]]; then
    # As in the one-worker study. Include all the runtime helpers.
    export RILL_WS_ORDER=shuffle RILL_SERVER_CPUS=$d RILL_WS_ISOLATED_CPU=$d DOTNET_PROCESSOR_COUNT=2
    export RILL_WS_SENDER_CPUS=$client
    if [[ $mode == two ]]; then senders=2; window=24; export RILL_WS_SENDER_CPUS=$a,$b; fi
    refill=$window
    if [[ $order == single ]]; then refill=1; fi
  else
    export RILL_WS_ORDER=paired RILL_WS_LANES=1 RILL_WS_TIMER_SLACK_NS=1
    if [[ $mode == *-loaded ]]; then export RILL_WS_CLIENT_WORK_NS=1000; fi
    rate=315000
    pace=(pooled-sleep)
    if [[ $study == overlap ]]; then
      client=$a,$c
      workers=2
      export RILL_SERVER_CPUS=$b,$d
      if [[ $mode == control* ]]; then rate=180000; fi
      if [[ $profile == probe ]]; then
        dir=$stage
        export RILL_POLL_TRIAL=level RILL_WS_GC=1
      fi
    elif [[ $mode == split* ]]; then
      client=$a,$b
      workers=2
      export RILL_SERVER_CPUS=$c,$d
    else
      client=$cpus
      policy=--batch
      workers=4
      export RILL_SERVER_CPUS=$cpus
    fi
    senders=$workers
    export RILL_WS_SENDER_CPUS=$client RILL_WS_WORKER_CPUS=$RILL_SERVER_CPUS
    if [[ $mode == crossed ]]; then export RILL_WS_WORKER_CPUS=$d,$b; fi
  fi
  export RILL_WS_COMPLETIONS=fifo
  if [[ $order == tail ]]; then export RILL_WS_COMPLETIONS=tail; fi
  local log=$out/$profile-$run-$mode-$engine-$order-$window.log
  local id=$profile,$mode,$engine,$run,$refill,$RILL_WS_COMPLETIONS
  if [[ $study == overlap ]]; then id=$id,$window; fi
  echo "Trial $id"
  driver=$PWD/$driver
  if ! (cd "$dir" && chrt "$policy" 0 taskset -c "$client" dotnet "$driver" pressure "$engine" 4096 4 2 "$run" \
      "$workers" "$senders" "$window" "$refill" buffer "$rate" "${pace[@]}") > "$log.row" 2> "$log"; then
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
  if [[ $study == overlap && $profile == probe ]]; then
    awk -F, -v id="$id" '
      $1=="GCPOINT" {n++; if(n==5) for(i=2;i<=6;i++) base[i]=$i
                         if(n==6) for(i=2;i<=6;i++) delta[i]=$i-base[i]}
      $1=="GCCHECK" {control=$2}
      $1=="POLLPAIR" {m++; if($2!="level" || NF!=13 || $8!=$4 || $9 || $10 || $11) exit 1
        stats=id "," $3 "," $4 "," $5 "," $6 "," $7 "," $12 "," $13}
      END {if(n!=6 || m!=1 || control<4096) exit 1
        for(i=2;i<=6;i++) stats=stats "," delta[i]
        print stats "," control}' "$log" >> "$out/poll.csv"
  fi
  sed -n "s/^REPLIES,/$id,/p" "$log" >> "$out/replies.csv"
  sed -n "s/^RUNQUEUE,/$id,/p" "$log" >> "$out/tasks.csv"
  awk -F, -v id="$id" '
    /^SLACK,/{prior[$2]=$3; slack[$2]=$4}
    /^WORK,/{cost[$2]=$4; work[$2]=$5; count[$2]=$3}
    /^LANE,/{
      if ($2 in count && count[$2]!=$3) exit 1
      print id "," substr($0,6) "," prior[$2] "," slack[$2] "," cost[$2]+0 "," work[$2]+0
    }' "$log" >> "$out/lanes.csv"
  sed "s/^/$profile,$mode,$primer,/" "$log.row" >> "$out/pressure.csv"
}

# The diagnostic runs are independent of the plain rate rotation.
engines=(match-aot-speed-wheel match-tokio match-cpp)
if [[ $study == overlap ]]; then
  # A full first fill, then 16 positions every time. With 24 slots,
  # the next send overlaps the previous group's eight newest positions.
  for run in 1 2; do
    for mode in direct crossed control; do
      for i in 0 1; do trial probe "$mode" "${engines[0]}" "$run" fifo "$((16+8*((i+run-1)%2)))"; done
    done
  done
  modes=(direct control direct-loaded crossed control-loaded)
  for run in 1 2 3; do
    for i in {0..4}; do
      j=$(((i+2*run-2)%5))
      mode=${modes[j]}
      for k in 0 1 2; do
        engine=${engines[(j+run-1+k)%3]}
        if [[ $mode == control* && $engine != match-aot-speed-wheel ]]; then continue; fi
        for n in 0 1; do trial plain "$mode" "$engine" "$run" fifo "$((16+8*((n+run+j+k)%2)))"; done
      done
    done
  done
  echo "Finished $out"
  exit 0
fi
orders=(single fifo tail)
for run in 1 2; do
  for mode in two three; do
    for i in 0 1 2; do
      trial probe "$mode" "${engines[0]}" "$run" "${orders[run==1?i:2-i]}"
    done
  done
done
modes=(two split shared-loaded three split-loaded shared)
for run in 1 2 3; do
  for i in 0 1 2 3 4 5; do
    j=$(((i+2*run-2)%6))
    mode=${modes[j]}
    for k in 0 1 2; do
      engine=${engines[(j+run-1+k)%3]}
      if [[ $mode == two || $mode == three ]]; then
        for n in 0 1 2; do trial plain "$mode" "$engine" "$run" "${orders[(n+run+j+2*k)%3]}"; done
      else
        for n in 0 1; do trial plain "$mode" "$engine" "$run" "${orders[1+(n+run+j)%2]}"; done
      fi
    done
  done
done
echo "Finished $out"
