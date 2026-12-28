#!/usr/bin/env bash
# Isolate compressed input staging from the other protocol changes.
set -euo pipefail
cd "$(dirname "$0")/.."
source scripts/ws-checkpoints.sh
private=60f48c42814cb9cc72fc408484944de0bccfebe0
shared=5cf9f68d1d0342c801b9b59cc03084a6fb881e32
case $(uname -m) in
  x86_64) rid=linux-x64 ;;
  aarch64) rid=linux-arm64 ;;
  *) exit 1 ;;
esac
mkdir -p artifacts
out=$PWD/artifacts/echo-churn
if [[ -e $out ]]; then out=$(mktemp -d "$out.XXXXXXXX"); fi
mkdir -p "$out"
stage=$(mktemp -d "$PWD/artifacts/echo-build.XXXXXXXX")
cpus=${FOUR_CPUS:-$(python3 -c 'import os; print(",".join(map(str,sorted(os.sched_getaffinity(0))[:4])))')}
[[ $cpus =~ ^[0-9]+,[0-9]+,[0-9]+,[0-9]+$ ]]
IFS=, read -r a b c d <<< "$cpus"
[[ $(printf '%d\n' "$a" "$b" "$c" "$d" | sort -u | wc -l) == 4 ]]
export RILL_SERVER_CPUS=$c,$d RILL_WS_SENDER_CPUS=$a RILL_WS_WORKER_CPUS=$c
export RILL_GC=server RILL_GC_REPORT=1 RILL_WS_GC=1 RILL_AOT_FINISH_BATCH=1 RILL_SAMPLE_WHEEL=1 RILL_WS_EXTENDED=1
unset DOTNET_PROCESSOR_COUNT
echo "Results in $out"
dotnet build benchmarks/Rill.Benchmarks -c Release -m:1 -p:UseSharedCompilation=false \
  --artifacts-path "$stage/build" -o "$stage/client"
for name in private shared; do
  mkdir -p "$stage/$name"
  git archive "${!name}" Directory.Build.props global.json src samples benchmarks/peers/RillAot benchmarks/Rill.Benchmarks \
    | tar -x -C "$stage/$name"
  cp Directory.Build.props global.json "$stage/$name/"
  (cd "$stage/$name" && dotnet publish benchmarks/peers/RillAot -c Release -r "$rid" -m:1 \
    -p:CppCompilerAndLinker=gcc -p:UseSharedCompilation=false -p:OptimizationPreference=Speed \
    --artifacts-path "$stage/build-$name" -o artifacts/peers/aot)
done
{
  echo "private=$private shared=$shared cpus=$cpus"
  echo "clients=4096 cohorts=16 rounds=3 server=1 sender=1"
  uname -srmo
  LC_ALL=C lscpu | grep -E '^(Architecture|Model name|Thread\(s\) per core):'
  dotnet --version
  (cd "$stage" && sha256sum client/Rill.Benchmarks.dll {private,shared}/artifacts/peers/aot/RillAot)
} | tee "$out/churn.txt"
echo 'profile,run,cpu_ticks,phase,allocated_B,gen0,gen1,gen2,pause_ticks,heap_B,rss_B,peak_working_set_B,control_B' | tee "$out/churn.csv"
for r in 1 2 3; do
  names=(private shared)
  if ((r%2==0)); then names=(shared private); fi
  for name in "${names[@]}"; do
    log=$out/$r-$name.log
    if ! cpu=$(cd "$stage/$name" && taskset -c "$a,$b" dotnet "$stage/client/Rill.Benchmarks.dll" echo-lifetime deflate 2>"$log"); then
      cat "$log" >&2; exit 1
    fi
    grep -qx 'RillAot GC=server processors=2' "$log"
    grep -qx 'RillAot finish=True timers=HierarchicalWheel' "$log"
    ws_checkpoints "$log" "$name,$r,$cpu" ready first fourth eighth sixteenth closed | tee -a "$out/churn.csv"
  done
done
