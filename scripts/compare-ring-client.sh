#!/usr/bin/env bash
# Same TCP servers and protocol, four client submission methods. Run on Linux
# with io_uring enabled after building the matched trio and speed AOT server.
set -euo pipefail
cd "$(dirname "$0")/.."
app=benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
out=artifacts/ring-client
if [[ -e $out ]]; then out=$(mktemp -d "$out.XXXXXXXX"); fi
mkdir -p "$out"
cpus=${FOUR_CPUS:-$(python3 -c 'import os; print(",".join(map(str,sorted(os.sched_getaffinity(0))[:4])))')}
[[ $cpus =~ ^[0-9]+,[0-9]+,[0-9]+,[0-9]+$ ]]
IFS=, read -r a b c d <<< "$cpus"
[[ $(printf '%d\n' "$a" "$b" "$c" "$d" | sort -u | wc -l) == 4 ]]
siblings() { cat "/sys/devices/system/cpu/cpu$1/topology/thread_siblings_list"; }
# If the first two CPUs share a physical core, spread senders across cores.
if [[ $(siblings "$a") == "$(siblings "$b")" ]]; then temp=$b; b=$c; c=$temp; fi
export RILL_SERVER_CPUS=$c,$d RILL_WS_SENDER_CPUS=$a,$b
export RILL_GC=server RILL_GC_REPORT=1 RILL_AOT_FINISH_BATCH=1 RILL_WS_PACED_WARMUP=1
export RILL_WS_IDLE_MS=3000 RILL_WS_COMPLETIONS=fifo RILL_WS_ORDER=shuffle RILL_WS_LANES=1
unset RILL_WS_WORKER_CPUS RILL_WS_REPLICA_CPUS RILL_NET_CPUS RILL_WS_READ_PROBES DOTNET_PROCESSOR_COUNT
unset RILL_WS_TCPINFO RILL_WS_VERIFIER_CPUS RILL_WS_DRIVER
readelf -d artifacts/peers/librill_wire.so | grep 'NEEDED.*libnettle\.' >/dev/null
{
  echo "revision=$(git rev-parse HEAD) client=$RILL_WS_SENDER_CPUS server=$RILL_SERVER_CPUS workers=2 rounds=3 warm=2 seconds=4"
  uname -srmo
  LC_ALL=C lscpu | grep -E '^(Architecture|Vendor ID|Model name|Thread\(s\) per core|Hypervisor vendor|Virtualization type):'
  lscpu -e=CPU,CORE,SOCKET,CACHE
  for cpu in "$a" "$b" "$c" "$d"; do echo "cpu=$cpu siblings=$(siblings "$cpu")"; done
  if [[ -r /sys/fs/cgroup/cpu.max ]]; then cat /sys/fs/cgroup/cpu.max; fi
  dotnet --version
  pkg-config --modversion nettle
  rustc --version
  g++ -dumpfullversion
  strace --version | head -1
  sha256sum "$app" artifacts/peers/{librill_wire.so,aot-speed/RillAot,cpp-matched,rust/release/tokio-matched}
} | tee "$out/manifest.txt"
echo 'END MANIFEST'

# The traced processes verify tails, silent slots, CQ/SQ wrap and byte counts.
# -b execve detaches from the spawned server. Counts include the whole client
# process and warm-up. Time and utilization here never enter the main table.
export RILL_WS_TCPINFO=1
drivers=(direct staged send duplex)
for driver in "${drivers[@]}"; do
  log=$out/trace-$driver
  if ! RILL_WS_DRIVER=$driver timeout 50s chrt --other 0 taskset -c "$RILL_WS_SENDER_CPUS" \
    strace -qq -f -b execve -c -e trace=sendto,recvfrom,io_uring_enter,io_uring_setup -o "$log.txt" \
    dotnet "$app" pressure match-aot-speed-wheel 1024 4 1 1 2 2 7 7 buffer 20003 pooled-batch \
    >"$log.row" 2>"$log.log"; then cat "$log.log"; exit 1; fi
  grep -qx 'PRIMED,2500' "$log.log"
  grep -q '^TCPINFO,1023,80012,1760264,1440216,' "$log.log"
  if [[ $driver == send || $driver == duplex ]]; then
    grep -q 'io_uring_enter$' "$log.txt"
  elif grep -q 'io_uring_enter$' "$log.txt"; then exit 1; fi
  {
    echo "TRACE $driver"
    grep -E '^(TCPINFO|BATCH|PRIMED),' "$log.log"
    cat "$log.txt"
  } | tee -a "$out/strace.txt"
done
echo 'END TRACE'
unset RILL_WS_TCPINFO

echo "driver,profile,$(dotnet "$app" pressure header)" | tee "$out/pressure.csv"
echo 'driver,profile,rate,run,lane,updates,dispatch_by_end,verified_by_end,cpu_ns,dispatch_p99_us,p99_us,scheduled_p99_us,dispatch_miss_500us,scheduled_miss_500us,dispatch_max_us,scheduled_max_us' | tee "$out/lanes.csv"
echo 'driver,profile,rate,run,lane,groups,updates,enters,write_fallbacks,hits,partial,misses' | tee "$out/groups.csv"
cases=(rill315 cpp315 rill120 tokio315 rill360)
for run in 1 2 3; do
  for i in "${!cases[@]}"; do
    index=$(( (i+2*run-2) % ${#cases[@]} ))
    cell=${cases[index]}
    profile=${cell%???}
    rate=$(( ${cell: -3} * 1000 ))
    engine=match-$profile
    if [[ $profile == rill ]]; then engine=match-aot-speed-wheel; fi
    for j in "${!drivers[@]}"; do
      driver=${drivers[(j+index+run-1)%4]}
      log=$out/$run-$driver-$cell
      echo "Trial $run $driver $cell"
      if ! RILL_WS_DRIVER=$driver timeout 50s chrt --other 0 taskset -c "$RILL_WS_SENDER_CPUS" \
        dotnet "$app" pressure "$engine" 4096 4 2 "$run" 2 2 16 16 buffer "$rate" pooled-batch \
        >"$log.row" 2>"$log.log"; then cat "$log.log"; exit 1; fi
      grep -qx "PRIMED,$((rate/8))" "$log.log"
      if [[ $profile == rill ]]; then
        grep -qx 'RillAot GC=server processors=2' "$log.log"
        grep -qx 'RillAot finish=True timers=HierarchicalWheel' "$log.log"
      fi
      [[ $(grep -c '^LANE,' "$log.log") == 2 ]]
      prefix=$driver,$profile,$rate,$run
      if [[ $driver != direct ]]; then
        [[ $(grep -c '^BATCH,' "$log.log") == 2 ]]
        sed -n "s/^BATCH,/$prefix,/p" "$log.log" | sort -t, -k5,5n | tee -a "$out/groups.csv"
      fi
      sed -n "s/^LANE,/$prefix,/p" "$log.log" | sort -t, -k5,5n | tee -a "$out/lanes.csv"
      sed "s/^/$driver,$profile,/" "$log.row" | tee -a "$out/pressure.csv"
    done
  done
done
echo 'END TRIALS'
node scripts/ring-client-report.mjs "$out"
cat "$out/summary.md"
