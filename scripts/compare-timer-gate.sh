#!/usr/bin/env bash
# The gate study in compare-worker-stages.sh prepares both uninstrumented
# builds first. Compare the same timer code with only the gate type changed.
set -euo pipefail
cd "$(dirname "$0")/.."
input=${1:?Expected a timer-gate build directory}
grep -qx 'study=gate' "$input/manifest.txt"
app() { echo "$input/$1/build/bin/Rill.Benchmarks/release/Rill.Benchmarks.dll"; }
out=$input
profiles=(stock explicit)
if [[ ${2:-} == reverse ]]; then
  # A second ordering uses the exact same executables. Never replace the
  # initial rotation or claim another set of allocation measurements.
  (cd "$input" && grep -E '^[0-9a-f]{64}  ' manifest.txt | sha256sum -c -)
  profiles=(explicit stock)
  out=$input/reverse
  mkdir "$out"
  sed '/^client=/,$d' "$input/manifest.txt" > "$out/manifest.txt"
  echo order=reverse >> "$out/manifest.txt"
elif [[ $# != 1 || -e $out/socket.csv || -e $out/reset.csv ]]; then
  echo "Expected a fresh timer-gate directory or the reverse option" >&2
  exit 2
fi
export DOTNET_gcServer=1 RILL_GC=server RILL_GC_REPORT=1
unset DOTNET_TieredCompilation DOTNET_PROCESSOR_COUNT RILL_ALLOCATION_PROBES RILL_WS_ISOLATED_CPU
unset RILL_WS_DRIVER RILL_WS_WORKER_CPUS RILL_WS_READ_PROBES RILL_WS_LANES RILL_NET_CPUS
cpus=${FOUR_CPUS:-$(python3 -c 'import os; print(",".join(map(str, sorted(os.sched_getaffinity(0))[:4])))')}
[[ $cpus =~ ^[0-9]+,[0-9]+,[0-9]+,[0-9]+$ ]]
IFS=, read -r a b c d <<< "$cpus"
[[ $(printf '%d\n' "$a" "$b" "$c" "$d" | sort -u | wc -l) == 4 ]]
export RILL_WS_SENDER_CPUS=$a,$b RILL_SERVER_CPUS=$c,$d
export RILL_WS_IDLE_MS=3000 RILL_WS_ORDER=shuffle RILL_WS_COMPLETIONS=fifo
{
  echo "client=$a,$b server=$c,$d rounds=4 warm=2 seconds=4 policy=SCHED_OTHER"
  lscpu -e=CPU,CORE,SOCKET,CACHE
  if [[ -r /sys/fs/cgroup/cpu.max ]]; then cat /sys/fs/cgroup/cpu.max; fi
} >> "$out/manifest.txt"
echo 'profile,index,run,connections,refreshes,expired,ns_refresh,drain_us,ns_cancel,refresh_alloc_B,entry_B' > "$out/reset.csv"
echo "profile,$(dotnet "$(app stock)" pressure header)" > "$out/socket.csv"
indexes=(heap locked wheel)
# Check one expiry per 1,024 sessions, extend all the others, then cancel
# them. Locked shares the wheel across workers. Wheel is owner-only.
for run in {1..6}; do
  for size in 4096 65536; do
    for slot in 0 1 2; do
      index=${indexes[(run-1+slot)%3]}
      for k in 0 1; do
        profile=${profiles[(run-1+k+slot)%2]}
        DOTNET_TieredCompilation=0 taskset -c "$c,$d" dotnet "$(app "$profile")" deadlines "$index" "$size" "$((1048576/size))" "$run" |
          sed "s/^/$profile,/" >> "$out/reset.csv"
      done
    done
  done
done
# Fresh processes for every TCP pair. Balance which variant goes first
# for each timer index. Keep the standard JIT tiering for both builds.
for run in 1 2 3 4; do
  for index in heap wheel; do
    for k in 0 1; do
      profile=${profiles[(run-1+k)%2]}
      echo "Trial $run $profile $index"
      log=$out/$run-$profile-$index.log
      chrt --other 0 taskset -c "$a,$b" dotnet "$(app "$profile")" pressure "$index" 4096 4 2 "$run" 2 2 16 1 buffer 0 \
        2>"$log" | sed "s/^/$profile,/" >> "$out/socket.csv" || { cat "$log"; exit 1; }
      grep -qx 'rill GC=server processors=2' "$log"
    done
  done
done
[[ $(wc -l < "$out/reset.csv") == 73 && $(wc -l < "$out/socket.csv") == 17 ]]
node scripts/timer-gate-report.mjs "$out"
