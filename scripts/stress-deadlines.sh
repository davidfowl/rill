#!/usr/bin/env bash
# Server GC on all servers. The heartbeat process hosts both ends of the TCP connections.
set -euo pipefail
cd "$(dirname "$0")/.."
app=benchmarks/Rill.Benchmarks/bin/Release/net10.0/Rill.Benchmarks.dll
out=${RESULTS:-artifacts/stress}
mkdir -p "$out"
if [[ -e "$out/heartbeats-no-tier.csv" || -e "$out/storm.csv" ]]; then out=$(mktemp -d "$out/run.XXXXXXXX"); fi
echo "Output in $out" >&2
export RILL_GC=server
echo 'index,run,clients,ticks,hz,callbacks,p50_us,p99_us,max_us,late_periods' > "$out/heartbeats-no-tier.csv"
echo 'index,run,connections,heap_bytes,heap_growth,rss_bytes,rss_growth,closed' > "$out/memory.csv"
for index in Heap HierarchicalWheel; do
  RILL_TIMERS="$index" DOTNET_gcServer=1 DOTNET_TieredCompilation=0 dotnet "$app" heartbeats |
    tail -n +2 | sed "s/^/$index,/" >> "$out/heartbeats-no-tier.csv"
  RILL_TIMERS="$index" RILL_API=inline-timed dotnet "$app" memory |
    tail -n +2 | sed "s/^/$index,/" >> "$out/memory.csv"
done
DOTNET_gcServer=1 dotnet "$app" storm > "$out/storm.csv"
