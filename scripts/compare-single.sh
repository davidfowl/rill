#!/usr/bin/env bash
# Linux matched WebSocket processes. One listener and four worker/sender pairs.
set -euo pipefail
cd "$(dirname "$0")/.."
study=${STUDY:-single}
out=${RESULTS:-artifacts/$study}
app=benchmarks/Rill.Benchmarks/bin/Release/net10.0/Rill.Benchmarks.dll
profiles=(aot-speed tokio cpp)
rounds=${ROUNDS:-3}
case "$study" in
  single)   modes=(unpaced fixed) ;;
  lean)     modes=(unpaced fixed); profiles=(aot-speed-reuse tokio cpp) ;;
  arrivals) modes=(fixed pooled) ;;
  slots)    modes=(0 1); profiles=(aot-slots); rounds=${ROUNDS:-4} ;;
  *) echo "Expected single, arrivals, slots or lean" >&2; exit 1 ;;
esac
mkdir -p "$out"
if [[ -e $out/manifest.txt ]]; then out=$(mktemp -d "$out/run.XXXXXXXX"); fi
out=$(realpath "$out")
echo "Output in $out" >&2
export RILL_GC=server RILL_GC_REPORT=1 RILL_WS_COMPLETIONS=fifo RILL_WS_IDLE_MS=3000 RILL_WS_ORDER=paired
unset RILL_WS_READ_PROBES RILL_WS_REPLICA_CPUS RILL_GROUP_SLOTS
export RILL_WS_WORKER_CPUS=${FOUR_CPUS:-0,1,2,3}
export RILL_WS_SENDER_CPUS="$RILL_WS_WORKER_CPUS" RILL_SERVER_CPUS="$RILL_WS_WORKER_CPUS"
cwd=$PWD
prefix=profile
if [[ $study == slots ]]; then
  prefix=grouped
  # The two orders use exactly the same binary in a private asset directory.
  cwd=$(mktemp -d "$PWD/artifacts/slots.XXXXXXXX")
  mkdir -p "$cwd/artifacts/peers"
  ln -s "$PWD/artifacts/peers/aot-slots" "$cwd/artifacts/peers/aot"
  ln -s "$PWD/artifacts/peers/librill_wire.so" "$cwd/artifacts/peers/librill_wire.so"
elif [[ $study == lean ]]; then
  lean=$(mktemp -d "$PWD/artifacts/lean.XXXXXXXX")
  mkdir -p "$lean/artifacts/peers"
  ln -s "$PWD/artifacts/peers/aot-speed-reuse" "$lean/artifacts/peers/aot-speed"
  ln -s "$PWD/artifacts/peers/librill_wire.so" "$lean/artifacts/peers/librill_wire.so"
fi
{
  echo "rounds=$rounds $study=1 cpus=$RILL_SERVER_CPUS"
  LC_ALL=C chrt -p "$$" | sed -n '1s/^.*: /policy=/p'
  uname -srmo
  lscpu -e=CPU,CORE,CACHE
  if [[ -r /sys/fs/cgroup/cpu.max ]]; then cat /sys/fs/cgroup/cpu.max; fi
  dotnet --version
  if [[ $study == slots ]]; then
    sha256sum artifacts/peers/{librill_wire.so,aot-slots/RillAot} "$app"
  else
    rustc --version
    g++ --version | head -1
    sha256sum artifacts/peers/librill_wire.so "artifacts/peers/${profiles[0]}/RillAot" artifacts/peers/{cpp-matched,rust/release/tokio-matched} "$app" "$(dirname "$app")/Rill.dll"
  fi
} > "$out/manifest.txt"
echo "$prefix,$(dotnet "$app" pressure header)" > "$out/pressure.csv"
app=$PWD/$app
for ((r=1;r<=rounds;r++)); do
  for ((j=0;j<2;j++)); do
    mode=${modes[(r+j-1)%2]}
    for ((i=0;i<${#profiles[@]};i++)); do
      profile=${profiles[(r+i+j-1)%${#profiles[@]}]}
      label=$profile
      engine=match-$profile
      dir=$cwd
      if [[ $profile == aot-speed || $profile == aot-speed-reuse ]]; then engine=match-aot-speed-wheel; fi
      if [[ $profile == aot-speed-reuse ]]; then dir=$lean; fi
      case "$mode" in
        0|1) label=$mode; engine=match-aot-wheel; export RILL_GROUP_SLOTS="$mode"; args=(0) ;;
        unpaced) args=(0) ;;
        fixed) args=(300000) ;;
        pooled) args=(300000 pooled) ;;
      esac
      echo "$r $profile $mode" >&2
      (cd "$dir" && taskset -c "$RILL_WS_SENDER_CPUS" dotnet "$app" pressure \
        "$engine" 4096 4 2 "$r" 4 4 16 1 buffer "${args[@]}") | sed "s/^/$label,/" >> "$out/pressure.csv"
    done
  done
done
node scripts/locality-report.mjs "$out"
