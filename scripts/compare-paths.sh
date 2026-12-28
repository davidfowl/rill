#!/usr/bin/env bash
# Linux x64. Run scripts/build-peers.sh first. Optional argument is a built 0.4 tree.
set -euo pipefail
cd "$(dirname "$0")/.."
app=benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
out=${RESULTS:-artifacts/paths}
if [[ -e "$out/network.csv" ]]; then out=$(mktemp -d "$out/run.XXXXXXXX"); fi
mkdir -p "$out"
echo "Output directory $out" >&2
export RILL_GC=server
rounds=${ROUNDS:-4}
seconds=${SECONDS_PER_RUN:-3}
warm=${WARM_SECONDS:-2}
ws=${WS_SECONDS:-6}
((rounds>0 && seconds>0 && warm>0 && ws>0))
dotnet "$app" fixtures artifacts/peers
echo 'runtime,run,work,workers,clients,warm_s,seconds,operations,ops_s,body_gbps,cpu_s,cpu_cores,cpu_us_op,p50_us,p99_us,p999_us,max_us,miss_50ms,rss_ready_MiB,rss_end_MiB,rss_high_MiB,slowest_client_ops,fastest_client_ops' > "$out/network.csv"
echo 'runtime,run,workers,seconds,downloads,body_gbps,cpu_s,download_p99_us,probes,probe_rtt_p99_us,probe_p99_us,probe_p999_us,probe_max_us,miss_50ms,slowest,fastest,rss_end_MiB' > "$out/mixed.csv"
for ((r=1;r<=rounds;r++)); do
  for work in http mixed redis ws; do
    length=$seconds
    file=network
    case "$work" in
      http|mixed)
        names=(rill tokio shared tokio-shared bulk shared-bulk)
        if [[ $work == mixed ]]; then file=mixed; fi;;
      redis|ws)
        names=(rill tokio)
        if [[ -n ${1:-} ]]; then names+=(previous); fi
        if [[ $work == ws ]]; then length=$ws; fi;;
    esac
    for ((i=0;i<${#names[@]};i++)); do
      name=${names[(i+r-1)%${#names[@]}]}
      echo "$r/$rounds $work $name" >&2
      if [[ $name == previous ]]; then
        row=$(dotnet "$1/$app" runtime rill "$work" 2 "$length" "$warm" "$r")
        echo "previous,${row#*,}" >> "$out/$file.csv"
      else
        dotnet "$app" runtime "$name" "$work" 2 "$length" "$warm" "$r" >> "$out/$file.csv"
      fi
    done
  done
done
node scripts/path-report.mjs "$out" "$rounds"
