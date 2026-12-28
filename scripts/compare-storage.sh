#!/usr/bin/env bash
# Use identical TCP clients and one speed-optimized wheel host per trial.
set -euo pipefail
cd "$(dirname "$0")/.."
out=${RESULTS:-artifacts/storage}
mkdir -p "$out"
if [[ -e $out/manifest.txt ]]; then out=$(mktemp -d "$out/run.XXXXXXXX"); fi
out=$(realpath "$out")
echo "Output in $out" >&2
export RILL_GC=server RILL_GC_REPORT=1 RILL_WS_COMPLETIONS=fifo RILL_WS_IDLE_MS=3000 RILL_WS_ORDER=paired
unset RILL_WS_READ_PROBES RILL_WS_REPLICA_CPUS RILL_GROUP_SLOTS
export RILL_WS_WORKER_CPUS=${FOUR_CPUS:-0,1,2,3}
export RILL_WS_SENDER_CPUS="$RILL_WS_WORKER_CPUS" RILL_SERVER_CPUS="$RILL_WS_WORKER_CPUS"
rounds=${ROUNDS:-3}
app=benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
profiles=(aot-speed-base aot-speed aot-speed-reuse)
stage=$(mktemp -d "$PWD/artifacts/storage.XXXXXXXX")
for profile in "${profiles[@]}"; do
  assets=$stage/$profile/artifacts/peers
  mkdir -p "$assets"
  ln -s "$PWD/artifacts/peers/$profile" "$assets/aot-speed"
  ln -s "$PWD/artifacts/peers/librill_wire.so" "$assets/librill_wire.so"
done
{
  echo "rounds=$rounds storage=1 cpus=$RILL_SERVER_CPUS"
  LC_ALL=C chrt -p "$$" | sed -n '1s/^.*: /policy=/p'
  uname -srmo
  lscpu -e=CPU,CORE,CACHE
  if [[ -r /sys/fs/cgroup/cpu.max ]]; then cat /sys/fs/cgroup/cpu.max; fi
  dotnet --version
  stat -c '%n %s' artifacts/peers/{aot-speed-base,aot-speed,aot-speed-reuse}/RillAot
  sha256sum artifacts/peers/{librill_wire.so,aot-speed-base/RillAot,aot-speed/RillAot,aot-speed-reuse/RillAot} "$app"
} > "$out/manifest.txt"
echo "profile,$(dotnet "$app" pressure header)" > "$out/pressure.csv"
dotnet "$app" resident header > "$out/idle.csv"
app=$PWD/$app
for ((r=1;r<=rounds;r++)); do
  for ((i=0;i<3;i++)); do
    profile=${profiles[(r+i-1)%3]}
    echo "$r $profile" >&2
    (
      cd "$stage/$profile"
      taskset -c "$RILL_WS_SENDER_CPUS" dotnet "$app" runtime match-aot-speed-wheel resident-timed 4 1 1 "$r" |
        sed "s/^match-aot-speed-wheel,/$profile,/" >> "$out/idle.csv"
      taskset -c "$RILL_WS_SENDER_CPUS" dotnet "$app" pressure match-aot-speed-wheel 4096 4 2 "$r" 4 4 16 1 buffer 0 |
        sed "s/^/$profile,/" >> "$out/pressure.csv"
    )
  done
done
node scripts/locality-report.mjs "$out"
