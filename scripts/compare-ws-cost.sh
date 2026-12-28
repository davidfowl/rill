#!/usr/bin/env bash
# Only the C# protocol files differ. Use the same harness, flags and GC
# settings on both sides. Never run the allocation probe in a speed trial.
set -euo pipefail
cd "$(dirname "$0")/.."
source scripts/ws-checkpoints.sh
base=7f0ba4a18fbf94bbb3b41f3cb0fd7184b81f89aa
revision=$(git rev-parse --verify --end-of-options "${WS_REVISION:-HEAD}^{commit}")
case $(uname -m) in
  x86_64) rid=linux-x64 ;;
  aarch64) rid=linux-arm64 ;;
  *) exit 1 ;;
esac
mkdir -p artifacts
out=$PWD/artifacts/ws-cost
if [[ -e $out ]]; then out=$(mktemp -d "$out.XXXXXXXX"); fi
mkdir -p "$out"
echo "Results in $out"
stage=$(mktemp -d "$PWD/artifacts/ws-cost-build.XXXXXXXX")
echo "Server builds in $stage"
cpus=${FOUR_CPUS:-$(python3 -c 'import os; print(",".join(map(str, sorted(os.sched_getaffinity(0))[:4])))')}
[[ $cpus =~ ^[0-9]+,[0-9]+,[0-9]+,[0-9]+$ ]]
IFS=, read -r a b c d <<< "$cpus"
[[ $(printf '%d\n' "$a" "$b" "$c" "$d" | sort -u | wc -l) == 4 ]]
export RILL_SERVER_CPUS=$cpus RILL_WS_SENDER_CPUS=$cpus RILL_WS_WORKER_CPUS=$cpus
export RILL_GC=server RILL_GC_REPORT=1 RILL_WS_IDLE_MS=3000 RILL_WS_ORDER=paired RILL_WS_COMPLETIONS=fifo
export RILL_AOT_FINISH_BATCH=1 RILL_SAMPLE_WHEEL=1 RILL_WS_PACED_WARMUP=1
unset RILL_WS_REPLICA_CPUS RILL_WS_GC RILL_WS_READ_PROBES DOTNET_PROCESSOR_COUNT
files=(samples/Rill.WebSockets/WebSocket{Protocol,Frame,Deflate}.cs)
for name in baseline candidate; do
  dir=$stage/$name
  mkdir -p "$dir"
  git archive "$revision" Directory.Build.props global.json src samples benchmarks/peers/RillAot \
    benchmarks/peers/{Context,Echo}Probe.cs benchmarks/Rill.Benchmarks | tar -x -C "$dir"
  if [[ $name == baseline ]]; then git archive "$base" "${files[@]}" | tar -x -C "$dir"; fi
  (cd "$dir"
    common=(-c Release -m:1 -p:UseSharedCompilation=false)
    native=(-r "$rid" -p:CppCompilerAndLinker=gcc -p:OptimizationPreference=Speed)
    if [[ $name == candidate ]]; then
      dotnet build benchmarks/Rill.Benchmarks "${common[@]}" -o "$stage/driver"
    fi
    dotnet publish benchmarks/peers/RillAot "${common[@]}" "${native[@]}" --artifacts-path "$dir/server-build" -o artifacts/peers/aot
    dotnet build benchmarks/Rill.Benchmarks "${common[@]}" -p:ContextProbe=true --artifacts-path "$dir/jit-build" -o jit
    dotnet publish benchmarks/Rill.Benchmarks "${common[@]}" "${native[@]}" -p:ContextProbe=true \
      -p:PublishAot=true --artifacts-path "$dir/probe-build" -o probe)
