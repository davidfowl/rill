#!/usr/bin/env bash
# Build separately so regular benchmarks have no probes or timing branches.
set -euo pipefail
unset RILL_WS_READ_PROBES
cd "$(dirname "$0")/.."
out=${RESULTS:-artifacts/calls}
mkdir -p "$out"
if [[ -e $out/manifest.txt ]]; then out=$(mktemp -d "$out/run.XXXXXXXX"); fi
echo "Output in $out" >&2
export RILL_GC=server RILL_WS_ORDER=shuffle RILL_WS_IDLE_MS=3000 RILL_WS_COMPLETIONS=fifo
export RILL_SERVER_CPUS=${RILL_SERVER_CPUS:-1,3}
clients=${TWO_CPUS:-0,2}
workers=${WORKERS:-1}
rounds=${ROUNDS:-3}
client_only=${CLIENT_ONLY:-0}
if [[ $client_only == 1 ]]; then
  # The normal server binaries are uninstrumented in every language.
  unset RILL_SERVER_CPUS
  workers=2
  window=32
  peers=(match-aot match-tokio match-cpp)
  launch=()
else
  window=36
  peers=(match-rill match-limit match-batch)
  launch=(taskset -c "$clients")
fi
dotnet build benchmarks/Rill.Benchmarks -c Release -m:1 --artifacts-path "$PWD/artifacts/clock-build" \
  -p:DefineConstants=RILL_TIMING -p:UseSharedCompilation=false
app=artifacts/clock-build/bin/Rill.Benchmarks/release/Rill.Benchmarks.dll
{
  if [[ $client_only == 1 ]]; then
    echo "rounds=$rounds workers=$workers client_only=1 window=$window"
    sha256sum artifacts/peers/{aot/RillAot,cpp-matched,rust/release/tokio-matched}
    grep '^Cpus_allowed_list' /proc/self/status
    if [[ -r /sys/fs/cgroup/cpu.max ]]; then cat /sys/fs/cgroup/cpu.max; fi
  else
    echo "rounds=$rounds workers=$workers server=$RILL_SERVER_CPUS client=$clients"
  fi
  uname -srmo
  dotnet --version
  sha256sum artifacts/peers/librill_wire.so
} > "$out/manifest.txt"
dotnet "$app" pressure header > "$out/pressure.csv"
echo "engine,run,side,thread,operation,samples,cpu_ns,elapsed_ns" > "$out/calls.csv"
for ((r=1;r<=rounds;r++)); do
  for ((i=0;i<${#peers[@]};i++)); do
    name=${peers[(i+r-1)%${#peers[@]}]}
    echo "$name $r" >&2
    file=$out/$name-$r.log
    "${launch[@]}" dotnet "$app" pressure "$name" 4096 6 2 "$r" "$workers" 2 "$window" 1 buffer \
      >> "$out/pressure.csv" 2>"$file"
    if [[ $client_only != 1 ]]; then grep -q '^CLOCK,server,Rill 0,Send,' "$file"; fi
    grep -q '^CLOCK,client,Generator 0,Receive,' "$file"
    sed -n "s/^CLOCK,/$name,$r,/p" "$file" >> "$out/calls.csv"
  done
done
