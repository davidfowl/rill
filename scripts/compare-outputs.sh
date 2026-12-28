#!/usr/bin/env bash
# Three builds of the same C# sample application, no shared C parser.
set -euo pipefail
cd "$(dirname "$0")/.."
root=${RESULTS:-artifacts/outputs}
mkdir -p "$root"
if [[ -e $root/resident/manifest.txt ]]; then root=$(mktemp -d "$root/run.XXXXXXXX"); fi
export RILL_GC=server RILL_WS_IDLE_MS=3000 RILL_WS_ORDER=shuffle
unset RILL_SERVER_CPUS RILL_WS_COMPLETIONS RILL_WS_READ_PROBES
export ROUNDS=${ROUNDS:-3}
SAMPLE_ONLY=1 REFERENCE=1 RESULTS="$root/resident" bash scripts/compare-resident.sh
app=benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
dotnet "$app" pressure header > "$root/pressure.csv"
dotnet "$app" allocations header > "$root/allocations.csv"
peers=(aot-reference aot aot-small)
for ((r=1;r<=ROUNDS;r++)); do
  for ((i=0;i<3;i++)); do
    name=${peers[(i+r-1)%3]}
    echo "$r ws $name" >&2
    dotnet "$app" pressure "$name" 4096 4 2 "$r" 2 2 32 1 buffer >> "$root/pressure.csv"
  done
done
for ((r=1;r<=ROUNDS;r++)); do
  DOTNET_gcServer=1 RILL_API=inline-timed RILL_IDLE_MS=300000 dotnet "$app" allocations "$r" >> "$root/allocations.csv"
done
node scripts/footprint-report.mjs "$root" samples
