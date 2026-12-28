#!/usr/bin/env bash
# CPU sampling build only. No output from this study goes in a throughput ranking.
set -euo pipefail
cd "$(dirname "$0")/.."
app=benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
out=artifacts/turns
if [[ -e $out ]]; then out=$(mktemp -d artifacts/turns.XXXXXXXX); fi
mkdir -p "$out"
echo "Data in $out"
peers=artifacts/peers
case $(uname -m) in
  aarch64) rid=linux-arm64 ;;
  x86_64) rid=linux-x64 ;;
  *) exit 1 ;;
esac
stage=$(mktemp -d "$PWD/artifacts/turn-build.XXXXXXXX")
dir=$stage/artifacts/peers
mkdir -p "$dir"
cp "$peers/cpp-matched" "$dir/"
gcc -O3 -Wall -Wextra -Werror -std=gnu11 -fPIC -shared -DWIRE_NETTLE \
  benchmarks/peers/matched/{wire,sample}.c -lnettle -ldl -o "$dir/librill_wire.so"
dotnet publish benchmarks/peers/RillAot -c Release -r "$rid" -m:1 \
  -p:CppCompilerAndLinker=gcc -p:UseSharedCompilation=false -p:OptimizationPreference=Speed \
  -p:DefineConstants=RILL_REUSE_OUTPUT -p:StripSymbols=false \
  --artifacts-path "$stage/build" -o "$dir/aot-speed"
cpus=${FOUR_CPUS:-$(python3 -c 'import os; print(",".join(map(str, sorted(os.sched_getaffinity(0))[:4])))')}
[[ $cpus =~ ^[0-9]+,[0-9]+,[0-9]+,[0-9]+$ ]] || exit 1
[[ $(tr ',' '\n' <<< "$cpus" | sort -u | wc -l) == 4 ]] || exit 1
export RILL_GC=server RILL_GC_REPORT=1 RILL_AOT_FINISH_BATCH=1
export RILL_WS_IDLE_MS=3000 RILL_WS_ORDER=paired RILL_WS_COMPLETIONS=fifo
export RILL_SERVER_CPUS=$cpus RILL_WS_WORKER_CPUS=$cpus RILL_WS_SENDER_CPUS=$cpus
unset RILL_WS_READ_PROBES RILL_WS_REPLICA_CPUS RILL_NET_CPUS
{
  echo "revision=$(git rev-parse HEAD) mode=diagnostic cpu=ITIMER_VIRTUAL cpus=$cpus policy=SCHED_BATCH warm=3 seconds=8 periods_us=1379,2131"
  uname -srmo
  LC_ALL=C lscpu | grep -E '^(Architecture|Vendor ID|Model name|Thread\(s\) per core|Hypervisor vendor|Virtualization type):'
  lscpu -e=CPU,CORE,SOCKET,CACHE
  dotnet --version
  g++ -dumpfullversion
  pkg-config --modversion nettle
  sha256sum "$app"
  (cd "$dir" && sha256sum cpp-matched librill_wire.so aot-speed/RillAot)
} | tee "$out/manifest.txt"
echo "profile,$(dotnet "$app" pressure header)" | tee "$out/pressure.csv"
echo 'profile,run,samples,image,symbol' > "$out/leaves.csv"
app=$PWD/$app
for run in 1 2; do
  if [[ $run == 1 ]]; then order=(rill cpp); export RILL_LEAF_US=1379
  else order=(cpp rill); export RILL_LEAF_US=2131; fi
  for name in "${order[@]}"; do
    engine=match-cpp
    if [[ $name == rill ]]; then engine=match-aot-speed-wheel; fi
    echo "Trial $run $name"
    log=$out/$name-$run.log
    if ! (cd "$stage" && chrt --batch 0 taskset -c "$cpus" dotnet "$app" pressure \
        "$engine" 4096 8 3 "$run" 4 4 16 1 buffer 0) 2>"$log" | sed "s/^/$name,/" | tee -a "$out/pressure.csv"; then
      grep -v '^PC ' "$log" >&2
      exit 1
    fi
    if [[ $name == rill ]]; then
      grep -q '^RillAot GC=server ' "$log"
      grep -q '^RillAot finish=True timers=HierarchicalWheel' "$log"
    fi
    node scripts/leaf-profile.mjs "$log" "$name" "$run" \
      "$dir"/{cpp-matched,aot-speed/RillAot,librill_wire.so} >> "$out/leaves.csv"
  done
done
cat "$out/leaves.csv"
node scripts/leaf-report.mjs "$out"
cat "$out/summary.md"
