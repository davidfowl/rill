#!/usr/bin/env bash
# Linux. Compare blocking readers with bounded MSG_DONTWAIT retries.
set -euo pipefail
cd "$(dirname "$0")/.."
out=${RESULTS:-artifacts/wakes}
mkdir -p "$out"
if [[ -e $out/manifest.txt ]]; then out=$(mktemp -d "$out/run.XXXXXXXX"); fi
echo "Output in $out" >&2
export RILL_GC=server RILL_WS_COMPLETIONS=fifo RILL_WS_ORDER=shuffle RILL_WS_IDLE_MS=3000
export RILL_SERVER_CPUS=${RILL_SERVER_CPUS:-1,3}
client=${TWO_CPUS:-0,2}
rounds=${ROUNDS:-3}
workers=${WORKERS:-1}
dotnet build benchmarks/Rill.Benchmarks -c Release -m:1 --artifacts-path "$PWD/artifacts/clock-build" \
  -p:DefineConstants=RILL_TIMING -p:UseSharedCompilation=false
app=artifacts/clock-build/bin/Rill.Benchmarks/release/Rill.Benchmarks.dll
{
  echo "rounds=$rounds workers=$workers server=$RILL_SERVER_CPUS client=$client"
  uname -srmo
  dotnet --version
  sha256sum artifacts/peers/librill_wire.so
} > "$out/manifest.txt"
dotnet "$app" pressure header > "$out/pressure.csv"
echo "engine,run,read_probes,side,thread,operation,samples,cpu_ns,elapsed_ns" > "$out/calls.csv"
probes=(0 8 64)
for ((r=1;r<=rounds;r++)); do
  for ((i=0;i<3;i++)); do
    p=${probes[(r+i-1)%3]}
    echo "round=$r probes=$p" >&2
    file=$out/run-$r-$p.log
    RILL_WS_READ_PROBES="$p" taskset -c "$client" dotnet "$app" pressure match-rill 4096 6 2 "$r" "$workers" 2 36 1 buffer \
      >> "$out/pressure.csv" 2>"$file"
    grep -q '^CLOCK,server,Rill 0,Send,' "$file"
    sed -n "s/^CLOCK,/match-rill,$r,$p,/p" "$file" >> "$out/calls.csv"
  done
done
