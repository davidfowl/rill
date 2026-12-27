#!/usr/bin/env bash
# Baselines have no idle deadlines. The reset workload has its own comparison.
set -euo pipefail
cd "$(dirname "$0")/.."
app=benchmarks/Rill.Benchmarks/bin/Release/net10.0/Rill.Benchmarks.dll
out=${RESULTS:-artifacts/native}
mkdir -p "$out"
if [[ -e "$out/network.csv" ]]; then out=$(mktemp -d "$out/run.XXXXXXXX"); fi
echo "Output in $out" >&2
export RILL_GC=server
head -1 benchmarks/results/paths/network.csv > "$out/network.csv"
head -1 benchmarks/results/server-gc/idle.csv > "$out/idle.csv"
names=(rill tokio cpp)
if [[ ${AOT:-0} == 1 ]]; then names=(rill aot); fi
works=(http redis ws idle)
if [[ ${HTTP_ONLY:-0} == 1 ]]; then
  names=(rill aot tokio cpp shared)
  works=(http)
fi
for ((r=1;r<=${ROUNDS:-3};r++)); do
  for work in "${works[@]}"; do
    seconds=3
    file=network
    if [[ $work == ws ]]; then seconds=6; fi
    if [[ $work == idle ]]; then file=idle; fi
    for ((i=0;i<${#names[@]};i++)); do
      name=${names[(i+r-1)%${#names[@]}]}
      echo "$r $work $name" >&2
      dotnet "$app" runtime "$name" "$work" 2 "$seconds" 2 "$r" >> "$out/$file.csv"
    done
  done
done
