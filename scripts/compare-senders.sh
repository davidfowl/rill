#!/usr/bin/env bash
# Linux, one matched listener per trial. Run the same client schedules with
# and without probes. Never combine diagnostic rows with ordinary results.
set -euo pipefail
cd "$(dirname "$0")/.."
out=${RESULTS:-artifacts/senders}
rounds=${ROUNDS:-3}
mkdir -p "$out"
if [[ -e $out/manifest.txt ]]; then out=$(mktemp -d "$out/run.XXXXXXXX"); fi
out=$(realpath "$out")
echo "Output in $out" >&2
export RILL_GC=server RILL_GC_REPORT=1 RILL_WS_COMPLETIONS=fifo RILL_WS_IDLE_MS=3000 RILL_WS_ORDER=paired
unset RILL_WS_READ_PROBES RILL_WS_REPLICA_CPUS RILL_GROUP_SLOTS
export RILL_WS_WORKER_CPUS=${FOUR_CPUS:-0,1,2,3}
export RILL_WS_SENDER_CPUS="$RILL_WS_WORKER_CPUS" RILL_SERVER_CPUS="$RILL_WS_WORKER_CPUS"
app=benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
probe=artifacts/sender-trace/bin/Rill.Benchmarks/release/Rill.Benchmarks.dll
# Select the AOT reuse binary without overwriting the per-connection build.
stage=$(mktemp -d "$PWD/artifacts/senders.XXXXXXXX")
mkdir -p "$stage/artifacts/peers"
ln -s "$PWD/artifacts/peers/aot-speed-reuse" "$stage/artifacts/peers/aot-speed"
ln -s "$PWD/artifacts/peers/librill_wire.so" "$stage/artifacts/peers/librill_wire.so"
{
  echo "rounds=$rounds cpus=$RILL_SERVER_CPUS"
  LC_ALL=C chrt -p "$$" | sed -n '1s/^.*: /policy=/p'
  uname -srmo
  lscpu -e=CPU,CORE,CACHE
  if [[ -r /sys/fs/cgroup/cpu.max ]]; then cat /sys/fs/cgroup/cpu.max; fi
  dotnet --version
  rustc --version
  g++ --version | head -1
  sha256sum artifacts/peers/{librill_wire.so,aot-speed-reuse/RillAot,cpp-matched,rust/release/tokio-matched} "$app" "$probe" "$(dirname "$app")/Rill.dll"
} > "$out/manifest.txt"
header=$(dotnet "$app" pressure header)
echo "case,$header" > "$out/pressure.csv"
echo "case,$header" > "$out/diagnostic.csv"
echo "case,lane,phase,frequency,ticks,long_count,long_ticks,max_ticks,onsets,late,longest_run" > "$out/phases.csv"
app=$PWD/$app
probe=$PWD/$probe

trial() {
  local client=$1 mode=$2 run=$3 peer=$4
  local dir=$PWD engine=match-$peer seconds=4 log=$out/$mode-$peer-$run.log
  local window=12 refill=12 rate=300000 extra=()
  if [[ $peer == rill ]]; then dir=$stage; engine=match-aot-speed-wheel; fi
  case $mode in
    fixed|low-fixed) window=16; refill=1 ;;
    full) ;;
    batch) extra=(batch) ;;
    sleep|low-sleep) extra=(sleep) ;;
    *) exit 2 ;;
  esac
  if [[ $mode == low-* ]]; then rate=200000; fi
  if [[ $client == "$probe" ]]; then seconds=8; fi
  echo "$run $peer $mode" >&2
  local args=(pressure "$engine" 4096 "$seconds" 2 "$run" 4 4 "$window" "$refill" buffer "$rate" "${extra[@]}")
  if [[ $client == "$app" ]]; then
    (cd "$dir" && taskset -c "$RILL_WS_SENDER_CPUS" dotnet "$client" "${args[@]}" 2>"$log") |
      sed "s/^/$mode,/" >> "$out/pressure.csv"
    return
  fi
  (cd "$dir" && exec taskset -c "$RILL_WS_SENDER_CPUS" dotnet "$client" "${args[@]}") > "$log" 2>&1 &
  local parent=$! child
  for _ in {1..300}; do
    if grep -q '^MEASURE ' "$log"; then break; fi
    if ! kill -0 "$parent" 2>/dev/null; then cat "$log"; wait "$parent"; exit 1; fi
    sleep .05
  done
  child=$(awk '/^MEASURE /{print $2;exit}' "$log")
  [[ $child =~ ^[0-9]+$ && $(ps -o ppid= -p "$child" | tr -d ' ') == "$parent" ]]
  sleep .5
  node scripts/kernel-sample.mjs "$parent" "$child" "$out/$mode" 6
  wait "$parent"
  sed -n "s/^TRACE,/$mode,/p" "$log" >> "$out/phases.csv"
  sed -n "s/^$engine,/$mode,$engine,/p" "$log" >> "$out/diagnostic.csv"
}
modes=(fixed sleep full batch low-sleep low-fixed)
for mode in "${modes[@]}"; do trial "$probe" "$mode" 0 rill; done
peers=(rill tokio cpp)
for ((r=1;r<=rounds;r++)); do
  for ((j=0;j<${#modes[@]};j++)); do
    mode=${modes[(j+2*r-2)%${#modes[@]}]}
    if [[ $mode == fixed || $mode == sleep ]]; then
      for ((i=0;i<3;i++)); do trial "$app" "$mode" "$r" "${peers[(r+j+i-1)%3]}"; done
    else
      trial "$app" "$mode" "$r" rill
    fi
  done
done
node scripts/sender-report.mjs "$out"
