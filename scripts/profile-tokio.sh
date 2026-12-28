#!/usr/bin/env bash
# Matched WebSockets. Only attach to the two processes started by the current
# trial. perf runs on a disposable hosted runner with no sysctl changes.
set -euo pipefail
cd "$(dirname "$0")/.."
app=benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
case ${1:-cpu} in
  cpu) out=artifacts/tokio-cpu ;;
  windows) out=artifacts/tokio-window ;;
  counters) out=artifacts/tokio-cpu ;;
  *) echo 'Expected cpu, counters or windows' >&2; exit 2 ;;
esac
if [[ -e $out ]]; then out=$(mktemp -d "$out.XXXXXXXX"); fi
mkdir -p "$out/raw"
cpus=${FOUR_CPUS:-$(python3 -c 'import os; print(",".join(map(str,sorted(os.sched_getaffinity(0))[:4])))')}
[[ $cpus =~ ^[0-9]+,[0-9]+,[0-9]+,[0-9]+$ ]]
IFS=, read -r a b c d <<< "$cpus"
[[ $(printf '%d\n' "$a" "$b" "$c" "$d" | sort -u | wc -l) == 4 ]]
export RILL_GC=server RILL_GC_REPORT=1 RILL_AOT_FINISH_BATCH=1 RILL_WS_PACED_WARMUP=1
export RILL_WS_IDLE_MS=3000 RILL_WS_ORDER=shuffle RILL_WS_COMPLETIONS=fifo
export RILL_SERVER_CPUS=$c,$d RILL_WS_SENDER_CPUS=$a,$b
unset RILL_WS_WORKER_CPUS RILL_NET_CPUS RILL_WS_TCPINFO RILL_WS_DRIVER RILL_WS_READ_PROBES RILL_WS_LANES DOTNET_PROCESSOR_COUNT
profiler=()
tracer=(timeout -s INT 1.5s strace)
if [[ -n ${PROFILE_PERF:-} ]]; then
  [[ -x $PROFILE_PERF ]]
  if [[ ${GITHUB_ACTIONS:-} == true ]]; then
    [[ $PROFILE_PERF == /usr/bin/perf || $PROFILE_PERF == /usr/lib/linux-tools/*/perf ]]
    profiler=(sudo -n)
    # Runner ptrace policy restricts sibling attachment. Profile only the
    # verified direct child of this trial, without changing host settings.
    tracer=(sudo -n /usr/bin/timeout -s INT 1.5s /usr/bin/strace)
  fi
  profiler+=("$PROFILE_PERF")
fi
{
  echo "revision=$(git rev-parse HEAD) client=$a,$b server=$c,$d rounds=3 workers=2 policy=other"
  uname -srmo
  LC_ALL=C lscpu | grep -E '^(Architecture|Vendor ID|Model name|Thread\(s\) per core|Hypervisor vendor|Virtualization type):'
  lscpu -e=CPU,CORE,SOCKET,CACHE
  dotnet --version
  rustc --version
  strace --version | head -1
  echo "perf_event_paranoid=$(cat /proc/sys/kernel/perf_event_paranoid)"
  if (( ${#profiler[@]} )); then "${profiler[@]}" version; fi
  sha256sum "$app" artifacts/peers/{librill_wire.so,aot-speed/RillAot,rust/release/tokio-matched}
} > "$out/manifest.txt"
echo "profile,$(dotnet "$app" pressure header)" > "$out/pressure.csv"
echo "mode,profile,$(dotnet "$app" pressure header)" > "$out/diagnostics.csv"
echo 'profile,call,result,count' > "$out/trace.csv"
echo 'profile,rate,process,domain,category,samples' > "$out/cpu.csv"
echo 'profile,rate,process,domain,symbol,samples' > "$out/leaves.csv"
echo 'profile,rate,event,value,unit' > "$out/hardware.csv"
profile_cpu() {
  # Split sampled on-CPU stacks by the syscall ancestor, including Linux TCP
  # work on the caller. Keep only symbol counts, never addresses or raw stacks.
  local raw=$out/raw/$name-$rate
  if "${profiler[@]}" record -q -e cpu-clock -F 997 -g -p "$child,$parent" -o "$raw.perf" -- sleep 4 &&
     "${profiler[@]}" script -i "$raw.perf" -F pid,event,ip,sym,dso > "$raw.stacks"; then
    node scripts/tokio-samples.mjs stacks "$out" "$name" "$rate" "$raw.stacks" "$parent" "$child"
  else
    echo "No CPU stacks for $name $rate"
  fi
  # Count only the server. Separate window from frequency sampling.
  if "${profiler[@]}" stat -x, -e cycles:u,cycles:k,instructions:u,instructions:k -p "$child" -- sleep 1.5 2>"$raw.stat"; then
    awk -F, -v p="$name" -v r="$rate" 'BEGIN{OFS=","} /cycles:|instructions:/ { print p,r,$3,$1,$2 }' "$raw.stat" >> "$out/hardware.csv"
  else head -6 "$raw.stat"; fi
  local epoll=epoll_wait
  if [[ $(uname -m) == aarch64 ]]; then epoll=epoll_pwait; fi
  if "${profiler[@]}" stat -x, -e "syscalls:sys_enter_$epoll,syscalls:sys_enter_epoll_pwait2,syscalls:sys_enter_recvfrom,syscalls:sys_enter_sendto,syscalls:sys_enter_futex" -p "$child" -- sleep 1.5 2>"$raw.events"; then
    awk -F, -v p="$name" -v r="$rate" 'BEGIN{OFS=","} /sys_enter_/ {print p,r,$3,$1,"calls"}' "$raw.events" >> "$out/hardware.csv"
  else head -6 "$raw.events"; fi
}
trial() {
  local mode=$1 name=$2 rate=$3 run=$4 engine=match-$2 seconds=4
  if [[ $name == rill ]]; then engine=match-aot-speed-wheel; fi
  local log=$out/raw/$mode-$name-$rate-$run-${5:-16}-${6:-1}
  local window=("${5:-16}" "${6:-1}" buffer 0)
  if (( rate )); then window=(16 16 buffer "$rate" pooled-batch); fi
  if [[ $mode == profile ]]; then seconds=9; fi
  echo "Trial $mode $name $rate $run"
  chrt --other 0 taskset -c "$RILL_WS_SENDER_CPUS" dotnet "$app" pressure "$engine" 4096 "$seconds" 2 "$run" 2 2 "${window[@]}" \
    > "$log.row" 2> "$log.log" &
  local parent=$! child rc=0
  if [[ $mode != plain ]]; then
    for _ in {1..300}; do
      if grep -q '^MEASURE ' "$log.log"; then break; fi
      if ! kill -0 "$parent" 2>/dev/null; then cat "$log.log"; exit 1; fi
      sleep .05
    done
    child=$(awk '/^MEASURE / {print $2;exit}' "$log.log")
    [[ $child =~ ^[0-9]+$ && $(ps -o ppid= -p "$child" | tr -d ' ') == "$parent" ]]
    if [[ $mode == profile ]]; then
      profile_cpu
    elif [[ $mode == counters ]]; then
      # Same interval and server threads for counter values and denominator.
      # The tracepoint adds measurement overhead to the TCP send path.
      if ! "${profiler[@]}" stat -x, -e cycles:u,cycles:k,instructions:u,instructions:k \
        -e syscalls:sys_exit_sendto --filter 'ret == 18' -p "$child" -- sleep 2.5 2>"$log.stat"; then
        cat "$log.stat"; exit 1
      fi
      cat "$log.stat"
      awk -F, -v p="$name" -v r="$rate" -v n="$run" 'BEGIN{OFS=","} /cycles:|instructions:|sys_exit_sendto/ {print p,r,n,$3,$1,$4,$5}' "$log.stat" >> "$out/counters.csv"
    else
      "${tracer[@]}" -ff -s 0 -qq -p "$child" -o "$log.trace" || rc=$?
      [[ $rc == 124 ]]
      node scripts/tokio-samples.mjs trace "$out" "$name" "$rate" "$log.trace".[0-9]*
    fi
  fi
  if ! wait "$parent"; then cat "$log.log"; exit 1; fi
  if [[ $name == rill ]]; then
    grep -qx "RillAot GC=server processors=2" "$log.log"
    grep -qx 'RillAot finish=True timers=HierarchicalWheel' "$log.log"
  fi
  if (( rate )); then grep -qx 'PRIMED,39375' "$log.log"; fi
  if [[ $mode == plain ]]; then sed "s/^/$name,/" "$log.row" >> "$out/pressure.csv"
  else sed "s/^/$mode,$name,/" "$log.row" >> "$out/diagnostics.csv"; fi
}
if [[ ${1:-} == counters ]]; then
  (( ${#profiler[@]} ))
  echo 'profile,rate,run,event,value,active_ns,running_pct' > "$out/counters.csv"
  for run in 1 2 3; do
    for rate in 0 315000; do
      order=(rill tokio)
      if (( (run+rate/315000)%2==0 )); then order=(tokio rill); fi
      for name in "${order[@]}"; do trial counters "$name" "$rate" "$run"; done
    done
  done
  for file in manifest.txt counters.csv diagnostics.csv; do
    echo "BEGIN $file"
    cat "$out/$file"
  done
  echo 'END RECORDS'
  exit 0
fi
if [[ ${1:-} == windows ]]; then
  for run in 1 2 3; do
    for i in 0 1 2; do
      case $(( (i+run-1)%3 )) in
        0) width=16 refill=1 ;;
        1) width=16 refill=16 ;;
        2) width=64 refill=1 ;;
      esac
      order=(rill tokio)
      if (( (run+i)%2==0 )); then order=(tokio rill); fi
      for name in "${order[@]}"; do trial plain "$name" 0 "$run" "$width" "$refill"; done
    done
  done
  mv "$out/pressure.csv" "$out/windows.csv"
  mv "$out/manifest.txt" "$out/windows.txt"
  echo "Data in $out"
  exit 0
fi
for run in 1 2 3; do
  for rate in 0 315000; do
    order=(rill tokio)
    if (( (run+rate/315000)%2==0 )); then order=(tokio rill); fi
    for name in "${order[@]}"; do trial plain "$name" "$rate" "$run"; done
  done
done
if (( ${#profiler[@]} )); then
  for rate in 0 315000; do
    for name in rill tokio; do trial profile "$name" "$rate" 1; done
  done
fi
for name in tokio rill; do trial trace "$name" 0 1; done
for file in manifest.txt pressure.csv trace.csv hardware.csv cpu.csv leaves.csv diagnostics.csv; do
  echo "BEGIN $file"
  cat "$out/$file"
done
echo 'END RECORDS'
