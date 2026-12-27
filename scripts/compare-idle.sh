#!/usr/bin/env bash
# Diagnostic Linux build only. Keep the sender order, wire code and FIFO
# reader identical within each study. No changes to normal Release builds.
set -euo pipefail
cd "$(dirname "$0")/.."
out=${RESULTS:-artifacts/idle}
mkdir -p "$out"
if [[ -e $out/manifest.txt ]]; then out=$(mktemp -d "$out/run.XXXXXXXX"); fi
echo "Output in $out" >&2
export RILL_GC=server RILL_WS_COMPLETIONS=fifo RILL_WS_IDLE_MS=3000
unset RILL_WS_READ_PROBES RILL_WS_SENDER_CPUS RILL_WS_WORKER_CPUS
server=${RILL_SERVER_CPUS:-1,3}
client=${TWO_CPUS:-0,2}
if [[ ! $server =~ ^[0-9]+,[0-9]+$ || ! $client =~ ^[0-9]+,[0-9]+$ ||
      $(tr ',' '\n' <<< "$client,$server" | sort -nu | wc -l) != 4 ]]; then
  echo "Choose two pairs of distinct CPU IDs" >&2
  exit 2
fi
shared=$(tr ',' '\n' <<< "$client,$server" | sort -n | paste -sd,)
rounds=${ROUNDS:-3}
dotnet build benchmarks/Rill.Benchmarks -c Release -m:1 --artifacts-path "$PWD/artifacts/idle-build" \
  -p:DefineConstants=RILL_IDLE_PROBES -p:UseSharedCompilation=false
app=artifacts/idle-build/bin/Rill.Benchmarks/release/Rill.Benchmarks.dll
{
  echo "rounds=$rounds server=$server client=$client shared=$shared"
  uname -srmo
  lscpu -e=CPU,CORE,CACHE
  if [[ -r /sys/fs/cgroup/cpu.max ]]; then cat /sys/fs/cgroup/cpu.max; fi
  dotnet --version
  sha256sum artifacts/peers/librill_wire.so "$app" "$(dirname "$app")/Rill.dll"
} > "$out/manifest.txt"
echo "layout,idle_probes,$(dotnet "$app" pressure header)" > "$out/pressure.csv"
function runTrial() {
  local layout=$1 probes=$2 order=$3 workers=$4 window=$5 rate=$6
  local send="$client"
  unset RILL_WS_SENDER_CPUS RILL_WS_WORKER_CPUS
  export RILL_SERVER_CPUS="$server"
  if [[ $layout == shared ]]; then
    send="$shared"
    export RILL_WS_SENDER_CPUS="$shared" RILL_SERVER_CPUS="$shared" RILL_WS_WORKER_CPUS="$shared"
  fi
  echo "$r $layout $probes $order $rate" >&2
  RILL_IDLE_PROBES="$probes" RILL_WS_ORDER="$order" taskset -c "$send" dotnet "$app" pressure \
    match-rill 4096 4 2 "$r" "$workers" "$workers" "$window" 1 buffer "$rate" |
    sed "s/^/$layout,$probes,/" >> "$out/pressure.csv"
}
budgets=(0 4 16)
for ((r=1;r<=rounds;r++)); do
  for ((i=0;i<3;i++)); do
    runTrial split "${budgets[(r+i-1)%3]}" shuffle 2 32 0
  done
  for ((i=0;i<4;i++)); do
    case $(((r+i-1)%4)) in
      0) runTrial shared 0 shuffle 4 8 0 ;;
      1) runTrial shared 0 paired 4 8 0 ;;
      2) runTrial shared 0 paired 4 8 300000 ;;
      3) runTrial shared 0 paired 4 8 330000 ;;
    esac
  done
done
