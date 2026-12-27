#!/usr/bin/env bash
# Run from a Release build after preparing the optional peers. See benchmarks/peers.
set -euo pipefail
cd "$(dirname "$0")/.."
out=${RESULTS:-artifacts/runtimes}
if [[ -e "$out/runtime.csv" ]]; then out=$(mktemp -d "$out/run.XXXXXXXX"); fi
mkdir -p "$out"
echo "Output directory $out" >&2
app=benchmarks/Rill.Benchmarks/bin/Release/net10.0/Rill.Benchmarks.dll
engines=(rill tokio netty libuv kestrel)
stride=2
export RILL_GC=${RILL_GC:-server}
echo "$RILL_GC" > "$out/gc.txt"
if [[ -n ${PRIOR_NATIVE:-} ]]; then
  engines=(rill kestrel)
  stride=1
  echo "Reusing Tokio, Netty and libuv rows from an earlier run" >&2
  echo 'Tokio, Netty and libuv measurements come from the earlier comparison on this host.' > "$out/reuse.txt"
  cp "$PRIOR_NATIVE/summary.csv" "$out/previous.csv"
  cp "$PRIOR_NATIVE/gc.txt" "$out/previous-gc.txt"
fi
rounds=${ROUNDS:-3}
workers=${WORKERS:-2}
warm=${WARM_SECONDS:-3}
seconds=${SECONDS_PER_RUN:-3}
ws=${WS_SECONDS:-6}
soak=${SOAK_SECONDS:-0}
if ((rounds < 1 || workers < 1 || warm < 1 || seconds < 1 || ws < 1 || (soak != 0 && soak < 60))); then exit 1; fi
dotnet "$app" fixtures artifacts/peers
echo 'runtime,run,work,workers,clients,warm_s,seconds,operations,ops_s,body_gbps,cpu_s,cpu_cores,cpu_us_op,p50_us,p99_us,p999_us,max_us,miss_50ms,rss_ready_MiB,rss_end_MiB,rss_high_MiB,slowest_client_ops,fastest_client_ops' > "$out/runtime.csv"
echo 'runtime,run,workers,connections,rss_MiB,growth_MiB' > "$out/idle.csv"
for ((r=1;r<=rounds;r++)); do
  for work in http redis ws idle; do
    length=$seconds
    file=runtime
    if [[ $work == ws ]]; then length=$ws; fi
    if [[ $work == idle ]]; then file=idle; fi
    for ((i=0;i<${#engines[@]};i++)); do
      name=${engines[(i+(r-1)*stride)%${#engines[@]}]}
      echo "$r/$rounds $work $name" >&2
      dotnet "$app" runtime "$name" "$work" "$workers" "$length" "$warm" "$r" >> "$out/$file.csv"
    done
  done
done
if ((soak > 0)); then
  head -1 "$out/runtime.csv" > "$out/soak.csv"
  for name in "${engines[@]}"; do
    echo "$soak s WebSocket trial $name" >&2
    dotnet "$app" runtime "$name" ws "$workers" "$soak" "$warm" 1 >> "$out/soak.csv"
  done
fi
if [[ -n ${PRIOR_NATIVE:-} ]]; then
  for file in runtime idle soak; do
    if [[ -e "$out/$file.csv" ]]; then
      grep -E '^(tokio|libuv|netty),' "$PRIOR_NATIVE/$file.csv" >> "$out/$file.csv"
    fi
  done
fi
if [[ ${RUN_QUANTUM:-0} == 1 ]]; then dotnet "$app" quantum > "$out/quantum.csv"; fi
node scripts/runtime-report.mjs "$out" "$rounds"
