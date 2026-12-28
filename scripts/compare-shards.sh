#!/usr/bin/env bash
# Equal Linux locality without depending on a runtime's accept or steal policy.
# Four pinned TCP server processes and one client with four sender threads.
set -euo pipefail
cd "$(dirname "$0")/.."
out=${RESULTS:-artifacts/shards}
mkdir -p "$out"
if [[ -e $out/manifest.txt ]]; then out=$(mktemp -d "$out/run.XXXXXXXX"); fi
echo "Output in $out" >&2
export RILL_GC=server RILL_GC_REPORT=1 RILL_WS_COMPLETIONS=fifo RILL_WS_IDLE_MS=3000 RILL_WS_ORDER=paired
unset RILL_WS_READ_PROBES RILL_WS_WORKER_CPUS RILL_SERVER_CPUS
export RILL_WS_REPLICA_CPUS=${FOUR_CPUS:-0,1,2,3}
export RILL_WS_SENDER_CPUS="$RILL_WS_REPLICA_CPUS"
rounds=${ROUNDS:-3}
timers=${SHARD_TIMERS:-0}
app=benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
{
  echo "rounds=$rounds timers=$timers cpus=$RILL_WS_REPLICA_CPUS"
  LC_ALL=C chrt -p "$$" | sed -n '1s/^.*: /policy=/p'
  uname -srmo
  lscpu -e=CPU,CORE,CACHE
  if [[ -r /sys/fs/cgroup/cpu.max ]]; then cat /sys/fs/cgroup/cpu.max; fi
  dotnet --version
  sha256sum artifacts/peers/{librill_wire.so,aot/RillAot,cpp-matched,rust/release/tokio-matched} "$app"
} > "$out/manifest.txt"
dotnet "$app" pressure-shards header > "$out/pressure.csv"
peers=(match-aot match-tokio match-cpp)
rates=(0 330000)
windows=(8 8)
if [[ $timers == 1 ]]; then
  peers=(match-aot match-aot-wheel)
  rates=(0 0)
  windows=(8 16)
fi
for ((r=1;r<=rounds;r++)); do
  for ((j=0;j<2;j++)); do
    setting=$(((j+r-1)%2))
    rate=${rates[setting]}
    window=${windows[setting]}
    for ((i=0;i<${#peers[@]};i++)); do
      # Alternate the timer index that runs first at each window size.
      offset=$j
      if [[ $timers == 1 ]]; then offset=$setting; fi
      name=${peers[(r+i+offset-1)%${#peers[@]}]}
      echo "$r $rate $window $name" >&2
      taskset -c "$RILL_WS_SENDER_CPUS" dotnet "$app" pressure-shards "$name" 4096 4 2 "$r" 4 4 "$window" 1 buffer "$rate" >> "$out/pressure.csv"
    done
  done
done
