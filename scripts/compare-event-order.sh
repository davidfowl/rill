#!/usr/bin/env bash
# Experiment only. Reverse the order of publication inside one finite
# poll result. Existing runnable work always stays ahead of the whole batch.
set -euo pipefail
cd "$(dirname "$0")/.."
root=$PWD
app=$root/benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
# The span study reuses the same placement and application controls but
# compares two source revisions. Neither changes poll order.
study=${1:-event-order}
# Both experiments used the linked queue. Reversing only its publication
# loop in a newer build would leave the in-buffer prefix in forward order.
pointer=2f97073cd6f8190096075e3c3e3565e3fc821874
case $study in
  event-order) builds=(forward reverse); revision=$pointer ;;
  span-interop) builds=(pointer span); revision=6962618410d2b26e16087746eb3775ddc1f2d7cc ;;
  *) exit 2 ;;
esac
out=$root/artifacts/$study
if [[ -e $out ]]; then out=$(mktemp -d "$out.XXXXXXXX"); fi
mkdir -p "$out"
echo "Data in $out"
cpus=${FOUR_CPUS:-$(python3 -c 'import os; print(",".join(map(str,sorted(os.sched_getaffinity(0))[:4])))')}
[[ $cpus =~ ^[0-9]+,[0-9]+,[0-9]+,[0-9]+$ ]]
IFS=, read -r a b c d <<< "$cpus"
[[ $(printf '%d\n' "$a" "$b" "$c" "$d" | sort -nu | wc -l) == 4 ]]
rid=linux-x64
if [[ $(uname -m) == aarch64 ]]; then rid=linux-arm64; fi
wire=$root/artifacts/peers/librill_wire.so
readelf -d "$wire" | grep 'NEEDED.*libnettle\.' >/dev/null
unset RILL_WS_REPLICA_CPUS RILL_WS_READ_PROBES RILL_WS_GC RILL_WS_DRIVER RILL_WS_CLIENT_WORK_NS
unset RILL_WS_TCPINFO RILL_LEAF_US RILL_GROUP_SLOTS RILL_WS_VERIFIER_CPUS RILL_WS_LANES
unset RILL_SERVER_CPUS RILL_WS_WORKER_CPUS RILL_NET_CPUS RILL_WS_SENDER_CPUS DOTNET_PROCESSOR_COUNT
export RILL_GC=server RILL_GC_REPORT=1 RILL_AOT_FINISH_BATCH=1 RILL_WS_IDLE_MS=3000 RILL_WS_PACED_WARMUP=1
for build in "${builds[@]}"; do
  dir=$out/$build
  mkdir "$dir"
  rev=$revision
  if [[ $build == pointer ]]; then rev=$pointer; fi
  git archive "$rev" Directory.Build.props global.json src samples benchmarks/Rill.Benchmarks \
    benchmarks/peers/RillAot tests/Rill.Tests | tar -x -C "$dir"
  (
    cd "$dir"
    if [[ $build == reverse ]]; then
      file=src/Rill/Scheduler.cs
      [[ $(grep -Fc 'for (int i = 0; i < n; i++)' "$file") == 1 ]]
      sed -i 's/for (int i = 0; i < n; i++)/for (int i = n - 1; i >= 0; i--)/' "$file"
      grep -F 'for (int i = n - 1; i >= 0; i--)' "$file"
    fi
    dotnet build tests/Rill.Tests -c Release -m:1 -p:UseSharedCompilation=false
    dotnet tests/Rill.Tests/bin/Release/net11.0/Rill.Tests.dll
    if [[ $study == span-interop ]]; then
      DOTNET_gcServer=1 RILL_API=inline-timed dotnet benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll \
        allocations 1 > "$out/$build.alloc"
    fi
    dotnet publish benchmarks/peers/RillAot -c Release -r "$rid" -m:1 -p:CppCompilerAndLinker=gcc \
      -p:UseSharedCompilation=false -p:OptimizationPreference=Speed -p:DefineConstants=RILL_REUSE_OUTPUT \
      --artifacts-path "$dir/aot" -o artifacts/peers/aot-speed
    if [[ $study == span-interop ]]; then
      exe=artifacts/peers/aot-speed/RillAot
      nm -S "$exe.dbg" | awk '$3=="t" && $4~/^Rill_Rill_(Native__(send|recv|Write|Read)|Poller_Epoll__Wait(Native)?)$/ {print $1,$2,$4}' > "$out/$build.sizes"
      while read -r addr size name; do
        echo "$name"
        objdump -d --no-show-raw-insn --start-address="0x$addr" --stop-address="$((16#$addr+16#$size))" "$exe" | sed -n '/^[ ]*[a-f0-9]*:/p'
      done < "$out/$build.sizes" > "$out/$build.asm"
    fi
    cp "$wire" "$root"/artifacts/peers/{http,redis}.bin artifacts/peers/
    RILL_TIMERS=HierarchicalWheel node "$root/tests/matched.mjs" --poll-trial --placed
  )
