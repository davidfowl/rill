#!/usr/bin/env bash
# A/A control for the isolated315 WebSocket rows in benchmarks/results/net11.
# Both consecutive trials in each pair launch exactly the same program.
set -euo pipefail
cd "$(dirname "$0")/.."
root=$PWD
out=$root/artifacts/blind
revision=e57dc0eccb7b4e1129d8a9f3bea563e2973faf65
case $(uname -sm) in
  "Linux x86_64") rid=linux-x64 ;;
  "Linux aarch64") rid=linux-arm64 ;;
  *) exit 1 ;;
esac
cpus=$(python3 -c 'import os; print(",".join(map(str, sorted(os.sched_getaffinity(0))[:4])))')
[[ $cpus =~ ^[0-9]+,[0-9]+,[0-9]+,[0-9]+$ ]] || { echo 'Need four logical CPUs' >&2; exit 1; }
IFS=, read -r a b c d <<< "$cpus"
for name in "${!RILL_@}"; do unset "$name"; done
unset DOTNET_PROCESSOR_COUNT DOTNET_gcServer COMPlus_gcServer WIRE_TIMESTAMPS
mkdir -p artifacts
mkdir "$out" # refuse to mix results from two experiments
stage=$(mktemp -d "$root/artifacts/blind-build.XXXXXXXX")
git archive "$revision" global.json Directory.Build.props src samples scripts/build-wire.sh \
  benchmarks/Rill.Benchmarks benchmarks/peers/{RillAot,matched} | tar -x -C "$stage"
harness=$(git rev-parse HEAD)
sha256sum scripts/{blind-baseline.sh,blind-baseline-report.mjs,repeatability.mjs} > "$out/scripts.sha256"
cd "$stage"
app=benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
peers=artifacts/peers
MATCH_HANDSHAKE=nettle bash scripts/build-wire.sh
dotnet build benchmarks/Rill.Benchmarks -c Release -m:1 -p:UseSharedCompilation=false
dotnet "$app" fixtures "$peers"
dotnet publish benchmarks/peers/RillAot -c Release -r "$rid" -m:1 -p:UseSharedCompilation=false \
  -p:CppCompilerAndLinker=gcc -p:OptimizationPreference=Speed -p:DefineConstants=RILL_REUSE_OUTPUT \
  --artifacts-path "$stage/build" -o "$stage/$peers/aot-speed"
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
  echo "study=isolated315 client=$a,$b server=$c,$d policy=SCHED_OTHER warm=4 seconds=4"
  echo 'gc=server build=NativeAOT-Speed reuse=1 finish=1 timers=HierarchicalWheel wire=nettle'
  echo "assignment_sha256=$commitment"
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
export RILL_WS_IDLE_MS=3000 RILL_WS_ORDER=shuffle RILL_WS_COMPLETIONS=fifo RILL_WS_PACED_WARMUP=1
export RILL_WS_SENDER_CPUS=$a,$b RILL_SERVER_CPUS=$c,$d
dotnet "$app" pressure header > "$out/pressure.csv"
for run in {1..16}; do
  echo "Trial $run of 16"
  sha256sum --check --status "$out/binaries.sha256"
  log=$stage/$run.log
  if ! chrt --other 0 taskset -c "$a,$b" dotnet "$app" pressure match-aot-speed-wheel \
      4096 4 4 "$run" 2 2 16 16 buffer 315000 pooled-batch >> "$out/pressure.csv" 2>"$log"; then
    cat "$log" >&2
    exit 1
  fi
  grep -qx 'PRIMED,39375' "$log"
  grep -qx 'RillAot GC=server processors=2' "$log"
  grep -qx 'RillAot finish=True timers=HierarchicalWheel' "$log"
  if grep -q '^READY,' "$log"; then exit 1; fi
done
sha256sum --check --status "$out/binaries.sha256"
(cd "$out" && sha256sum pressure.csv) | tee -a "$out/manifest.txt"
printf '%s\n' "$key" > "$out/key.txt"
node "$root/scripts/blind-baseline-report.mjs" "$out"
