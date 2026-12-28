#!/usr/bin/env bash
# Build peers with scripts/build-matched.sh and scripts/build-aot.sh first.
set -euo pipefail
cd "$(dirname "$0")/.."
out=${RESULTS:-artifacts/resident}
mkdir -p "$out"
if [[ -e $out/manifest.txt ]]; then out=$(mktemp -d "$out/run.XXXXXXXX"); fi
echo "Output in $out" >&2
unset RILL_SERVER_CPUS RILL_WS_WORKER_CPUS
export RILL_GC=server
app=benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
rounds=${ROUNDS:-3}
names=(aot aot-small match-aot match-aot-small match-tokio match-cpp)
if [[ ${MATCH_REUSE:-0} == 1 ]]; then names=(match-aot match-aot-reuse); fi
if [[ ${SAMPLE_ONLY:-0} == 1 ]]; then names=(aot aot-small); fi
if [[ ${REFERENCE:-0} == 1 ]]; then names=(aot-reference "${names[@]}"); fi
workers=2
if [[ ${SINGLE:-0} == 1 ]]; then
  workers=4
  export RILL_WS_WORKER_CPUS=${FOUR_CPUS:-0,1,2,3}
  export RILL_SERVER_CPUS=$RILL_WS_WORKER_CPUS RILL_GC_REPORT=1
  names=(match-aot-speed-wheel match-tokio match-cpp)
fi
{
  echo "rounds=$rounds peers=${names[*]}"
  uname -srmo
  dotnet --version
  if [[ $workers == 4 ]]; then
    echo "cpus=$RILL_SERVER_CPUS"
    LC_ALL=C chrt -p "$$" | sed -n '1s/^.*: /policy=/p'
    sha256sum artifacts/peers/{librill_wire.so,aot-speed/RillAot,cpp-matched,rust/release/tokio-matched} "$app"
  else
    stat -c '%n %s' artifacts/peers/{aot,aot-small}/RillAot
    sha256sum artifacts/peers/{aot/RillAot,aot-small/RillAot,librill_wire.so}
  fi
  if [[ ${MATCH_REUSE:-0} == 1 ]]; then sha256sum artifacts/peers/aot-reuse/RillAot; fi
  if [[ ${REFERENCE:-0} == 1 ]]; then sha256sum artifacts/peers/aot-reference/RillAot; fi
} > "$out/manifest.txt"
dotnet "$app" resident header > "$out/idle.csv"
for ((r=1;r<=rounds;r++)); do
  for mode in resident resident-timed; do
    for ((i=0;i<${#names[@]};i++)); do
      name=${names[(i+r-1)%${#names[@]}]}
      echo "$r $mode $name" >&2
      dotnet "$app" runtime "$name" "$mode" "$workers" 1 1 "$r" >> "$out/idle.csv"
    done
  done
done
