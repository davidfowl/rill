#!/usr/bin/env bash
# Repeat the Linux CI sample with and without tiering and timer callbacks.
set -euo pipefail
cd "$(dirname "$0")/.."
out=artifacts/jit-probes
if [[ -e $out ]]; then out=$(mktemp -d "$out.XXXXXXXX"); fi
mkdir -p "$out"
echo "Data in $out"
for readout in timer worker; do
  flags=()
  if [[ $readout == worker ]]; then flags+=(-p:DefineConstants=RILL_WORKER_SNAPSHOTS); fi
  dotnet build benchmarks/Rill.Benchmarks -c Release -m:1 -p:UseSharedCompilation=false \
    "${flags[@]}" --artifacts-path "$PWD/$out/$readout"
done
{
  echo "revision=$(git rev-parse HEAD) gc=server clients=8 workers=2 rounds=4"
  uname -srmo
  LC_ALL=C lscpu | grep -E '^(Architecture|Model name|Thread\(s\) per core):'
  dotnet --version
  dotnet --list-runtimes | awk '/^Microsoft.NETCore.App / {print $1,$2}'
  (cd "$out" && sha256sum {timer,worker}/bin/Rill.Benchmarks/release/{Rill.Benchmarks,Rill}.dll)
} | tee "$out/manifest.txt"
export DOTNET_gcServer=1 RILL_API=inline-timed RILL_ALLOCATION_PROBES=1
echo 'readout,tiered,run,work,workers,clients,rounds,operations,read_B,written_B,worker0_B,worker1_B,control0_B,control1_B' > "$out/allocations.csv"
modes=(timer1 worker1 timer0 worker0)
for run in 1 2 3 4; do
  for k in 0 1 3 2; do
    mode=${modes[(run-1+k)%4]}
    readout=${mode%?}
    export DOTNET_TieredCompilation=${mode: -1}
    echo "run=$run mode=$mode" | tee -a "$out/intervals.txt"
    dotnet "$out/$readout/bin/Rill.Benchmarks/release/Rill.Benchmarks.dll" allocations "$run" \
      2>>"$out/intervals.txt" | sed "s/^/$readout,$DOTNET_TieredCompilation,/" | tee -a "$out/allocations.csv"
  done
done
# Preserve the full rotation when a reading is nonzero.
node scripts/jit-allocations-report.mjs "$out"
awk -F, 'NR>1 && (NF!=14 || $11!=0 || $12!=0 || $13<4096 || $14<4096) {bad=1} END {exit (NR!=49 || bad)}' "$out/allocations.csv"
awk -F, '/^(original|[0-8]),/ {n++; if(NF!=7 || $3!=0 || $4!=0) bad=1} END {exit (n!=480 || bad)}' "$out/intervals.txt"
