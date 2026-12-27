#!/usr/bin/env bash
# Pin server and generator separately. Choose lists for the host's topology.
set -euo pipefail
unset RILL_WS_READ_PROBES
cd "$(dirname "$0")/.."
app=benchmarks/Rill.Benchmarks/bin/Release/net10.0/Rill.Benchmarks.dll
out=${RESULTS:-artifacts/readiness}
mkdir -p "$out"
if [[ -e $out/manifest.txt ]]; then out=$(mktemp -d "$out/run.XXXXXXXX"); fi
echo "Output in $out" >&2
export RILL_SERVER_CPUS=${RILL_SERVER_CPUS:-1,3} RILL_WS_ORDER=shuffle RILL_WS_IDLE_MS=3000 RILL_GC=server
two=${TWO_CPUS:-0,2}
three=${THREE_CPUS:-0,2,4}
rounds=${ROUNDS:-3}
export RILL_WS_COMPLETIONS=fifo
{
  echo "rounds=$rounds server=$RILL_SERVER_CPUS clients2=$two clients3=$three"
  uname -srmo
  lscpu -e=CPU,CORE,CACHE
  if [[ -r /sys/fs/cgroup/cpu.max ]]; then cat /sys/fs/cgroup/cpu.max; fi
  dotnet --version
  sha256sum artifacts/peers/librill_wire.so
} > "$out/manifest.txt"
dotnet "$app" pressure header > "$out/pressure.csv"
trial() {
  local name=$1 workers=$2 senders=$3 cpus=$two
  if [[ $senders == 3 ]]; then cpus=$three; fi
  echo "$r $name workers=$workers senders=$senders" >&2
  taskset -c "$cpus" dotnet "$app" pressure "$name" 4096 4 2 "$r" "$workers" "$senders" "$((72/senders))" 1 buffer >> "$out/pressure.csv"
}
peers=(match-rill match-limit match-batch)
for ((r=1;r<=rounds;r++)); do
  for ((w=0;w<2;w++)); do
    workers=$(((r+w-1)%2+1))
    for ((i=0;i<${#peers[@]};i++)); do
      name=${peers[(r+i-1)%${#peers[@]}]}
      if [[ $workers == 1 && $name == match-rill && $((r%2)) == 0 ]]; then trial "$name" 1 3; fi
      trial "$name" "$workers" 2
      if [[ $workers == 1 && $name == match-rill && $((r%2)) == 1 ]]; then trial "$name" 1 3; fi
    done
  done
done
# Include a high fan-in fairness control. Four probe clients issue one
# small, scheduled GET/ms in total alongside the large downloads.
export RILL_BULK_CLIENTS=32
head -1 benchmarks/results/paths/mixed.csv > "$out/mixed.csv"
for ((r=1;r<=rounds;r++)); do
  for ((i=0;i<${#peers[@]};i++)); do
    name=${peers[(r+i-1)%${#peers[@]}]}
    echo "$r mixed $name" >&2
    taskset -c "$two" dotnet "$app" runtime "$name" mixed 1 3 2 "$r" >> "$out/mixed.csv"
  done
done
if [[ ${GENERATOR:-0} == 1 ]]; then
  dotnet "$app" pressure header > "$out/generator.csv"
  for workers in 1 2; do
    for senders in 2 3; do
      cpus=$two
      if [[ $senders == 3 ]]; then cpus=$three; fi
      for engine in match-rill match-tokio match-cpp match-edge; do
        for c in ready fifo; do
          RILL_WS_COMPLETIONS="$c" taskset -c "$cpus" dotnet "$app" pressure "$engine" 4096 4 1 1 \
            "$workers" "$senders" "$((72/senders))" 1 buffer >> "$out/generator.csv"
        done
      done
    done
  done
fi
