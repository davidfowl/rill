#!/usr/bin/env bash
# Linux, four CPUs. Use the normal matched protocol with the Nettle handshake.
set -euo pipefail
cd "$(dirname "$0")/.."
root=$PWD
app=$root/benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
cpus=${FOUR_CPUS:-$(python3 -c 'import os; print(",".join(map(str, sorted(os.sched_getaffinity(0))[:4])))')}
[[ $cpus =~ ^[0-9]+,[0-9]+,[0-9]+,[0-9]+$ ]]
[[ $(tr ',' '\n' <<< "$cpus" | sort -nu | wc -l) == 4 ]]
cpu=${cpus%%,*}
readelf -d artifacts/peers/librill_wire.so | grep 'NEEDED.*libnettle\.' >/dev/null
out=$root/artifacts/socket-calls
if [[ -e $out ]]; then out=$(mktemp -d "$out.XXXXXXXX"); fi
mkdir -p "$out"
echo "Data in $out"
if [[ -n ${1:-} ]]; then
  stage=$(realpath "$1")
else
  stage=$(mktemp -d "$root/artifacts/call-bin.XXXXXXXX")
  bash scripts/build-socket-calls.sh "$stage" "$cpu"
fi

builds=(binder direct bridge)
export RILL_GC=server RILL_GC_REPORT=1 RILL_AOT_FINISH_BATCH=1 RILL_GROUP_SLOTS=0
unset RILL_WS_TCPINFO RILL_WS_READ_PROBES RILL_WS_CLIENT_WORK_NS RILL_WS_DRIVER RILL_WS_LANES
unset RILL_WS_REPLICA_CPUS RILL_WS_VERIFIER_CPUS RILL_WS_IDLE_PROBE RILL_WS_GC DOTNET_PROCESSOR_COUNT
for b in "${builds[@]}"; do
  (cd "$stage/$b" && RILL_TIMERS=HierarchicalWheel node "$root/tests/matched.mjs" --poll-trial)
done
node scripts/socket-assembly.mjs "$stage" > "$out/wrappers.asm"
{
  echo "source=$(git rev-parse HEAD) runtime=$(git rev-parse HEAD:src/Rill) cpus=$cpus layout=paired rounds=5 warm=2 seconds=4 policy=SCHED_BATCH"
  echo "study=socketcalls version=working workers=4 offer=315000 pacing=pooled-sleep"
  echo "build=optimized provider=nettle $(pkg-config --modversion nettle) probe_cpu=$cpu"
  uname -srmo
  LC_ALL=C lscpu | grep -E '^(Architecture|Vendor ID|Model name|Thread\(s\) per core|Hypervisor vendor|Virtualization type):'
  lscpu -e=CPU,CORE,SOCKET,CACHE
  if [[ -r /sys/fs/cgroup/cpu.max ]]; then cat /sys/fs/cgroup/cpu.max; fi
  dotnet --version
  dotnet --list-runtimes | awk '/^Microsoft.NETCore.App 11\./ {print $1,$2}'
  rustc --version
  g++ -dumpfullversion
  sha256sum artifacts/peers/{librill_wire.so,http.bin,redis.bin,cpp-matched,rust/release/tokio-matched} \
    benchmarks/Rill.Benchmarks/bin/Release/net11.0/{Rill.Benchmarks,Rill}.dll \
    benchmarks/peers/SocketCalls/{Calls.targets,Program.cs,bridge.c,bridge.patch} scripts/compare-socket-calls.sh
  (cd "$stage" && sha256sum {binder,direct,bridge}/{probe/SocketCalls,artifacts/peers/aot-speed/RillAot,src/Rill/Native.cs} bridge.o)
} | tee "$out/manifest.txt"

# Alternate every permutation twice before starting the application tests.
echo 'profile,run,operation,calls,frequency,ticks,allocated_B' > "$out/probe.csv"
orders=(012 120 201 210 102 021)
for r in {1..12}; do
  order=${orders[(r-1)%6]}
  for j in 0 1 2; do
    b=${builds[${order:j:1}]}
    DOTNET_PROCESSOR_COUNT=2 taskset -c "$cpu" "$stage/$b/probe/SocketCalls" "$b" "$r" >> "$out/probe.csv"
  done
done

export RILL_WS_ORDER=paired RILL_WS_COMPLETIONS=fifo RILL_WS_IDLE_MS=3000 RILL_WS_PACED_WARMUP=1
export RILL_WS_WORKER_CPUS=$cpus RILL_NET_CPUS=$cpus RILL_WS_SENDER_CPUS=$cpus RILL_SERVER_CPUS=$cpus
for kind in pressure network resident; do
  echo "profile,$(dotnet "$app" "$kind" header)" > "$out/$kind.csv"
done
echo 'profile,run,mode,finish,turns,polls,events,repeats' > "$out/lifetime.csv"
profiles=(binder direct bridge cpp tokio)
works=(saturated fixed http redis idle)
# Each server takes every position once per workload. Rotate workload
# order too, so one workload cannot always start or finish the round.
for r in {1..5}; do
  for w in {0..4}; do
    mode=${works[(r-1+w)%5]}
    for pos in 0 1 4 2 3; do
      name=${profiles[(pos+r-1)%5]}
      case $name in
        cpp|tokio) engine=match-$name dir=$root ;;
        *) engine=match-aot-speed-wheel dir=$stage/$name ;;
      esac
      case $mode in
        saturated) file=pressure; args=(pressure "$engine" 4096 4 2 "$r" 4 4 16 1 buffer 0) ;;
        fixed) file=pressure; args=(pressure "$engine" 4096 4 2 "$r" 4 4 16 16 buffer 315000 pooled-sleep) ;;
        http|redis) file=network; args=(network "$engine" "$mode" 4 4 2 "$r") ;;
        idle) file=resident; args=(runtime "$engine" resident-timed 4 1 1 "$r") ;;
      esac
      echo "Trial $r $mode $name"
      log=$out/$r-$mode-$name.log
      if ! (cd "$dir" && chrt --batch 0 taskset -c "$cpus" dotnet "$app" "${args[@]}" 2>"$log") \
           | sed "s/^/$name,/" >> "$out/$file.csv"; then cat "$log" >&2; exit 1; fi
      if [[ $mode == fixed ]]; then grep -qx 'PRIMED,39375' "$log"; fi
      if [[ $engine == match-aot-speed-wheel ]]; then
        grep -q '^RillAot GC=server ' "$log"
        grep -qx 'RillAot finish=True timers=HierarchicalWheel' "$log"
      fi
    done
  done
done
node scripts/receive-report.mjs "$out"
node scripts/socket-report.mjs "$out"
