#!/usr/bin/env bash
# Separate diagnostic client on a single lane of the four-pair workload.
# The usual client has no timeline writes or group timestamp probes.
set -euo pipefail
cd "$(dirname "$0")/.."
out=${1:?output directory}
cpus=${2:?CPU list}
app=artifacts/handoff-build/bin/Rill.Benchmarks/release/Rill.Benchmarks.dll
test -f "$app"
dotnet build scripts/WakeTrace.cs -c Release -o "$out/tools" -v:q
sha256sum "$app" >> "$out/manifest.txt"
unset RILL_WS_CLIENT_WORK_NS
profiler=()
if [[ -n ${PROFILE_PERF:-} ]]; then
  if [[ ${GITHUB_ACTIONS:-} == true ]]; then
    [[ $PROFILE_PERF == /usr/bin/perf || $PROFILE_PERF == /usr/lib/linux-tools/*/perf ]]
    profiler=(sudo -n)
  fi
  profiler+=("$PROFILE_PERF")
  "${profiler[@]}" version >> "$out/manifest.txt"
fi
dotnet "$out/tools/WakeTrace.dll" header > "$out/handoff.csv"
echo "profile,$(dotnet "$app" pressure header)" > "$out/probe.csv"
for profile in batch-batch other-batch other-other batch-other; do
  echo "Diagnostic $profile"
  export RILL_SERVER_SCHED=${profile%-*}
  log=$out/probe-$profile
  chrt "--${profile#*-}" 0 taskset -c "$cpus" dotnet "$app" pressure match-aot-speed-wheel \
    4096 4 2 1 4 4 16 16 buffer 315000 pooled-sleep > "$log.row" 2> "$log.log" &
  parent=$!
  sleep 1
  dotnet "$out/tools/Placement.dll" check "$parent" "$cpus" "$profile" high > "$log.tasks"
  read -r child worker sender _ < "$log.tasks"
  for _ in {1..250}; do
    if grep -q "^MEASURE $child " "$log.log"; then break; fi
    kill -0 "$parent" || { tail "$log.log"; exit 1; }
    sleep .025
  done
  grep -q "^MEASURE $child " "$log.log"
  trace=()
  status=disabled
  if (( ${#profiler[@]} )); then
    # Kernel-side filters restrict output to switches involving the two
    # measured threads and their wakeups. Never collect unfiltered stacks.
    status=unavailable
    if "${profiler[@]}" record -q --clockid mono -C "${cpus%%,*}" -m 1024 \
       -e sched:sched_switch --filter "prev_pid == $worker || next_pid == $worker || prev_pid == $sender || next_pid == $sender" \
       -e sched:sched_wakeup --filter "pid == $sender || pid == $worker" \
       -o "$log.perf" -- sleep 2 2>"$log.err"; then
      "${profiler[@]}" script -i "$log.perf" --ns -F time,event,trace > "$log.trace" 2>>"$log.err"
      if grep -Eiq 'lost [1-9]|PERF_RECORD_LOST|lost samples' "$log.err" "$log.trace"; then
        status=lost
      else
        trace=("$log.trace")
        status=recorded
      fi
    fi
    if [[ $status != recorded ]]; then head -8 "$log.err" >&2; fi
  fi
  wait "$parent" || { tail "$log.log"; exit 1; }
  grep -qx 'PRIMED,39375' "$log.log"
  grep -qx 'RillAot GC=server processors=4' "$log.log"
  grep -qx 'RillAot finish=True timers=HierarchicalWheel' "$log.log"
  echo "trace $profile $status" >> "$out/manifest.txt"
  dotnet "$out/tools/WakeTrace.dll" "$profile" "$log.log" "$sender" "$worker" "${trace[@]}" | tee -a "$out/handoff.csv"
  sed "s/^/$profile,/" "$log.row" >> "$out/probe.csv"
done
sha256sum --check --status "$out/blind/binaries.sha256"
