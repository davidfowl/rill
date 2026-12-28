#!/usr/bin/env bash
# Keep the matched servers identical across trials. Only the diagnostic
# client and the parser timestamp shared object need separate builds.
set -euo pipefail
cd "$(dirname "$0")/.."
root=$PWD
out=$root/artifacts/reply-stamps
stage=$out/stage
assets=$stage/artifacts/peers
app=benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
probe=$out/client/Rill.Benchmarks.dll
for name in "${!RILL_@}"; do unset "$name"; done
unset DOTNET_PROCESSOR_COUNT DOTNET_gcServer COMPlus_gcServer WIRE_TIMESTAMPS DOTNET_TieredCompilation COMPlus_TieredCompilation
rounds=3
case ${1:-} in
  check) out=$(mktemp -d "$root/artifacts/check-rx.XXXXXXXX")
         stage=$out/stage; assets=$stage/artifacts/peers; probe=$out/client/Rill.Benchmarks.dll ;;
  --built) [[ -e $probe && ! -e $out/manifest.txt ]] ;;
  --runtime) mkdir "$out"; rounds=4; export RILL_WS_RUNTIME=1 ;;
  --build|'') mkdir "$out" ;;
  *) exit 2 ;;
esac
if [[ ${1:-} != --built && ${1:-} != --runtime ]]; then
  WIRE_TIMESTAMPS=1 MATCH_HANDSHAKE=nettle bash scripts/build-wire.sh "$assets"
  ln -s "$root"/artifacts/peers/{cpp-matched,rust,aot-speed} "$assets/"
  dotnet build benchmarks/Rill.Benchmarks -c Release -m:1 -p:UseSharedCompilation=false \
    -p:DefineConstants=RILL_ARRIVALS%3BRILL_RX_CLOCK --artifacts-path "$out/build" -o "$out/client"
  gcc -O3 -std=gnu11 -Wall -Wextra -Werror -fPIC -shared benchmarks/peers/matched/receive-clock.c \
    -o "$out/client/librill_rx.so"
fi
if [[ ${1:-} == --build ]]; then exit; fi
export RILL_GC=server RILL_GC_REPORT=1 RILL_AOT_FINISH_BATCH=1 RILL_GROUP_SLOTS=0
export RILL_WS_IDLE_MS=3000 RILL_WS_PACED_WARMUP=1 RILL_WS_TCPINFO=1 RILL_WS_LANES=1
export RILL_WS_ORDER=paired RILL_WS_COMPLETIONS=fifo
if [[ ${1:-} == check ]]; then
  export RILL_ARRIVALS=$out/records
  truncate -s $((1024*64)) "$RILL_ARRIVALS"
  # A non-divisible offer and a silent session exercise FIFO wrap and a short final group.
  (cd "$stage" && dotnet "$probe" pressure match-cpp 1024 4 1 1 2 2 17 7 buffer 20003 pooled-sleep) \
    > "$out/check.csv" 2> "$out/check.log" || { cat "$out/check.log"; exit 1; }
  cat "$out/check.log"
  grep -q '^RXCHECK,3,' "$out/check.log"
  grep -q '^RX,80012,' "$out/check.log"
  grep -q '^ARRIVAL,80012,' "$out/check.log"
  exit
fi
cpus=${FOUR_CPUS:-$(python3 -c 'import os; print(",".join(map(str,sorted(os.sched_getaffinity(0))[:4])))')}
[[ $cpus =~ ^[0-9]+,[0-9]+,[0-9]+,[0-9]+$ ]]
IFS=, read -r a b c d <<< "$cpus"
[[ $(printf '%d\n' "$a" "$b" "$c" "$d" | sort -nu | wc -l) == 4 ]]
readelf -d artifacts/peers/librill_wire.so | grep 'NEEDED.*libnettle\.' >/dev/null
export RILL_WS_TIMER_SLACK_NS=1
{
  echo "revision=$(git rev-parse HEAD) cpus=$cpus rounds=$rounds warm=2 seconds=4"
  echo 'gc=server build=NativeAOT-Speed reuse=1 finish=1 timers=HierarchicalWheel wire=nettle'
  echo "sessions=4096 shared=$cpus batch split=$a,$c/$b,$d other slack_ns=1"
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
    scripts/compare-reply-stamps.sh benchmarks/peers/matched/receive-clock.c benchmarks/Rill.Benchmarks/{ReceiveClock,RefreshLab}.cs
  if [[ ${1:-} == --runtime ]]; then
    echo 'runtime=driver tiering=1,0 diagnostic=1'
    sha256sum benchmarks/Rill.Benchmarks/DriverRuntime.cs
  else
    (cd "$out" && sha256sum client/{Rill.Benchmarks.dll,Rill.dll,librill_rx.so} stage/artifacts/peers/librill_wire.so)
  fi
} > "$out/manifest.txt"
if [[ ${1:-} != --runtime ]]; then
  BLIND_OUTPUT="$out/blind" FOUR_CPUS="$cpus" bash scripts/blind-baseline.sh --paired-built
  sha256sum --check --status "$out/blind/binaries.sha256"
