#!/usr/bin/env bash
# Linux. Run after build-matched.sh. All groups use a 72-slot aggregate limit.
set -euo pipefail
cd "$(dirname "$0")/.."
out=${RESULTS:-artifacts/pacing}
mkdir -p "$out"
if [[ -e $out/manifest.txt ]]; then out=$(mktemp -d "$out/run.XXXXXXXX"); fi
echo "Output in $out" >&2
app=benchmarks/Rill.Benchmarks/bin/Release/net10.0/Rill.Benchmarks.dll
export RILL_WS_ORDER=shuffle RILL_WS_COMPLETIONS=fifo RILL_WS_IDLE_MS=3000 RILL_GC=server
export RILL_SERVER_CPUS=${RILL_SERVER_CPUS:-1,3}
unset RILL_WS_READ_PROBES
two=${TWO_CPUS:-0,2}
three=${THREE_CPUS:-0,2,4}
rounds=${ROUNDS:-3}
{
  echo "rounds=$rounds server=$RILL_SERVER_CPUS clients2=$two clients3=$three"
  uname -srmo
  lscpu -e=CPU,CORE,CACHE
  if [[ -r /sys/fs/cgroup/cpu.max ]]; then cat /sys/fs/cgroup/cpu.max; fi
  dotnet --version
  sha256sum artifacts/peers/{librill_wire.so,cpp-matched,rust/release/tokio-matched}
} > "$out/manifest.txt"
dotnet "$app" pressure header > "$out/pressure.csv"

trial() {
  local name=$1 senders=$2 rate=$3 mode=$4 cpus=$two
  local -a extra=()
  if [[ $mode == eager ]]; then extra=(eager); fi
  if [[ $senders == 3 ]]; then cpus=$three; fi
  echo "$r $name $rate $senders $mode" >&2
  taskset -c "$cpus" dotnet "$app" pressure "$name" 4096 4 2 "$r" 2 "$senders" "$((72/senders))" 1 buffer "$rate" "${extra[@]}" >> "$out/pressure.csv"
}

peers=(match-rill match-tokio match-cpp)
for ((r=1;r<=rounds;r++)); do
  # Fixed and eager use exactly the same scheduled times and FIFO order.
  modes=(fixed eager)
  if (( r%2 == 0 )); then modes=(eager fixed); fi
  for mode in "${modes[@]}"; do trial match-rill 2 100000 "$mode"; done
  for ((j=0;j<2;j++)); do
    lanes=$((2+(r+j-1)%2))
    for ((i=0;i<3;i++)); do trial "${peers[(i+r-1)%3]}" "$lanes" 300000 fixed; done
  done
  trial match-rill 2 300000 eager
done
