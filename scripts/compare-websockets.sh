#!/usr/bin/env bash
# Compare the real C# /state endpoint. The matched transport study uses
# a different shared native parser and cannot measure these changes.
set -euo pipefail
cd "$(dirname "$0")/.."
base=67159f468d87540a7e534319c92f875711c0707a
revision=$(git rev-parse HEAD)
case $(uname -m) in
  x86_64) rid=linux-x64 ;;
  aarch64) rid=linux-arm64 ;;
  *) exit 1 ;;
esac
out=artifacts/websockets
if [[ -e $out ]]; then out=$(mktemp -d "$out.XXXXXXXX"); fi
mkdir -p "$out"
echo "Results in $out"
stage=$(mktemp -d "$PWD/artifacts/ws-build.XXXXXXXX")
cpus=${FOUR_CPUS:-$(python3 -c 'import os; print(",".join(map(str, sorted(os.sched_getaffinity(0))[:4])))')}
[[ $cpus =~ ^[0-9]+,[0-9]+,[0-9]+,[0-9]+$ ]]
IFS=, read -r a b c d <<< "$cpus"
[[ $(printf '%d\n' "$a" "$b" "$c" "$d" | sort -u | wc -l) == 4 ]]
export RILL_SERVER_CPUS=$c,$d RILL_WS_SENDER_CPUS=$a,$b RILL_GC=server RILL_GC_REPORT=1
export RILL_WS_IDLE_MS=3000 RILL_WS_ORDER=shuffle RILL_WS_COMPLETIONS=fifo
export RILL_AOT_FINISH_BATCH=1 RILL_SAMPLE_WHEEL=1 RILL_WS_PACED_WARMUP=1
unset RILL_WS_WORKER_CPUS RILL_WS_REPLICA_CPUS RILL_WS_READ_PROBES DOTNET_PROCESSOR_COUNT
app=$PWD/benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
dotnet build benchmarks/Rill.Benchmarks -c Release -m:1 -p:UseSharedCompilation=false
for name in baseline candidate; do
  ref=$revision
  if [[ $name == baseline ]]; then ref=$base; fi
  mkdir -p "$stage/$name"
  git archive "$ref" Directory.Build.props global.json src samples benchmarks/peers/RillAot benchmarks/Rill.Benchmarks \
    | tar -x -C "$stage/$name"
  cp Directory.Build.props global.json "$stage/$name/"
  (cd "$stage/$name" && dotnet publish benchmarks/peers/RillAot -c Release -r "$rid" -m:1 \
    -p:CppCompilerAndLinker=gcc -p:UseSharedCompilation=false -p:OptimizationPreference=Speed \
    --artifacts-path "$stage/build-$name" -o artifacts/peers/aot)
done
{
  echo "baseline=$base candidate=$revision client=$a,$b server=$c,$d"
  echo "compiler=NativeAOT gc=server wheel=1 finish=1 rounds=4 warm=2 seconds=4"
  uname -srmo
  LC_ALL=C lscpu | grep -E '^(Architecture|Vendor ID|Model name|Thread\(s\) per core|Hypervisor vendor|Virtualization type):'
  lscpu -e=CPU,CORE,SOCKET,CACHE
  dotnet --version
  sha256sum "${app#"$PWD"/}"
  (cd "$stage" && sha256sum {baseline,candidate}/artifacts/peers/aot/RillAot)
} | tee "$out/manifest.txt"
for kind in pressure resident; do
  echo "profile,$(dotnet "$app" "$kind" header)" | tee "$out/$kind.csv"
done
for r in 1 2 3 4; do
  for work in saturated paced idle; do
    names=(baseline candidate)
    if ((r%2==0)); then names=(candidate baseline); fi
    for name in "${names[@]}"; do
      case $work in
        saturated) file=pressure; args=(pressure aot 4096 4 2 "$r" 2 2 16 1 buffer 0) ;;
        paced) file=pressure; args=(pressure aot 4096 4 2 "$r" 2 2 16 8 buffer 300000 pooled-batch) ;;
        idle) file=resident; args=(runtime aot resident-timed 2 1 1 "$r") ;;
      esac
      echo "Trial $r $work $name"
      log=$PWD/$out/$r-$work-$name.log
      if ! (cd "$stage/$name" && taskset -c "$a,$b" dotnet "$app" "${args[@]}" 2>"$log") \
        | sed "s/^/$name,/" | tee -a "$out/$file.csv"; then cat "$log" >&2; exit 1; fi
      grep -qx 'RillAot GC=server processors=2' "$log"
      grep -qx 'RillAot finish=True timers=HierarchicalWheel' "$log"
      if [[ $work == paced ]]; then grep -qx 'PRIMED,37500' "$log"; fi
    done
  done
done
node scripts/websocket-report.mjs "$out"
cat "$out/summary.md"
