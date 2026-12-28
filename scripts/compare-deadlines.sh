#!/usr/bin/env bash
# Linux x64. Build the .NET solution first. Set NATIVE=1 after build-native.sh.
set -euo pipefail
cd "$(dirname "$0")/.."
app=benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
out=${RESULTS:-artifacts/deadlines}
mkdir -p "$out"
if [[ -e "$out/reset.csv" ]]; then out=$(mktemp -d "$out/run.XXXXXXXX"); fi
echo "Output in $out" >&2
export RILL_GC=server
echo 'engine,run,connections,refreshes,expired,ns_refresh,drain_us,ns_cancel,refresh_alloc_B,entry_B' > "$out/reset.csv"
engines=(heap eager locked wheel)
if [[ ${NATIVE:-0} == 1 ]]; then engines+=(seastar); fi
for r in {1..5}; do
  for size in 1024 65536 1048576; do
    for ((i=0;i<${#engines[@]};i++)); do
      name=${engines[(i+r-1)%${#engines[@]}]}
      if [[ $name == seastar ]]; then
        artifacts/peers/cpp-peer deadlines "$size" "$((4194304/size))" "$r"
      else
        DOTNET_TieredCompilation=0 DOTNET_gcServer=1 dotnet "$app" deadlines "$name" "$size" "$((4194304/size))" "$r"
      fi
    done >> "$out/reset.csv"
  done
done
echo 'index,run,clients,ticks,hz,callbacks,p50_us,p99_us,max_us,late_periods' > "$out/heartbeats.csv"
for index in Heap HierarchicalWheel; do
  RILL_TIMERS="$index" DOTNET_gcServer=1 dotnet "$app" heartbeats | tail -n +2 | sed "s/^/$index,/" >> "$out/heartbeats.csv"
done
echo 'engine,run,clients,seconds,updates,expired,updates_s,cpu_s,cpu_us_update,p50_us,p99_us,p999_us,max_us,miss_50ms,least,most,rss_before_MiB,rss_after_MiB,allocated_B,gen0' > "$out/refresh.csv"
engines=(heap wheel)
if [[ ${NATIVE:-0} == 1 ]]; then engines+=(tokio cpp); fi
for ((r=1;r<=${ROUNDS:-4};r++)); do
  for ((i=0;i<${#engines[@]};i++)); do
    name=${engines[(i+r-1)%${#engines[@]}]}
    dotnet "$app" refresh "$name" 4096 "${REFRESH_SECONDS:-6}" 2 "$r" >> "$out/refresh.csv"
  done
done