fi
echo "profile,mode,primer,$(dotnet "$app" pressure header)" > "$out/pressure.csv"
keys=profile,mode,engine,run,window
echo "$keys,lane,updates,dispatched,verified,cpu_ns,dispatch_p99_us,p99_us,scheduled_p99_us,dispatch_misses,scheduled_misses,max_dispatch_us,max_scheduled_us,prior_slack_ns,slack_ns,extra_ns,work_ns" > "$out/lanes.csv"
echo "$keys,sockets,updates,sent,received,resent,requests,replies,segments_out,segments_in,retransmits,window_us,buffer_us" > "$out/tcp.csv"
echo "$keys,updates,inbound_p99_us,outbound_p99_us,arrival_p99_us,dispatch_miss,arrival_miss,verified_miss,late_lag_ns,late_inbound_ns,late_outbound_ns" > "$out/arrivals.csv"
echo "$keys,updates,split,earlier,later,uncertain,to_rx_p99_us,from_rx_p99_us,rx_miss,verify_miss,ambiguous,width_ns,max_width_ns,offset_span_ns,reads,delay_ns" > "$out/rx.csv"
trial() {
  local run=$1 mode=$2 engine=$3 window=$4 profile=plain dir=$root driver=$root/$app workers=4 policy=batch
  export RILL_SERVER_CPUS=$cpus RILL_WS_WORKER_CPUS=$cpus RILL_WS_SENDER_CPUS=$cpus
  if [[ $mode == split* ]]; then
    workers=2 policy=other
    export RILL_WS_SENDER_CPUS=$a,$c RILL_SERVER_CPUS=$b,$d RILL_WS_WORKER_CPUS=$b,$d
  fi
  unset RILL_ARRIVALS RILL_WS_CLIENT_WORK_NS
  if [[ $mode == *-loaded ]]; then export RILL_WS_CLIENT_WORK_NS=1000; fi
  if [[ $mode == *-rx ]]; then
    profile=probe dir=$stage driver=$probe
    export RILL_ARRIVALS=$out/records
    : > "$RILL_ARRIVALS"
    truncate -s $((4096*64)) "$RILL_ARRIVALS"
  fi
  if [[ ${RILL_WS_RUNTIME:-} == 1 ]]; then profile=tier-$DOTNET_TieredCompilation; fi
  local log=$out/$profile-$run-$mode-$engine-$window.log id=$profile,$mode,$engine,$run,$window
  echo "Trial $id"
  if ! (cd "$dir" && chrt "--$policy" 0 taskset -c "$RILL_WS_SENDER_CPUS" dotnet "$driver" pressure "$engine" \
      4096 4 2 "$run" "$workers" "$workers" "$window" 16 buffer 315000 pooled-sleep) > "$log.row" 2> "$log"; then
    cat "$log" >&2
    exit 1
  fi
  if [[ $engine == match-aot-speed-wheel ]]; then
    grep -qx "RillAot GC=server processors=$workers" "$log"
    grep -qx 'RillAot finish=True timers=HierarchicalWheel' "$log"
  fi
  grep -qx 'PRIMED,39375' "$log"
  sed -n "s/^TCPINFO,/$id,/p" "$log" >> "$out/tcp.csv"
  if [[ ${RILL_WS_RUNTIME:-} == 1 ]]; then
    [[ $(grep -c '^CLIENT_RUNTIME,' "$log") == 1 && $(grep -c '^SENDER_RUNTIME,' "$log") == "$workers" ]]
    sed -n "s/^CLIENT_RUNTIME,/$id,/p" "$log" >> "$out/runtime.csv"
    sed -n "s/^SENDER_RUNTIME,/$id,/p" "$log" >> "$out/senders.csv"
  fi
  if [[ $profile == probe ]]; then
    local check
    check=$(sed -n 's/^RXCHECK,//p' "$log")
    sed -n "s/^RX,\(.*\)/$id,\1,$check/p" "$log" >> "$out/rx.csv"
    sed -n "s/^ARRIVAL,/$id,/p" "$log" >> "$out/arrivals.csv"
  fi
  awk -F, -v id="$id" '
    /^SLACK,/{prior[$2]=$3; slack[$2]=$4}
    /^WORK,/{cost[$2]=$4; work[$2]=$5; count[$2]=$3}
    /^LANE,/{
      if ($2 in count && count[$2]!=$3) exit 1
      print id "," substr($0,6) "," prior[$2] "," slack[$2] "," cost[$2]+0 "," work[$2]+0
    }' "$log" >> "$out/lanes.csv"
  sed "s/^/$profile,$mode,39375,/" "$log.row" >> "$out/pressure.csv"
}

if [[ ${1:-} == --runtime ]]; then
  # Diagnostic only. Hold the server executable and group size constant.
  echo "$keys,methods,jit_ticks,pause_ticks,gen0,gen1,gen2" > "$out/runtime.csv"
  echo "$keys,lane,methods,jit_ticks,allocated_B" > "$out/senders.csv"
  modes=(shared split)
  for run in 1 2 3 4; do
    for i in 0 1; do
      j=$(((i+run-1)%2))
      for k in 0 1; do
        export DOTNET_TieredCompilation=$(((run+j+k)%2))
        trial "$run" "${modes[j]}" match-aot-speed-wheel 16
      done
    done
  done
  exit
fi

engines=(match-aot-speed-wheel match-tokio match-cpp)
modes=(shared split-rx shared-loaded split shared-rx split-loaded)
windows=(16 20)
for run in 1 2 3; do
  for i in {0..5}; do
    j=$(((i+2*run-2)%6))
    for k in 0 1 2; do
      for n in 0 1; do
        trial "$run" "${modes[j]}" "${engines[(k+j+run-1)%3]}" "${windows[(n+k+j+run-1)%2]}"
      done
    done
  done
done
sha256sum --check --status "$out/blind/binaries.sha256"
echo "Finished $out"
