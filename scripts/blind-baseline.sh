#!/usr/bin/env bash
# A/A controls for isolated315 and the two shared-CPU reply policies.
# Both consecutive trials in each pair launch exactly the same program.
set -euo pipefail
cd "$(dirname "$0")/.."
root=$PWD
out=$root/artifacts/blind
harness=$(git rev-parse HEAD)
workers=2 warm=4 refill=16 replies=fifo pacing=pooled-batch policy=other
case $* in
  '') revision=e57dc0eccb7b4e1129d8a9f3bea563e2973faf65 ;;
  --current) revision=$harness; out=$root/artifacts/blind-current ;;
  --paired|--paired-ready|--paired-built)
    revision=$harness
    workers=4 warm=2 pacing=pooled-sleep policy=batch
    if [[ $1 == --paired-ready ]]; then refill=8 replies=ready-all; fi
    out=$root/artifacts/blind-$replies
    if [[ $1 == --paired-built ]]; then out=${BLIND_OUTPUT:?supply a fresh output directory}; fi
    ;;
  *) echo 'usage: bash scripts/blind-baseline.sh [--current|--paired|--paired-ready|--paired-built]' >&2; exit 1 ;;
esac
case $(uname -sm) in
  "Linux x86_64") rid=linux-x64 ;;
  "Linux aarch64") rid=linux-arm64 ;;
  *) exit 1 ;;
esac
cpus=$(python3 -c 'import os; print(",".join(map(str, sorted(os.sched_getaffinity(0))[:4])))')
if [[ $* == --paired-built ]]; then cpus=${FOUR_CPUS:-$cpus}; fi
[[ $cpus =~ ^[0-9]+,[0-9]+,[0-9]+,[0-9]+$ ]] || { echo 'Need four logical CPUs' >&2; exit 1; }
IFS=, read -r a b c d <<< "$cpus"
for name in "${!RILL_@}"; do unset "$name"; done
unset DOTNET_PROCESSOR_COUNT DOTNET_gcServer COMPlus_gcServer WIRE_TIMESTAMPS
mkdir -p artifacts
mkdir "$out" # refuse to mix results from two experiments
stage=$(mktemp -d "$root/artifacts/blind-build.XXXXXXXX")
sha256sum scripts/{blind-baseline.sh,blind-baseline-report.mjs,repeatability.mjs} > "$out/scripts.sha256"
app=benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
peers=artifacts/peers
if [[ $* == --paired-built ]]; then
  if [[ ${BLIND_NORMAL:-0} == 1 ]]; then policy=other; fi
  if [[ ${BLIND_RING:-0} == 1 ]]; then export RILL_AOT_IO=ring; fi
  if [[ ${BLIND_LEVEL:-0} == 1 ]]; then
    [[ -z ${RILL_AOT_IO:-} ]]
    export RILL_POLL_TRIAL=level
  fi
  # Calibrate the actual comparison executables, including a staged
  # baseline when the candidate is built in the main tree.
  if [[ -n ${BLIND_ROOT:-} ]]; then
    revision=${BLIND_REVISION:?supply the baseline revision}
    cd "$BLIND_ROOT"
  fi
  readelf -d "$peers/librill_wire.so" | grep 'NEEDED.*libnettle\.' >/dev/null
else
  git archive "$revision" global.json Directory.Build.props src samples scripts/build-wire.sh \
    benchmarks/Rill.Benchmarks benchmarks/peers/{RillAot,matched} | tar -x -C "$stage"
  cd "$stage"
  MATCH_HANDSHAKE=nettle bash scripts/build-wire.sh
  dotnet build benchmarks/Rill.Benchmarks -c Release -m:1 -p:UseSharedCompilation=false
  dotnet "$app" fixtures "$peers"
  dotnet publish benchmarks/peers/RillAot -c Release -r "$rid" -m:1 -p:UseSharedCompilation=false \
    -p:CppCompilerAndLinker=gcc -p:OptimizationPreference=Speed -p:DefineConstants=RILL_REUSE_OUTPUT \
    --artifacts-path "$stage/build" -o "$stage/$peers/aot-speed"
fi
sha256sum "$app" "${app%/*}/Rill.dll" "$peers"/{librill_wire.so,http.bin,redis.bin,aot-speed/RillAot} \
  > "$out/binaries.sha256"

# Commit to four AB and four BA assignments before timing. Salt prevents
# enumeration of the 70 schedules. Neither child receives the assignment.
key=$(python3 - <<'PY'
import secrets
first = list("AAAABBBB")
secrets.SystemRandom().shuffle(first)
print(secrets.token_hex(16))
print("".join(first))
PY
)
commitment=$(printf '%s\n' "$key" | sha256sum | cut -d' ' -f1)
{
  echo "source=$revision harness=$harness rid=$rid pairs=8"
  if [[ $workers == 4 ]]; then
    echo "study=paired315 cpus=$cpus policy=SCHED_${policy^^} warm=2 seconds=4 slack_ns=1 completions=$replies"
  else
    echo "study=isolated315 client=$a,$b server=$c,$d policy=SCHED_OTHER warm=4 seconds=4"
  fi
  echo 'gc=server build=NativeAOT-Speed reuse=1 finish=1 timers=HierarchicalWheel wire=nettle'
  echo "assignment_sha256=$commitment"
  if [[ ${RILL_AOT_IO:-} == ring ]]; then echo 'io=ring'; fi
  if [[ ${RILL_POLL_TRIAL:-} == level ]]; then echo 'poll=level'; fi
  uname -srmo
  LC_ALL=C lscpu | grep -E '^(Architecture|Model name|Thread\(s\) per core|Hypervisor vendor):'
  lscpu -e=CPU,CORE,SOCKET,CACHE
  if [[ -r /sys/fs/cgroup/cpu.max ]]; then cat /sys/fs/cgroup/cpu.max; fi
  dotnet --version
  dotnet --list-runtimes | awk '/^Microsoft.NETCore.App 11/ {print $1,$2}'
  gcc -dumpfullversion
  pkg-config --modversion nettle
} | tee "$out/manifest.txt"