done
app=$stage/driver/Rill.Benchmarks.dll
{
  echo "baseline=$base candidate=$revision cpus=$cpus"
  echo "compiler=NativeAOT gc=server wheel=1 finish=1 rounds=4 warm=2 seconds=4"
  uname -srmo
  LC_ALL=C lscpu | grep -E '^(Architecture|Vendor ID|Model name|Thread\(s\) per core|Hypervisor vendor|Virtualization type):'
  lscpu -e=CPU,CORE,SOCKET,CACHE
  dotnet --version
  (cd "$stage" && sha256sum driver/Rill.Benchmarks.dll {baseline,candidate}/{artifacts/peers/aot/RillAot,probe/Rill.Benchmarks,jit/Rill.Benchmarks.dll})
} | tee "$out/manifest.txt"
echo 'mode,profile,run,work,rounds,frequency,ticks,ns_message,allocated_B' | tee "$out/callback.csv"
(
  export DOTNET_TieredCompilation=0 RILL_API=inline-timed RILL_IDLE_MS=3000 DOTNET_gcServer=1 DOTNET_PROCESSOR_COUNT=4
  for name in baseline candidate; do
    python3 scripts/ws-assembly.py "$stage/$name/artifacts/peers/aot/RillAot" "$out/$name.aot.asm" | tee "$out/$name.calls"
    for kind in state echo; do
      args=()
      if [[ $kind == echo ]]; then args=(echo); fi
      DOTNET_JitDisasm='Rill.Samples.RealtimeState:* Rill.Samples.WebSocketFrame:* Rill.Samples.WebSocketProtocol:OnRead Rill.Samples.EchoStream:*' \
        DOTNET_JitStdOutFile="$out/$name.$kind.jit.asm" \
        dotnet "$stage/$name/jit/Rill.Benchmarks.dll" "${args[@]}" >/dev/null
      awk -v profile="$name" -v kind="$kind" '/^; Assembly listing/{split($6,a,"("); method=a[1]}
        /^; Total bytes of code/{print "JIT,"profile","kind","method","$6}' "$out/$name.$kind.jit.asm" | tee -a "$out/jit.txt"
    done
  done
  for mode in jit aot; do
    for r in {1..6}; do
      names=(baseline candidate)
      if ((r%2==0)); then names=(candidate baseline); fi
      for name in "${names[@]}"; do
        if [[ $mode == jit ]]; then command=(dotnet "$stage/$name/jit/Rill.Benchmarks.dll")
        else command=("$stage/$name/probe/Rill.Benchmarks"); fi
        prefix=$mode,$name,$r
        taskset -c "$a" "${command[@]}" | sed "s/^4096,512,/$prefix,state,2097152,/" | tee -a "$out/callback.csv"
        taskset -c "$a" "${command[@]}" echo 2>"$out/$prefix.log" | sed "s/^/$prefix,/" | tee -a "$out/callback.csv"
        echo "$prefix $(cat "$out/$prefix.log")"
      done
    done
  done
)
for kind in pressure resident; do
  echo "profile,work,$(dotnet "$app" "$kind" header)" | tee "$out/$kind.csv"
done
echo 'profile,run,phase,allocated_B,gen0,gen1,gen2,pause_ticks,heap_B,rss_B,peak_working_set_B,control_B' | tee "$out/gc.csv"
for r in {1..4}; do
  for work in saturated paced idle diagnostic; do
    names=(baseline candidate)
    if ((r%2==0)); then names=(candidate baseline); fi
    for name in "${names[@]}"; do
      unset RILL_WS_GC
      case $work in
        saturated|diagnostic)
          file=pressure; args=(pressure aot 4096 4 2 "$r" 4 4 16 1 buffer 0)
          if [[ $work == diagnostic ]]; then export RILL_WS_GC=1; fi ;;
        paced) file=pressure; args=(pressure aot 4096 4 2 "$r" 4 4 16 16 buffer 315000 pooled-batch) ;;
        idle) file=resident; args=(runtime aot resident-timed 4 1 1 "$r") ;;
      esac
      echo "Trial $r $work $name"
      log=$out/$r-$work-$name.log
      if ! (cd "$stage/$name" && chrt --batch 0 taskset -c "$cpus" dotnet "$app" "${args[@]}" 2>"$log") \
        | sed "s/^/$name,$work,/" | tee -a "$out/$file.csv"; then cat "$log" >&2; exit 1; fi
      grep -qx 'RillAot GC=server processors=4' "$log"
      grep -qx 'RillAot finish=True timers=HierarchicalWheel' "$log"
      if [[ $work == paced ]]; then grep -qx 'PRIMED,39375' "$log"; fi
      if [[ $work == diagnostic ]]; then
        ws_checkpoints "$log" "$name,$r" init blank ready admitted warm verified | tee -a "$out/gc.csv"
      fi
    done
  done
done
node scripts/ws-cost-report.mjs "$out"
if [[ ${WS_ECHO:-0} == 1 ]]; then
  bash scripts/compare-echo-cost.sh "$stage" "$out"
  bash scripts/compare-echo-cost.sh "$stage" "$out" reverse
fi
if [[ ${WS_ECHO:-0} == 1 || ${WS_LIFETIME:-0} == 1 ]]; then
  bash scripts/compare-echo-lifetime.sh "$stage" "$out"
fi
cat "$out/summary.md"
