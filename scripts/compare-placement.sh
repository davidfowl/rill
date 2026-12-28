#!/usr/bin/env bash
# Linux diagnostic. Two disjoint CPU pairs. E.g. 0 and 1 share an L2,
# and 2 and 3 share another L2 according to this guest's topology.
set -euo pipefail
cd "$(dirname "$0")/.."
out=${RESULTS:-artifacts/placement}
mkdir -p "$out"
if [[ -e $out/manifest.txt ]]; then out=$(mktemp -d "$out/run.XXXXXXXX"); fi
echo "Output in $out" >&2
export RILL_GC=server RILL_WS_COMPLETIONS=fifo RILL_WS_IDLE_MS=3000
unset RILL_WS_READ_PROBES RILL_WS_WORKER_CPUS RILL_WS_SENDER_CPUS
export RILL_SERVER_CPUS=${RILL_SERVER_CPUS:-1,3}
client=${TWO_CPUS:-0,2}
if [[ ! $client =~ ^[0-9]+,[0-9]+$ || ! $RILL_SERVER_CPUS =~ ^[0-9]+,[0-9]+$ ]]; then
  echo "Expected two comma-separated CPU IDs for each process" >&2
  exit 2
fi
if [[ $(tr ',' '\n' <<< "$client,$RILL_SERVER_CPUS" | sort -nu | wc -l) != 4 ]]; then
  echo "Select four distinct CPUs for this experiment" >&2
  exit 2
fi
rounds=${ROUNDS:-3}
app=benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
{
  echo "rounds=$rounds server=$RILL_SERVER_CPUS client=$client"
  uname -srmo
  lscpu -e=CPU,CORE,CACHE
  if [[ -r /sys/fs/cgroup/cpu.max ]]; then cat /sys/fs/cgroup/cpu.max; fi
  dotnet --version
  sha256sum artifacts/peers/librill_wire.so
} > "$out/manifest.txt"
printf 'placement,' > "$out/pressure.csv"
dotnet "$app" pressure header >> "$out/pressure.csv"
places=(mask aligned crossed)
for ((r=1;r<=rounds;r++)); do
  for ((i=0;i<3;i++)); do
    p=${places[(r+i-1)%3]}
    unset RILL_WS_WORKER_CPUS RILL_WS_SENDER_CPUS
    if [[ $p != mask ]]; then
      export RILL_WS_SENDER_CPUS="$client" RILL_WS_WORKER_CPUS="$RILL_SERVER_CPUS"
      if [[ $p == crossed ]]; then export RILL_WS_WORKER_CPUS="${RILL_SERVER_CPUS#*,},${RILL_SERVER_CPUS%,*}"; fi
    fi
    orders=(shuffle paired)
    if (( (r+i)%2 == 0 )); then orders=(paired shuffle); fi
    for order in "${orders[@]}"; do
      echo "$r $p $order" >&2
      RILL_WS_ORDER="$order" taskset -c "$client" dotnet "$app" pressure match-rill 4096 4 2 "$r" 2 2 32 1 buffer |
        sed "s/^/$p,/" >> "$out/pressure.csv"
    done
  done
done