export RILL_GC=server RILL_GC_REPORT=1 RILL_GROUP_SLOTS=0 RILL_AOT_FINISH_BATCH=1
export RILL_WS_IDLE_MS=3000 RILL_WS_ORDER=shuffle RILL_WS_COMPLETIONS=$replies RILL_WS_PACED_WARMUP=1
export RILL_WS_SENDER_CPUS=$a,$b RILL_SERVER_CPUS=$c,$d
if [[ $workers == 4 ]]; then
  export RILL_WS_ORDER=paired RILL_WS_TIMER_SLACK_NS=1 RILL_WS_LANES=1
  export RILL_SERVER_CPUS=$cpus RILL_WS_WORKER_CPUS=$cpus RILL_WS_SENDER_CPUS=$cpus
fi
dotnet "$app" pressure header > "$out/pressure.csv"
trial() {
  local driver=$1 run=$2 rate=$3 csv=$4
  sha256sum --check --status "$out/binaries.sha256"
  log=$stage/$run.log
  if ! chrt "--$policy" 0 taskset -c "$RILL_WS_SENDER_CPUS" dotnet "$driver" pressure match-aot-speed-wheel \
      4096 4 "$warm" "$run" "$workers" "$workers" 16 "$refill" buffer "$rate" "$pacing" >> "$csv" 2>"$log"; then
    cat "$log" >&2
    exit 1
  fi
  grep -qx "PRIMED,$((rate / 8))" "$log"
  grep -qx "RillAot GC=server processors=$workers" "$log"
  if [[ ${RILL_AOT_IO:-} == ring ]]; then grep -qx 'RillAot io=ring' "$log"; fi
  if [[ ${RILL_POLL_TRIAL:-} == level ]]; then grep -qx 'RillAot poll=level' "$log"; fi
  if [[ $workers == 4 ]]; then
    for lane in 0 1 2 3; do grep -Eq "^SLACK,$lane,[1-9][0-9]*,1$" "$log"; done
    awk -F, -v run="$run" '
      /^SLACK,/ {prior[$2]=$3; slack[$2]=$4}
      /^WORK,/ {exit 1}
      /^LANE,/ {print run "," substr($0,6) "," prior[$2] "," slack[$2] ",0,0"}' "$log" >> "$out/lanes.csv"
  fi
  grep -qx 'RillAot finish=True timers=HierarchicalWheel' "$log"
  if grep -q '^READY,' "$log"; then exit 1; fi
}
if [[ $workers == 4 ]]; then
  echo 'run,lane,updates,dispatched,verified,cpu_ns,dispatch_p99_us,p99_us,scheduled_p99_us,dispatch_misses,scheduled_misses,max_dispatch_us,max_scheduled_us,prior_slack_ns,slack_ns,extra_ns,work_ns' > "$out/lanes.csv"
fi
for run in {1..16}; do
  echo "Trial $run of 16"
  trial "$app" "$run" 315000 "$out/pressure.csv"
done
sha256sum --check --status "$out/binaries.sha256"
if [[ $workers == 4 ]]; then (cd "$out" && sha256sum lanes.csv) | tee -a "$out/manifest.txt"; fi
(cd "$out" && sha256sum pressure.csv) | tee -a "$out/manifest.txt"
printf '%s\n' "$key" > "$out/key.txt"
node "$root/scripts/blind-baseline-report.mjs" "$out"

if [[ $revision == "$harness" && $workers == 2 ]]; then
  # Keep the blind control free of probe code. Rebuild just the client
  # separately, after freezing the control records and revealing the key.
  dotnet build benchmarks/Rill.Benchmarks -c Release -m:1 -p:UseSharedCompilation=false \
    -p:DefineConstants=RILL_REFILL_TRACE --artifacts-path "$stage/probe"
  probe=probe/bin/Rill.Benchmarks/release/Rill.Benchmarks.dll
  sha256sum "$probe" "${probe%/*}/Rill.dll" > "$out/probe.sha256"
  export RILL_WS_LANES=1
  dotnet "$probe" pressure header > "$out/diagnostic.csv"
  echo run,lane,updates,groups,busy_ns,prior_start,prior_finish,between,sending,verifying > "$out/refills.csv"
  run=0
  for rate in 150000 315000 315000 150000 150000 315000; do
    echo "Diagnostic $((++run)) at $rate/s"
    sha256sum --check --status "$out/probe.sha256"
    trial "$probe" "$run" "$rate" "$out/diagnostic.csv"
    sed -n "s/^REFILL,/$run,/p" "$log" >> "$out/refills.csv"
  done
  sha256sum --check --status "$out/binaries.sha256"
  (cd "$out" && sha256sum diagnostic.csv refills.csv) >> "$out/probe.sha256"
  node "$root/scripts/refill-report.mjs" "$out"
fi
