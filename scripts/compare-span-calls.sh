#!/usr/bin/env bash
# Linux JIT probe. Both TCP endpoints run on one CPU. Build each revision
# privately, then capture assembly in a separate process from the timing.
set -euo pipefail
cd "$(dirname "$0")/.."
cpu=${1:-$(python3 -c 'import os; print(min(os.sched_getaffinity(0)))')}
[[ $cpu =~ ^[0-9]+$ ]]
out=$PWD/artifacts/span-calls
if [[ -e $out ]]; then out=$(mktemp -d "$out.XXXXXXXX"); fi
mkdir -p "$out"
echo "Data in $out"
base=2f97073cd6f8190096075e3c3e3565e3fc821874
for name in pointer span; do
  rev=HEAD
  if [[ $name == pointer ]]; then rev=$base; fi
  mkdir "$out/$name"
  git archive "$rev" Directory.Build.props global.json src/Rill/Native.cs benchmarks/peers/SocketCalls | tar -x -C "$out/$name"
  (cd "$out/$name" && dotnet build benchmarks/peers/SocketCalls -m:1 -c Release \
    -p:UseSharedCompilation=false --artifacts-path "$out/$name/build")
done
export DOTNET_PROCESSOR_COUNT=2 DOTNET_gcServer=1 DOTNET_TieredCompilation=0
{
  echo "revision=$(git rev-parse HEAD) pointer=$base cpu=$cpu rounds=8 gc=server tiered=0"
  uname -srmo
  LC_ALL=C lscpu | grep '^Model name:'
  dotnet --list-runtimes | awk '/^Microsoft.NETCore.App 11/ {print $1,$2}'
  (cd "$out" && sha256sum {pointer,span}/{src/Rill/Native.cs,build/bin/SocketCalls/release/SocketCalls.dll})
} > "$out/manifest.txt"
run() {
  taskset -c "$cpu" dotnet "$out/$1/build/bin/SocketCalls/release/SocketCalls.dll" "$1" "$2"
}
for name in pointer span; do
  DOTNET_JitDisasm='Rill.Native:Write' DOTNET_JitStdOutFile="$out/$name.txt" run "$name" 0 >/dev/null
  sed -e 's/[[:space:]]*$//' -e '/^$/d' "$out/$name.txt" > "$out/$name.asm"
done
echo 'profile,run,mode,operations,frequency,ticks,allocated' > "$out/calls.csv"
for round in {1..8}; do
  order=(pointer span)
  if (( round%2==0 )); then order=(span pointer); fi
  for name in "${order[@]}"; do run "$name" "$round" >> "$out/calls.csv"; done
done
