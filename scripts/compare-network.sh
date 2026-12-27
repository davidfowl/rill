#!/usr/bin/env bash
# Match listener placement across the HTTP and pipelined Redis peers.
set -euo pipefail
cd "$(dirname "$0")/.."
layout=${LAYOUT:-paired}
out=${RESULTS:-artifacts/network-$layout}
mkdir -p "$out"
if [[ -e $out/manifest.txt ]]; then out=$(mktemp -d "$out/run.XXXXXXXX"); fi
echo "Output in $out" >&2
export RILL_GC=server RILL_GC_REPORT=1 RILL_SERVER_CPUS=${FOUR_CPUS:-0,1,2,3}
unset RILL_WS_WORKER_CPUS RILL_WS_REPLICA_CPUS RILL_WS_SENDER_CPUS RILL_NET_CPUS
case $layout in
  paired) export RILL_NET_CPUS=$RILL_SERVER_CPUS ;;
  shared) ;;
  *) echo "Expected LAYOUT=paired or shared" >&2; exit 2 ;;
esac
rounds=${ROUNDS:-3}
app=benchmarks/Rill.Benchmarks/bin/Release/net10.0/Rill.Benchmarks.dll
{
  echo "rounds=$rounds layout=$layout cpus=$RILL_SERVER_CPUS"
  uname -srmo
  lscpu -e=CPU,CORE,CACHE
  if [[ -r /sys/fs/cgroup/cpu.max ]]; then cat /sys/fs/cgroup/cpu.max; fi
  dotnet --version
  rustc --version
  g++ -dumpfullversion
  sha256sum artifacts/peers/{librill_wire.so,http.bin,redis.bin,aot-speed/RillAot,cpp-matched,rust/release/tokio-matched} "$app"
} > "$out/manifest.txt"
echo "policy,$(dotnet "$app" network header)" > "$out/network.csv"
works=(http redis)
policies=(other batch)
names=(match-aot-speed-wheel match-tokio match-cpp)
for ((r=1;r<=rounds;r++)); do
  for ((w=0;w<2;w++)); do
    work=${works[(r+w-1)%2]}
    for ((p=0;p<2;p++)); do
      policy=${policies[(r+w+p-1)%2]}
      for ((i=0;i<3;i++)); do
        name=${names[(r+w+p+i-1)%3]}
        echo "$r $work $policy $name" >&2
        chrt --"$policy" 0 taskset -c "$RILL_SERVER_CPUS" dotnet "$app" network "$name" "$work" 4 4 2 "$r" |
          sed "s/^/$policy,/" >> "$out/network.csv"
      done
    done
  done
done
node scripts/network-report.mjs "$out"
