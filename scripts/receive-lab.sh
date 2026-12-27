#!/usr/bin/env bash
# Run after scripts/build-matched.sh on a Linux x64 machine with four CPUs.
# Baseline and candidate have identical compiler options and one shared parser.
set -euo pipefail
cd "$(dirname "$0")/.."
root=$PWD
relative=benchmarks/Rill.Benchmarks/bin/Release/net10.0/Rill.Benchmarks.dll
app=$root/$relative
out=$root/artifacts/receive
if [[ -e $out ]]; then out=$(mktemp -d "$root/artifacts/receive.XXXXXXXX"); fi
mkdir -p "$out"
echo "Data in $out"
base=23095c30b8f69016d5724eebe095b8a7e2e285c0
stage=$(mktemp -d "$root/artifacts/hosts.XXXXXXXX")
mkdir "$stage/baseline"
git archive "$base" Directory.Build.props global.json src samples benchmarks | tar -x -C "$stage/baseline"
for name in baseline candidate; do
  src=$root
  if [[ $name == baseline ]]; then src=$stage/baseline; fi
  dst=$stage/$name/artifacts/peers
  (cd "$src" && dotnet publish benchmarks/peers/RillAot -c Release -r linux-x64 -m:1 \
    -p:CppCompilerAndLinker=gcc -p:UseSharedCompilation=false -p:OptimizationPreference=Speed \
    -p:DefineConstants=RILL_SLOT_STUDY%3BRILL_REUSE_OUTPUT \
    --artifacts-path "$stage/build-$name" -o "$dst/aot-speed")
  ln -s "$root"/artifacts/peers/{librill_wire.so,http.bin,redis.bin} "$dst/"
done

# Select explicitly allowed CPUs. Do not report a four-pair run with fewer.
cpus=${FOUR_CPUS:-$(python3 -c 'import os; print(",".join(map(str, sorted(os.sched_getaffinity(0))[:4])))')}
[[ $cpus =~ ^[0-9]+,[0-9]+,[0-9]+,[0-9]+$ ]] || { echo "Need four allowed logical CPUs" >&2; exit 1; }
export RILL_GC=server RILL_GC_REPORT=1 RILL_GROUP_SLOTS=0 RILL_AOT_FINISH_BATCH=1
export RILL_WS_IDLE_MS=3000 RILL_WS_ORDER=paired RILL_WS_COMPLETIONS=fifo
export RILL_SERVER_CPUS=$cpus RILL_WS_WORKER_CPUS=$cpus RILL_NET_CPUS=$cpus RILL_WS_SENDER_CPUS=$cpus
unset RILL_WS_READ_PROBES RILL_WS_REPLICA_CPUS
{
  echo "baseline=$base candidate=$(git rev-parse HEAD) cpus=$cpus rounds=4 warm=2 seconds=4 policy=SCHED_BATCH"
  uname -srmo
  lscpu -e=CPU,CORE,SOCKET,CACHE
  if [[ -r /sys/fs/cgroup/cpu.max ]]; then cat /sys/fs/cgroup/cpu.max; fi
  dotnet --version
  rustc --version
  g++ -dumpfullversion
  sha256sum artifacts/peers/{librill_wire.so,http.bin,redis.bin,cpp-matched,rust/release/tokio-matched} \
    "$relative" benchmarks/Rill.Benchmarks/bin/Release/net10.0/Rill.dll
  (cd "$stage" && sha256sum {baseline,candidate}/artifacts/peers/aot-speed/RillAot)
} | tee "$out/manifest.txt"
for kind in pressure network resident; do
  echo "profile,$(dotnet "$app" "$kind" header)" | tee "$out/$kind.csv"
done
echo "profile,run,mode,finish,turns,polls,events,repeats" > "$out/lifetime.csv"

# A balanced order. Each profile occupies each position and follows every
# other profile once within the four rounds of each workload.
profiles=(baseline candidate tokio cpp)
order=(0 1 3 2)
works=(saturated fixed http redis idle)
for ((r=1;r<=4;r++)); do
  for ((w=0;w<5;w++)); do
    mode=${works[(r+w-1)%5]}
    for pos in "${order[@]}"; do
      name=${profiles[(r-1+pos)%4]}
      engine=match-$name
      dir=$root
      if [[ $name == baseline || $name == candidate ]]; then
        engine=match-aot-speed-wheel
        dir=$stage/$name
      fi
      case $mode in
        saturated|fixed)
          rate=0
          if [[ $mode == fixed ]]; then rate=300000; fi
          file=pressure
          args=(pressure "$engine" 4096 4 2 "$r" 4 4 16 1 buffer "$rate") ;;
        http|redis)
          file=network
          args=(network "$engine" "$mode" 4 4 2 "$r") ;;
        idle)
          file=resident
          args=(runtime "$engine" resident-timed 4 1 1 "$r") ;;
      esac
      echo "Trial $r $mode $name"
      log=$out/$r-$mode-$name.log
      if ! (cd "$dir" && chrt --batch 0 taskset -c "$cpus" dotnet "$app" "${args[@]}" 2>"$log") \
          | sed "s/^/$name,/" | tee -a "$out/$file.csv"; then
        cat "$log" >&2
        exit 1
      fi
      if [[ $engine == match-aot-speed-wheel ]]; then
        grep -q '^RillAot GC=server ' "$log"
        grep -q '^READY,1,' "$log"
        sed -n "s/^READY,/$name,$r,$mode,/p" "$log" | tee -a "$out/lifetime.csv"
      fi
    done
  done
done

# Run the separate instrumented JIT control only after the AOT measurements.
DOTNET_gcServer=1 RILL_API=inline-timed RILL_ALLOCATION_PROBES=1 dotnet "$app" allocations 1 \
  2> "$out/intervals.txt" | tee "$out/allocations.csv"
cat "$out/intervals.txt"
