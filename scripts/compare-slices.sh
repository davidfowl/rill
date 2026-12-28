#!/usr/bin/env bash
# Exploratory Linux scheduling control. The slice is inherited by each child.
# Check both the worker and the sender instead of trusting the launcher.
set -euo pipefail
cd "$(dirname "$0")/.."
root=$PWD
out=${SLICE_OUTPUT:-$root/artifacts/slice-control}
revision=$(git rev-parse HEAD)
case ${1:-} in
  '') mkdir "$out" ;;
  --after-control) [[ -e "$out/blind/key.txt" && ! -e "$out/manifest.txt" ]] ;;
  *) exit 2 ;;
esac
app=benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
for name in "${!RILL_@}"; do unset "$name"; done
unset DOTNET_PROCESSOR_COUNT DOTNET_gcServer COMPlus_gcServer WIRE_TIMESTAMPS DOTNET_TieredCompilation COMPlus_TieredCompilation
export RILL_GC=server RILL_GC_REPORT=1 RILL_AOT_FINISH_BATCH=1 RILL_GROUP_SLOTS=0
export RILL_WS_IDLE_MS=3000 RILL_WS_PACED_WARMUP=1 RILL_WS_TCPINFO=1 RILL_WS_LANES=1
export RILL_WS_ORDER=paired RILL_WS_COMPLETIONS=fifo
cpus=${FOUR_CPUS:-$(python3 -c 'import os; print(",".join(map(str,sorted(os.sched_getaffinity(0))[:4])))')}
[[ $cpus =~ ^[0-9]+,[0-9]+,[0-9]+,[0-9]+$ ]]
IFS=, read -r a b c d <<< "$cpus"
[[ $(printf '%d\n' "$a" "$b" "$c" "$d" | sort -nu | wc -l) == 4 ]]
export RILL_WS_TIMER_SLACK_NS=1
export RILL_SERVER_CPUS=$cpus RILL_WS_WORKER_CPUS=$cpus RILL_WS_SENDER_CPUS=$cpus
if [[ ${1:-} != --after-control ]]; then
  BLIND_OUTPUT="$out/blind" FOUR_CPUS="$cpus" bash scripts/blind-baseline.sh --paired-built
fi
cd "${BLIND_ROOT:-$root}"
sha256sum --check --status "$out/blind/binaries.sha256"
{
  echo "revision=$revision cpus=$cpus rounds=3 warm=2 seconds=4 offer=315000"
  chrt --version
  grep '^se.slice' /proc/self/sched
  (cd "$root" && sha256sum scripts/compare-slices.sh)
} > "$out/manifest.txt"
echo "profile,mode,primer,$(dotnet "$app" pressure header)" > "$out/pressure.csv"
keys=profile,mode,engine,run,window
echo "$keys,lane,updates,dispatched,verified,cpu_ns,dispatch_p99_us,p99_us,scheduled_p99_us,dispatch_misses,scheduled_misses,max_dispatch_us,max_scheduled_us,prior_slack_ns,slack_ns,extra_ns,work_ns" > "$out/lanes.csv"
echo "$keys,sockets,updates,sent,received,resent,requests,replies,segments_out,segments_in,retransmits,window_us,buffer_us" > "$out/tcp.csv"
echo 'profile,mode,run,side,lane,cpu,policy,slice_ns' > "$out/threads.csv"
sample() {
  local pid=$1 side=$2 path name lane cpu policy slice
  for path in /proc/"$pid"/task/*; do
    if ! read -r name < "$path/comm"; then continue; fi
    [[ $name =~ ^$side\ ([0-3])$ ]] || continue
    lane=${BASH_REMATCH[1]}
    cpu=$(awk '/^Cpus_allowed_list:/{print $2}' "$path/status")
    policy=$(awk '/^policy /{print $3}' "$path/sched")
    slice=$(awk '/^se.slice /{print $3}' "$path/sched")
    echo "$profile,$mode,$run,$side,$lane,$cpu,$policy,$slice" >> "$out/threads.csv"
  done
}

trial() {
  local run=$1 mode=$2 profile=$3 worker pid
  local engine=match-aot-speed-wheel log=$out/$run-$profile-$mode.log
  local id=$profile,$mode,$engine,$run,16
  local opts=(--"${profile%-*}")
  if [[ $profile == *-short ]]; then opts+=(-T 100000); fi
  unset RILL_WS_CLIENT_WORK_NS
  if [[ $mode == *-loaded ]]; then export RILL_WS_CLIENT_WORK_NS=1000; fi
  echo "Trial $id"
  chrt "${opts[@]}" 0 taskset -c "$cpus" dotnet "$app" pressure "$engine" \
    4096 4 2 "$run" 4 4 16 16 buffer 315000 pooled-sleep > "$log.row" 2> "$log" &
  pid=$!
  sleep 1.7
  worker=$(pgrep -P "$pid" -x RillAot)
  sample "$pid" Generator
  sample "$worker" Rill
  if ! wait "$pid"; then cat "$log" >&2; exit 1; fi
  grep -qx 'RillAot GC=server processors=4' "$log"
  grep -qx 'RillAot finish=True timers=HierarchicalWheel' "$log"
  grep -qx 'PRIMED,39375' "$log"
  sed -n "s/^TCPINFO,/$id,/p" "$log" >> "$out/tcp.csv"
  awk -F, -v id="$id" '
    /^SLACK,/{prior[$2]=$3; slack[$2]=$4}
    /^WORK,/{cost[$2]=$4; work[$2]=$5; count[$2]=$3}
    /^LANE,/{
      if ($2 in count && count[$2]!=$3) exit 1
      print id "," substr($0,6) "," prior[$2] "," slack[$2] "," cost[$2]+0 "," work[$2]+0
    }' "$log" >> "$out/lanes.csv"
  sed "s/^/$profile,$mode,39375,/" "$log.row" >> "$out/pressure.csv"
}
profiles=(batch-default batch-short other-default other-short)
modes=(high high-loaded)
for run in 1 2 3; do
  for k in 0 1; do
    for pos in 0 1 3 2; do
      trial "$run" "${modes[(run+k-1)%2]}" "${profiles[(pos+run+2*k-1)%4]}"
    done
  done
done
sha256sum --check --status "$out/blind/binaries.sha256"
