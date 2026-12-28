#!/usr/bin/env bash
# Compare the same C# WebSocket application with one source file replaced.
set -euo pipefail
cd "$(dirname "$0")/.."
root=$PWD
base=1f1a108ee40bd09e916ec3a1c13d30dc0bd7a2af
revision=$(git rev-parse --verify --end-of-options "${WS_REVISION:-HEAD}^{commit}")
protocol=samples/Rill.WebSockets/WebSocketProtocol.cs
case $(uname -m) in
  x86_64) rid=linux-x64 ;;
  aarch64) rid=linux-arm64 ;;
  *) exit 2 ;;
esac
mkdir -p artifacts
out=$(mktemp -d "$root/artifacts/counter-burst.XXXXXXXX")
echo "$out"
cpus=${FOUR_CPUS:-$(python3 -c 'import os; print(",".join(map(str,sorted(os.sched_getaffinity(0))[:4])))')}
[[ $cpus =~ ^[0-9]+,[0-9]+,[0-9]+,[0-9]+$ ]]
IFS=, read -r a b c d <<< "$cpus"
[[ $(printf '%s\n' "$a" "$b" "$c" "$d" | sort -u | wc -l) == 4 ]]
export RILL_SERVER_CPUS=$c,$d RILL_WS_SENDER_CPUS=$a,$b
export RILL_GC=server RILL_GC_REPORT=1 RILL_WS_IDLE_MS=3000 RILL_WS_ORDER=shuffle RILL_WS_COMPLETIONS=fifo
export RILL_AOT_FINISH_BATCH=1 RILL_SAMPLE_WHEEL=1 RILL_WS_PACED_WARMUP=1
unset RILL_WS_WORKER_CPUS RILL_WS_REPLICA_CPUS RILL_WS_VERIFIER_CPUS RILL_WS_GC RILL_WS_READ_PROBES DOTNET_PROCESSOR_COUNT
unset RILL_NET_CPUS RILL_WS_TCPINFO RILL_WS_DRIVER RILL_WS_LANES
for name in baseline candidate; do
  dir=$out/$name
  mkdir -p "$dir"
  git archive "$revision" Directory.Build.props global.json src samples benchmarks/peers/RillAot \
    benchmarks/Rill.Benchmarks | tar -x -C "$dir"
  if [[ $name == baseline ]]; then git archive "$base" "$protocol" | tar -x -C "$dir"; fi
  (cd "$dir"
    if [[ $name == candidate ]]; then
      dotnet build benchmarks/Rill.Benchmarks -c Release -m:1 -p:UseSharedCompilation=false -o "$out/driver"
    fi
    dotnet publish benchmarks/peers/RillAot -c Release -m:1 -p:UseSharedCompilation=false \
      -r "$rid" -p:CppCompilerAndLinker=gcc -p:OptimizationPreference=Speed \
      --artifacts-path "$dir/build" -o artifacts/peers/aot)
