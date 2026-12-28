#!/usr/bin/env bash
# Run the selected pair again on the same host, using the same binaries.
set -euo pipefail
cd "$(dirname "$0")/.."
initial=${1:-artifacts/http-copy}
app=$PWD/benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
stage=$PWD/artifacts/http-copy-host
cpus=$(sed -n '1s/.* cpus=\([0-9,]*\) .*/\1/p' "$initial/manifest.txt")
[[ $cpus =~ ^[0-9]+,[0-9]+,[0-9]+,[0-9]+$ ]]
grep -E '^[0-9a-f]{64}  ' "$initial/manifest.txt" | sha256sum -c -
out=$PWD/artifacts/http-repeat
if [[ -e $out ]]; then out=$(mktemp -d "$out.XXXXXXXX"); fi
mkdir -p "$out"
echo "Data in $out"
{
  echo "revision=$(git rev-parse HEAD) cpus=$cpus workers=4 clients=8 rounds=12 warm=2 seconds=4 policy=SCHED_BATCH"
  echo "initial=$(sha256sum "$initial/manifest.txt" | cut -d' ' -f1) sources=array,88"
  grep -E '^[0-9a-f]{64}  ' "$initial/manifest.txt"
} > "$out/manifest.txt"
export RILL_GC=server RILL_GC_REPORT=1 RILL_AOT_FINISH_BATCH=1 RILL_GROUP_SLOTS=0
export RILL_SERVER_CPUS=$cpus RILL_NET_CPUS=$cpus
unset DOTNET_PROCESSOR_COUNT RILL_WS_WORKER_CPUS RILL_WS_REPLICA_CPUS RILL_WS_SENDER_CPUS
unset RILL_HTTP_OFFSET RILL_TRACE_NETWORK
echo "placement,offset,$(dotnet "$app" network header)" > "$out/network.csv"
cd "$stage"
for r in {1..12}; do
  if (( r % 2 )); then order=(88 array); else order=(array 88); fi
  for name in "${order[@]}"; do
    echo "Trial $r $name"
    log=$out/$r-$name
    RILL_HTTP_SOURCE=$name chrt --batch 0 taskset -c "$cpus" dotnet "$app" network \
      match-aot-speed-wheel http 4 4 2 "$r" > "$log.row" 2> "$log.log"
    grep -q '^RillAot GC=server ' "$log.log"
    grep -qx 'RillAot finish=True timers=HierarchicalWheel' "$log.log"
    offset=$(sed -n 's/^OFFSET,//p' "$log.log")
    [[ $offset =~ ^[0-9]+$ ]]
    sed "s/^/$name,$offset,/" "$log.row" >> "$out/network.csv"
  done
done
