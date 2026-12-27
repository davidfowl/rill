#!/usr/bin/env bash
# Compare two build profiles of the same AOT WebSocket host and wheel.
# Run under chrt --batch 0 after building matched peers and both AOT profiles.
set -euo pipefail
cd "$(dirname "$0")/.."
out=${RESULTS:-artifacts/codegen}
mkdir -p "$out"
if [[ -e $out/manifest.txt ]]; then out=$(mktemp -d "$out/run.XXXXXXXX"); fi
out=$(realpath "$out")
echo "Output in $out" >&2
export RILL_GC=server RILL_GC_REPORT=1 RILL_WS_COMPLETIONS=fifo RILL_WS_IDLE_MS=3000 RILL_WS_ORDER=paired
unset RILL_WS_READ_PROBES RILL_WS_WORKER_CPUS RILL_SERVER_CPUS
export RILL_WS_REPLICA_CPUS=${FOUR_CPUS:-0,1,2,3}
export RILL_WS_SENDER_CPUS="$RILL_WS_REPLICA_CPUS"
peers=${MATCH_PEERS:-0}
if [[ $peers == 1 ]]; then
  rounds=${ROUNDS:-3}
  profiles=(aot-speed tokio cpp)
  rates=(0 300000)
  study=optimized
else
  rounds=${ROUNDS:-4}
  profiles=(aot aot-speed)
  rates=(0)
  study=codegen
fi
app=$PWD/benchmarks/Rill.Benchmarks/bin/Release/net10.0/Rill.Benchmarks.dll
# Resolve the benchmark's relative assets beneath a private working directory.
# Both hosts still use the very same wire library and the original client.
stage=$(mktemp -d "$PWD/artifacts/codegen.XXXXXXXX")
for profile in aot aot-speed; do
  assets=$stage/$profile/artifacts/peers
  mkdir -p "$assets"
  ln -s "$PWD/artifacts/peers/$profile" "$assets/aot"
  ln -s "$PWD/artifacts/peers/librill_wire.so" "$assets/librill_wire.so"
done
{
  echo "rounds=$rounds $study=1 cpus=$RILL_WS_REPLICA_CPUS"
  LC_ALL=C chrt -p "$$" | sed -n '1s/^.*: /policy=/p'
  uname -srmo
  lscpu -e=CPU,CORE,CACHE
  if [[ -r /sys/fs/cgroup/cpu.max ]]; then cat /sys/fs/cgroup/cpu.max; fi
  dotnet --version
  stat -c '%n %s' artifacts/peers/{aot,aot-speed}/RillAot
  sha256sum artifacts/peers/{librill_wire.so,aot/RillAot,aot-speed/RillAot} benchmarks/Rill.Benchmarks/bin/Release/net10.0/Rill.Benchmarks.dll
  if [[ $peers == 1 ]]; then sha256sum artifacts/peers/{cpp-matched,rust/release/tokio-matched}; fi
} > "$out/manifest.txt"
echo "profile,$(dotnet "$app" pressure-shards header)" > "$out/pressure.csv"
for ((r=1;r<=rounds;r++)); do
  for ((j=0;j<${#rates[@]};j++)); do
    rate=${rates[(r+j-1)%${#rates[@]}]}
    for ((i=0;i<${#profiles[@]};i++)); do
      profile=${profiles[(r+i+j-1)%${#profiles[@]}]}
      case $profile in
        aot|aot-speed) cwd=$stage/$profile; engine=match-aot-wheel ;;
        tokio|cpp) cwd=$PWD; engine=match-$profile ;;
      esac
      echo "$r $profile $rate" >&2
      (cd "$cwd" && taskset -c "$RILL_WS_SENDER_CPUS" dotnet "$app" pressure-shards \
        "$engine" 4096 4 2 "$r" 4 4 16 1 buffer "$rate") | sed "s/^/$profile,/" >> "$out/pressure.csv"
    done
  done
done