done
app=$out/driver/Rill.Benchmarks.dll
{
  echo "baseline=$base candidate=$revision client=$a,$b server=$c,$d rounds=4"
  uname -srmo
  LC_ALL=C lscpu | grep -E '^(Model name|Thread\(s\) per core|Hypervisor vendor):'
  lscpu -e=CPU,CORE,SOCKET,CACHE
  if [[ -r /sys/fs/cgroup/cpu.max ]]; then cat /sys/fs/cgroup/cpu.max; fi
  dotnet --version
  dotnet --list-runtimes | awk '/^Microsoft.NETCore.App / { print $1,$2 }'
  if [[ ${WS_TRACE:-0} == 1 ]]; then strace --version | head -1; fi
  (cd "$out" && sha256sum driver/Rill.Benchmarks.dll {baseline,candidate}/{artifacts/peers/aot/RillAot,"$protocol"})
} | tee "$out/manifest.txt"
echo "profile,$(dotnet "$app" pressure header)" > "$out/pressure.csv"
echo 'profile,depth,run,seconds,updates,updates_s,cpu_us,client_us,p50_us,p99_us,p999_us,max_us,allocated_B,gen0,gen1,gen2,pause_ticks,rss_B,control_B' > "$out/burst.csv"
trial() {
  local name=$1 depth=$2 r=$3 log=$out/$1-$2-$3 parent child rc=0
  local args=(counter-burst "$depth" "$r")
  local mask=$a
  echo "Trial $name $depth $r"
  if [[ $depth == rolling || $depth == scheduled ]]; then
    unset RILL_WS_GC
    mask=$a,$b
    args=(pressure aot 4096 4 2 "$r" 2 2 16)
    if [[ $depth == rolling ]]; then args+=(1 buffer 0)
    else args+=(16 buffer 315000 pooled-batch); fi
  else
    export RILL_WS_GC=1
  fi
  (cd "$out/$name" && exec chrt --other 0 taskset -c "$mask" dotnet "$app" "${args[@]}") \
      > "$log.row" 2> "$log.log" &
  parent=$!
  if [[ $r == 0 ]]; then
    for _ in {1..300}; do
      if grep -q '^MEASURE ' "$log.log"; then break; fi
      if ! kill -0 "$parent" 2>/dev/null; then cat "$log.log"; exit 1; fi
      sleep .05
    done
    child=$(awk '/^MEASURE / {print $2;exit}' "$log.log")
    [[ $child =~ ^[0-9]+$ && $(ps -o ppid= -p "$child" | tr -d ' ') == "$parent" ]]
    timeout -s INT 1.5s strace -ff -qq -s 0 -e trace=sendto,recvfrom -p "$child" -o "$log.trace" || rc=$?
    [[ $rc == 124 ]]
    awk -v p="$name" '/^(sendto|recvfrom)\(.*\) += [0-9]+$/ {
        split($1,a,"("); count[a[1] "," $NF]++
      } END {for(k in count) print p "," k "," count[k]}' "$log.trace".[0-9]* | sort >> "$out/trace.csv"
  fi
  if ! wait "$parent"; then cat "$log.log"; exit 1; fi
  grep -qx 'RillAot GC=server processors=2' "$log.log"
  grep -qx 'RillAot finish=True timers=HierarchicalWheel' "$log.log"
  if [[ $depth == scheduled ]]; then grep -qx 'PRIMED,39375' "$log.log"; fi
  if [[ $r == 0 ]]; then sed "s/^/$name,/" "$log.row" >> "$out/traced.csv"
  elif [[ $mask == "$a,$b" ]]; then sed "s/^/$name,/" "$log.row" | tee -a "$out/pressure.csv"
  else
    awk -F, -v row="$name,$(cat "$log.row")" '
      $1=="GCPOINT" {n++; if(n==5) for(i=2;i<=6;i++) base[i]=$i
                          if(n==6) for(i=2;i<=6;i++) row=row "," ($i-base[i])}
      $1=="RESIDENT" {m++; rss=$2}
      $1=="GCCHECK" {control=$2}
      END {if (n!=6 || m!=6 || control<4096) exit 1; print row "," rss "," control}' "$log.log" | tee -a "$out/burst.csv"
  fi
}
for r in 1 2 3 4; do
  for depth in 1 4 7 rolling scheduled; do
    if (( r%2 )); then trial baseline "$depth" "$r"; trial candidate "$depth" "$r"
    else trial candidate "$depth" "$r"; trial baseline "$depth" "$r"; fi
  done
done
if [[ ${WS_TRACE:-0} == 1 ]]; then
  echo 'profile,call,bytes,count' > "$out/trace.csv"
  cut -d, -f1-12 "$out/burst.csv" | head -1 > "$out/traced.csv"
  for name in baseline candidate; do trial "$name" 7 0; done
fi
node scripts/counter-burst-report.mjs "$out"
cat "$out/summary.md"
