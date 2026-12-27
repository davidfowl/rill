#!/usr/bin/env bash
# Build with scripts/build-matched.sh first. Run one server at a time.
set -euo pipefail
unset RILL_WS_READ_PROBES RILL_WS_WORKER_CPUS RILL_WS_SENDER_CPUS
cd "$(dirname "$0")/.."
app=benchmarks/Rill.Benchmarks/bin/Release/net10.0/Rill.Benchmarks.dll
out=${RESULTS:-artifacts/matched}
mkdir -p "$out"
if [[ -e "$out/manifest.txt" ]]; then out=$(mktemp -d "$out/run.XXXXXXXX"); fi
echo "Output in $out" >&2
export RILL_GC=server RILL_WS_IDLE_MS=3000
unset RILL_SERVER_CPUS RILL_WS_COMPLETIONS
read -ra peers <<< "${PEERS:-match-rill match-tokio match-cpp}"
for name in "${peers[@]}"; do
  case "$name" in
    match-rill|match-aot|match-aot-small|match-aot-reuse|match-tokio|match-cpp|match-wheel|match-edge|match-oneshot|match-steal|match-adaptive) ;;
    *) echo "Expected a matched server, got $name" >&2; exit 2 ;;
  esac
done
if [[ " ${peers[*]} " == *" match-aot-reuse "* ]]; then
  for name in "${peers[@]}"; do
    if [[ $name != match-aot && $name != match-aot-reuse ]]; then
      echo "Compare output reuse only against its standard Native AOT control" >&2
      exit 2
    fi
  done
fi
read -ra studies <<< "${STUDIES:-order senders pace network}"
rounds=${ROUNDS:-3}
{
  echo "studies=${studies[*]} rounds=$rounds peers=${peers[*]}"
  uname -srmo
  dotnet --version
  rustc --version
  g++ -dumpfullversion
  sha256sum artifacts/peers/{librill_wire.so,http.bin,redis.bin}
  taskset -pc $$
  if [[ -r /sys/fs/cgroup/cpu.max ]]; then cat /sys/fs/cgroup/cpu.max; fi
} > "$out/manifest.txt"
pressure() {
  local order=$1 senders=$2 window=$3 refill=$4 rate=$5
  if [[ ! -f "$out/$study.csv" ]]; then dotnet "$app" pressure header > "$out/$study.csv"; fi
  RILL_WS_ORDER="$order" dotnet "$app" pressure "$name" 4096 4 2 "$r" 2 "$senders" "$window" "$refill" buffer "$rate" >> "$out/$study.csv"
}
for study in "${studies[@]}"; do
  case "$study" in
    policies) configs=(rolling) ;;
    order) configs=(linear shuffle) ;;
    senders) configs=(1 2 4 8) ;;
    pace) configs=(150000 200000 300000) ;;
    network)
      configs=(http redis idle)
      head -1 benchmarks/results/paths/network.csv > "$out/network.csv"
      head -1 benchmarks/results/server-gc/idle.csv > "$out/idle.csv" ;;
    *) exit 2 ;;
  esac
  for ((r=1;r<=rounds;r++)); do
    for ((j=0;j<${#configs[@]};j++)); do
      config=${configs[(j+r-1)%${#configs[@]}]}
      for ((i=0;i<${#peers[@]};i++)); do
        name=${peers[(i+r-1)%${#peers[@]}]}
        echo "$study $r $config $name" >&2
        case "$study" in
          policies) pressure shuffle 2 32 1 0 ;;
          order) pressure "$config" 2 64 64 0 ;;
          senders) pressure shuffle "$config" "$((64/config))" 1 0 ;;
          pace) pressure shuffle 2 16 1 "$config" ;;
          network)
            file=network
            if [[ $config == idle ]]; then file=idle; fi
            dotnet "$app" runtime "$name" "$config" 2 3 2 "$r" >> "$out/$file.csv" ;;
        esac
      done
    done
  done
done
