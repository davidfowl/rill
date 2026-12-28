#!/usr/bin/env bash
# Repeat only the two Rill hosts from a completed paired dequeue rotation.
set -euo pipefail
cd "$(dirname "$0")/.."
stage=$(realpath "${1:?hosts directory}")
dir=$(realpath "${2:?results directory}")
app=benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
manifest=$dir/manifest.txt
grep -q '^study=dequeue ' "$manifest"
cpus=$(sed -n '1s/.* cpus=\([^ ]*\) layout=paired .*/\1/p' "$manifest")
[[ $cpus =~ ^[0-9]+,[0-9]+,[0-9]+,[0-9]+$ ]]
for file in "$app" "$(dirname "$app")/Rill.dll" artifacts/peers/librill_wire.so; do
  grep -Fx "$(sha256sum "$file")" "$manifest"
done
for name in baseline candidate; do
  grep -Fx "$(cd "$stage" && sha256sum "$name/artifacts/peers/aot-speed/RillAot")" "$manifest"
  [[ $stage/$name/artifacts/peers/librill_wire.so -ef artifacts/peers/librill_wire.so ]]
done
export RILL_GC=server RILL_GC_REPORT=1 RILL_GROUP_SLOTS=0 RILL_AOT_FINISH_BATCH=1
export RILL_WS_IDLE_MS=3000 RILL_WS_ORDER=paired RILL_WS_COMPLETIONS=fifo
export RILL_SERVER_CPUS=$cpus RILL_WS_WORKER_CPUS=$cpus RILL_NET_CPUS=$cpus RILL_WS_SENDER_CPUS=$cpus
unset RILL_WS_READ_PROBES RILL_WS_REPLICA_CPUS RILL_LEAF_US DOTNET_PROCESSOR_COUNT
out=$(mktemp -d "$dir/repeat.XXXXXXXX")
echo "Repeat in $out"
app=$PWD/$app
echo "profile,$(dotnet "$app" pressure header)" | tee "$out/repeat.csv"
for run in {1..8}; do
  rates=(0 300000)
  if (( (run-1)/2%2 )); then rates=(300000 0); fi
  for rate in "${rates[@]}"; do
    order=(baseline candidate)
    if (( (run+rate/300000)%2 == 0 )); then order=(candidate baseline); fi
    for name in "${order[@]}"; do
      log=$out/$run-$rate-$name.log
      (cd "$stage/$name" && chrt --batch 0 taskset -c "$cpus" dotnet "$app" pressure \
        match-aot-speed-wheel 4096 4 2 "$run" 4 4 16 1 buffer "$rate" 2>"$log") \
        | sed "s/^/$name,/" | tee -a "$out/repeat.csv"
      grep -q '^RillAot GC=server processors=4$' "$log"
      grep -q '^RillAot finish=True timers=HierarchicalWheel$' "$log"
      if grep -q '^READY,' "$log"; then exit 1; fi
    done
  done
done
