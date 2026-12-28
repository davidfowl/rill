#!/usr/bin/env bash
# After scripts/http-copy-host.sh. Four logical CPUs and 4 KiB Linux pages.
set -euo pipefail
cd "$(dirname "$0")/.."
root=$PWD
app=$root/benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
stage=$root/artifacts/http-copy-host
cpus=${FOUR_CPUS:-$(python3 -c 'import os;print(",".join(map(str, sorted(os.sched_getaffinity(0))[:4])))')}
[[ $cpus =~ ^[0-9]+,[0-9]+,[0-9]+,[0-9]+$ && $(getconf PAGESIZE) == 4096 ]]
[[ $(tr ',' '\n' <<< "$cpus" | sort -nu | wc -l) == 4 ]]
out=$root/artifacts/http-copy
if [[ -e $out ]]; then out=$(mktemp -d "$out.XXXXXXXX"); fi
mkdir -p "$out/raw"
echo "Data in $out"
export RILL_GC=server RILL_GC_REPORT=1 RILL_AOT_FINISH_BATCH=1 RILL_GROUP_SLOTS=0
export RILL_SERVER_CPUS=$cpus RILL_NET_CPUS=$cpus
unset DOTNET_PROCESSOR_COUNT RILL_WS_WORKER_CPUS RILL_WS_REPLICA_CPUS RILL_WS_SENDER_CPUS
unset RILL_HTTP_OFFSET RILL_HTTP_SOURCE RILL_TRACE_NETWORK
readelf -d artifacts/peers/librill_wire.so | grep 'NEEDED.*libnettle\.' >/dev/null
tracer=(timeout -s INT 0.8s strace)
perf=()
if [[ -n ${PROFILE_PERF:-} ]]; then
  [[ -x $PROFILE_PERF ]]
  if [[ ${GITHUB_ACTIONS:-} == true ]]; then
    [[ $PROFILE_PERF == /usr/bin/perf || $PROFILE_PERF == /usr/lib/linux-tools/*/perf ]]
    perf=(sudo -n)
    tracer=(sudo -n /usr/bin/timeout -s INT 0.8s /usr/bin/strace)
  fi
  perf+=("$PROFILE_PERF")
fi
{
  echo "revision=$(git rev-parse HEAD) cpus=$cpus workers=4 clients=8 rounds=8 warm=2 seconds=4 policy=SCHED_BATCH"
  echo "gc=server compiler=NativeAOT handshake=nettle page=4096"
  uname -srmo
  LC_ALL=C lscpu | grep -E '^(Architecture|Vendor ID|Model name|Thread\(s\) per core|Hypervisor vendor|Virtualization type):'
  lscpu -e=CPU,CORE,SOCKET,CACHE
  if [[ -r /sys/fs/cgroup/cpu.max ]]; then cat /sys/fs/cgroup/cpu.max; fi
  awk '/^flags[ \t]*:/ {print "erms=" ($0 ~ / erms /) " fsrm=" ($0 ~ / fsrm /);exit}' /proc/cpuinfo
  dotnet --version
  dotnet --list-runtimes | awk '/^Microsoft.NETCore.App 11\./ {print $1,$2}'
  pkg-config --modversion nettle
  g++ -dumpfullversion
  rustc --version
  strace --version | head -1
  if (( ${#perf[@]} )); then "${perf[@]}" version; fi
  sha256sum benchmarks/Rill.Benchmarks/{MatchedProtocol.cs,bin/Release/net11.0/Rill.Benchmarks.dll} \
    artifacts/peers/{http.bin,librill_wire.so,cpp-matched,rust/release/tokio-matched} \
    artifacts/http-copy-host/artifacts/peers/aot-speed/RillAot scripts/{compare-http-copy,http-copy-host}.sh
} | tee "$out/manifest.txt"
echo "placement,offset,$(dotnet "$app" network header)" > "$out/network.csv"
cp "$out/network.csv" "$out/diagnostics.csv"
echo 'placement,offset,initial,full,continuations,partial,failed' > "$out/trace.csv"
echo 'placement,work,process,domain,category,samples' > "$out/cpu.csv"
echo 'placement,work,process,domain,symbol,samples' > "$out/leaves.csv"
trial() {
  local kind=$1 name=$2 run=$3 seconds=4 cwd=$stage engine=match-aot-speed-wheel
  local log=$out/raw/$kind-$name-$run rc=0 child parent offset=''
  echo "Trial $run $kind $name"
  unset RILL_HTTP_SOURCE RILL_TRACE_NETWORK
  case $name in
    tokio|cpp) cwd=$root; engine=match-$name ;;
    *) export RILL_HTTP_SOURCE=$name ;;
  esac
  if [[ $kind == diagnostics ]]; then
    export RILL_TRACE_NETWORK=1
    if (( ${#perf[@]} )); then seconds=8; fi
  fi
  (cd "$cwd" && exec chrt --batch 0 taskset -c "$cpus" dotnet "$app" network "$engine" http 4 "$seconds" 2 "$run") \
    > "$log.row" 2> "$log.log" &
  parent=$!
  if [[ $kind == diagnostics ]]; then
    for i in {1..300}; do
      if grep -q '^MEASURE ' "$log.log"; then break; fi
      if ! kill -0 "$parent" 2>/dev/null; then cat "$log.log"; exit 1; fi
      sleep 0.05
    done
    child=$(awk '/^MEASURE / {print $2; exit}' "$log.log")
    [[ $child =~ ^[0-9]+$ && $(ps -o ppid= -p "$child" | tr -d ' ') == "$parent" ]]
    # Non-overlapping windows on our test processes. Record stacks first
    # so ptrace stops cannot change the traffic under perf.
    if (( ${#perf[@]} )); then
      "${perf[@]}" record -q -e cpu-clock -F 997 -g -p "$child,$parent" -o "$log.perf" -- sleep 3
    fi
    "${tracer[@]}" -ff -qq -e trace=sendto -e raw=sendto -o "$log.trace" -p "$child" || rc=$?
    [[ $rc == 124 || $rc == 0 ]]
  fi
  if ! wait "$parent"; then cat "$log.log"; exit 1; fi
  if [[ $engine == match-aot-speed-wheel ]]; then
    grep -q '^RillAot GC=server ' "$log.log"
    grep -qx 'RillAot finish=True timers=HierarchicalWheel' "$log.log"
    offset=$(sed -n 's/^OFFSET,//p' "$log.log")
    [[ $offset =~ ^[0-9]+$ ]]
  fi
  sed "s/^/$name,$offset,/" "$log.row" >> "$out/$kind.csv"
  if [[ $kind == diagnostics ]]; then
    node scripts/http-call-offsets.mjs "$name" "$log".trace.* >> "$out/trace.csv"
    if (( ${#perf[@]} )); then
      "${perf[@]}" script -i "$log.perf" -F pid,event,ip,sym,dso > "$log.stacks"
      node scripts/tokio-samples.mjs stacks "$out" "$name" http "$log.stacks" "$parent" "$child"
    fi
  fi
}
# Each source takes each position once. Within rounds each ordered pair
# occurs once, balancing which process runs immediately before each trial.
sources=(array line 8 16 32 88 cpp tokio)
for name in "${sources[@]}"; do trial diagnostics "$name" 1; done
for r in {1..8}; do
  for i in 0 1 7 2 6 3 5 4; do
    j=$(((i+r-1)%8))
    trial network "${sources[j]}" "$r"
  done
done
node scripts/http-copy-report.mjs "$out"