done
{
  echo "revision=$revision cpus=$cpus rounds=4 warm=2 seconds=4"
  echo 'gc=server build=NativeAOT-Speed reuse=1 finish=1 timers=HierarchicalWheel wire=nettle'
  uname -srmo
  LC_ALL=C lscpu | grep -E '^(Architecture|Vendor ID|Model name|Thread\(s\) per core|Hypervisor vendor|Virtualization type):'
  lscpu -e=CPU,CORE,SOCKET,CACHE
  if [[ -r /sys/fs/cgroup/cpu.max ]]; then cat /sys/fs/cgroup/cpu.max; fi
  dotnet --version
  dotnet --list-runtimes | awk '/^Microsoft.NETCore.App / {print $1,$2}'
  sha256sum "${app#$root/}" "${app%/*}/Rill.dll" scripts/compare-event-order.sh | sed "s@$root/@@"
  for build in "${builds[@]}"; do
    (cd "$out" && sha256sum "$build"/{src/Rill/Scheduler.cs,artifacts/peers/librill_wire.so,artifacts/peers/aot-speed/RillAot})
    if [[ $study == span-interop ]]; then
      (cd "$out" && sha256sum "$build"/src/Rill/{Native,Poller,RingMemory}.cs && stat -c '%n %s' "$build"/artifacts/peers/aot-speed/RillAot)
    fi
  done
  if [[ $study == span-interop ]]; then echo "pointer=$pointer"; fi
} > "$out/manifest.txt"
for task in pressure network; do echo "profile,mode,primer,$(dotnet "$app" "$task" header)" > "$out/$task.csv"; done
echo 'profile,mode,run,side,server_cpu,start_tasks,end_tasks,common_tasks,cpu_ns,delay_ns,slices,busiest_ns,busiest_delay_ns' > "$out/tasks.csv"

trial() {
  local profile=$1 mode=$2 run=$3 task=pressure engine=match-aot-speed-wheel policy=--other
  local client=$a,$b,$c workers=1 senders=3 window=16 refill=16 rate=0
  local log=$out/$profile-$run-$mode.log
  local -a args pace=()
  unset RILL_NET_CPUS RILL_WS_WORKER_CPUS DOTNET_PROCESSOR_COUNT RILL_WS_ISOLATED_CPU RILL_WS_LANES RILL_WS_TIMER_SLACK_NS
  export RILL_WS_COMPLETIONS=fifo RILL_WS_ORDER=shuffle RILL_WS_SENDER_CPUS=$client
  case $mode in
    http|redis)
      task=network
      policy=--batch
      client=$cpus
      unset RILL_WS_SENDER_CPUS
      export RILL_NET_CPUS=$cpus RILL_SERVER_CPUS=$cpus
      args=(network "$engine" "$mode" 4 4 2 "$run") ;;
    split|shared)
      rate=315000
      pace=(pooled-sleep)
      export RILL_WS_LANES=1 RILL_WS_TIMER_SLACK_NS=1 RILL_WS_ORDER=paired
      if [[ $mode == split ]]; then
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
      export RILL_WS_SENDER_CPUS=$client RILL_WS_WORKER_CPUS=$RILL_SERVER_CPUS ;;
    rolling|two|three|tail)
      export RILL_SERVER_CPUS=$d RILL_WS_ISOLATED_CPU=$d DOTNET_PROCESSOR_COUNT=2
      if [[ $mode == rolling ]]; then refill=1; fi
      if [[ $mode == two ]]; then senders=2; window=24; refill=24; export RILL_WS_SENDER_CPUS=$a,$b; fi
      if [[ $mode == tail ]]; then export RILL_WS_COMPLETIONS=tail; fi ;;
    *) exit 2 ;;
  esac
  if [[ $task == pressure ]]; then
    args=(pressure "$engine" 4096 4 2 "$run" "$workers" "$senders" "$window" "$refill" buffer "$rate" "${pace[@]}")
  fi
  echo "Trial $profile $mode $run"
  if ! (cd "$out/$profile" && chrt "$policy" 0 taskset -c "$client" dotnet "$app" "${args[@]}") > "$log.row" 2> "$log"; then
    cat "$log" >&2
    exit 1
  fi
  grep -q '^RillAot GC=server ' "$log"
  grep -qx 'RillAot finish=True timers=HierarchicalWheel' "$log"
  local primer
  primer=$(awk -F, '/^PRIMED,/{n++;p=$2} END{if(n>1)exit 1;print p+0}' "$log")
  [[ $primer == $((rate/8)) ]]
  sed -n "s/^RUNQUEUE,/$profile,$mode,$run,/p" "$log" >> "$out/tasks.csv"
  sed "s/^/$profile,$mode,$primer,/" "$log.row" >> "$out/$task.csv"
}
modes=(rolling split http three tail shared redis two)
for run in 1 2 3 4; do
  for i in {0..7}; do
    j=$(((i+3*run-3)%8))
    for k in 0 1; do trial "${builds[(j+run-1+k)%2]}" "${modes[j]}" "$run"; done
  done
done
echo "Finished $out"
