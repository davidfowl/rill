#!/usr/bin/env bash
# Focused follow-up to compare-paths.sh. Pass the root of a built 0.4 tree.
set -euo pipefail
cd "$(dirname "$0")/.."
app=benchmarks/Rill.Benchmarks/bin/Release/net10.0/Rill.Benchmarks.dll
prev=${1:?Pass a built Rill 0.4 tree}
out=${RESULTS:-artifacts/recheck}
if [[ -e "$out/cache.csv" ]]; then out=$(mktemp -d "$out/run.XXXXXXXX"); fi
mkdir -p "$out"
echo "Output directory $out" >&2
export RILL_GC=server
head -1 benchmarks/results/paths/network.csv > "$out/cache.csv"
head -1 benchmarks/results/paths/network.csv > "$out/soak.csv"
for r in {1..6}; do
  names=(previous rill)
  if ((r%2==0)); then names=(rill previous); fi
  for name in "${names[@]}"; do
    root=.
    if [[ $name == previous ]]; then root=$prev; fi
    row=$(dotnet "$root/$app" runtime rill redis 2 4 2 "$r")
    echo "$name,${row#*,}" | tee -a "$out/cache.csv"
  done
done
dotnet "$app" runtime rill ws 2 60 2 1 | tee -a "$out/soak.csv"
