#!/usr/bin/env bash
# Linux diagnostic. Run after build-matched.sh. Keep the instrumented shared
# object and sender binary outside the normal transport comparison.
set -euo pipefail
cd "$(dirname "$0")/.."
root=$PWD
out=$(mktemp -d "$root/artifacts/arrival-stamps.XXXXXXXX")
echo "Data in $out"
stage=$out/run
assets=$stage/artifacts/peers
app=$out/client/Rill.Benchmarks.dll
MATCH_HANDSHAKE=nettle WIRE_TIMESTAMPS=1 bash scripts/build-wire.sh "$assets"
ln -s "$root"/artifacts/peers/{cpp-matched,rust} "$assets/"
dotnet build benchmarks/Rill.Benchmarks -c Release -m:1 -p:UseSharedCompilation=false \
  -p:DefineConstants=RILL_ARRIVALS --artifacts-path "$out/build" -o "$out/client"
export RILL_ARRIVALS=$out/records RILL_GC=server RILL_GC_REPORT=1 RILL_AOT_FINISH_BATCH=1
export RILL_WS_PACED_WARMUP=1 RILL_WS_IDLE_MS=3000 RILL_WS_ORDER=paired RILL_WS_COMPLETIONS=fifo
unset RILL_WS_REPLICA_CPUS RILL_WS_READ_PROBES RILL_NET_CPUS RILL_WS_LANES DOTNET_PROCESSOR_COUNT
if [[ ${1:-} == check ]]; then
  # Exercise a short final group, FIFO wrap and one silent session.
  unset RILL_WS_WORKER_CPUS RILL_WS_SENDER_CPUS RILL_SERVER_CPUS
  truncate -s $((1024*64)) "$RILL_ARRIVALS"
  (cd "$stage" && dotnet "$app" pressure match-cpp 1024 4 1 1 2 2 17 7 buffer 20003 pooled-batch) \
    > "$out/check.csv" 2> "$out/check.log" || { cat "$out/check.log"; exit 1; }
  cat "$out/check.log"
  grep -q '^ARRIVAL,80012,' "$out/check.log"
  exit
fi
cpus=${FOUR_CPUS:-$(python3 -c 'import os; print(",".join(map(str,sorted(os.sched_getaffinity(0))[:4])))')}
[[ $cpus =~ ^[0-9]+,[0-9]+,[0-9]+,[0-9]+$ ]]
export RILL_WS_WORKER_CPUS=$cpus RILL_WS_SENDER_CPUS=$cpus RILL_SERVER_CPUS=$cpus
case $(uname -m) in
  x86_64) rid=linux-x64 ;;
  aarch64) rid=linux-arm64 ;;
  *) exit 1 ;;
esac
dotnet publish benchmarks/peers/RillAot -c Release -r "$rid" -m:1 \
  -p:CppCompilerAndLinker=gcc -p:UseSharedCompilation=false -p:OptimizationPreference=Speed \
  -p:DefineConstants=RILL_REUSE_OUTPUT --artifacts-path "$out/aot-build" -o "$assets/aot-speed"
cd "$stage"
{
  echo "revision=$(git rev-parse HEAD) cpus=$cpus policy=batch rounds=3 warm=2 seconds=4 diagnostic=parser-clock"
  uname -srmo
  LC_ALL=C lscpu | grep -E '^(Architecture|Vendor ID|Model name|Thread\(s\) per core|Hypervisor vendor|Virtualization type):'
  lscpu -e=CPU,CORE,SOCKET,CACHE
  if [[ -r /sys/fs/cgroup/cpu.max ]]; then cat /sys/fs/cgroup/cpu.max; fi
  dotnet --version
  pkg-config --modversion nettle
  (cd "$out" && sha256sum client/{Rill.Benchmarks.dll,Rill.dll} \
    run/artifacts/peers/{cpp-matched,rust/release/tokio-matched,aot-speed/RillAot,librill_wire.so})
} | tee "$out/manifest.txt"
echo "scenario,profile,$(dotnet "$app" pressure header)" | tee "$out/pressure.csv"
echo 'scenario,profile,run,updates,inbound_p99_us,outbound_p99_us,arrival_p99_us,dispatch_miss,arrival_miss,verified_miss,late_lag_ns,late_inbound_ns,late_outbound_ns' | tee "$out/arrivals.csv"
profiles=(rill cpp tokio)
cases=(fixed315 spin315 spin360)
for run in 1 2 3; do
  for i in 0 1 2; do
    scenario=${cases[(i+run-1)%3]}
    rate=$(( ${scenario: -3} * 1000 ))
    mode=pooled-batch
    if [[ $scenario == fixed315 ]]; then mode=batch; fi
    for j in 0 1 2; do
      profile=${profiles[(j+run+2*i)%3]}
      engine=match-$profile
      if [[ $profile == rill ]]; then engine=match-aot-speed-wheel; fi
      echo "Trial $run $scenario $profile"
      log=$out/$run-$scenario-$profile.log
      # Every process pair starts with an empty set of timestamp records.
      : > "$RILL_ARRIVALS"
      truncate -s $((4096*64)) "$RILL_ARRIVALS"
      if ! chrt --batch 0 taskset -c "$cpus" dotnet "$app" pressure "$engine" 4096 4 2 "$run" 4 4 16 16 buffer "$rate" "$mode" \
        > "$log.row" 2> "$log"; then cat "$log"; exit 1; fi
      grep -qx "PRIMED,$((rate/8))" "$log"
      if [[ $profile == rill ]]; then
        grep -qx "RillAot GC=server processors=4" "$log"
        grep -qx 'RillAot finish=True timers=HierarchicalWheel' "$log"
      fi
      [[ $(grep -c '^ARRIVAL,' "$log") == 1 ]]
      sed -n "s/^ARRIVAL,/$scenario,$profile,$run,/p" "$log" | tee -a "$out/arrivals.csv"
      sed "s/^/$scenario,$profile,/" "$log.row" | tee -a "$out/pressure.csv"
    done
  done
done
cd "$root"
node scripts/stamp-report.mjs "$out"
cat "$out/summary.md"
