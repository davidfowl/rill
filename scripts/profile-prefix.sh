#!/usr/bin/env bash
# Collect diagnostic rows only after all timed rotations have finished.
# profile-prefix.sh is also usable alone with the same pinned environment.
set -euo pipefail
cd "$(dirname "$0")/.."
out=${1:?output directory}
cpus=${2:?four CPUs}
app=benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
mkdir "$out/raw"
sha256sum --check --status "$out/blind/binaries.sha256"
echo "profile,$(dotnet "$app" pressure header)" > "$out/probe.csv"
echo 'profile,rate,run,turns,polls,events,repeats,blocks,calls,forwarded,merged,sleeps,read_B,written_B,allocated_B,gen0,gen1,gen2,pause_ticks,control_B' > "$out/poll.csv"
rate=315000
profiles=(level edge-prefix short short-prefix)
export RILL_WS_GC=1
for run in 1 2 3; do
  for i in 0 1 3 2; do
    profile=${profiles[(i+run-1)%4]}
    export RILL_POLL_TRIAL=$profile
    log=$out/probe-$profile-$run.log
    if ! chrt --batch 0 taskset -c "$cpus" dotnet "$app" pressure match-aot-speed-wheel \
      4096 4 2 "$run" 4 4 16 16 buffer "$rate" pooled-sleep > "$log.row" 2>"$log"; then
      cat "$log" >&2; exit 1
    fi
    grep -qx 'PRIMED,39375' "$log"
    grep -qx "RillAot poll=$profile" "$log"
    sed "s/^/$profile,/" "$log.row" >> "$out/probe.csv"
    awk -F, -v p="$profile" -v r="$rate" -v t="$run" '
      $1=="GCPOINT" {n++; if(n==5) for(i=2;i<=6;i++) base[i]=$i
                         if(n==6) for(i=2;i<=6;i++) delta[i]=$i-base[i]}
      $1=="GCCHECK" {control=$2}
      $1=="POLLPAIR" {m++; if($2!=p || NF!=13) exit 1
        stats=p "," r "," t; for(i=3;i<=13;i++) stats=stats "," $i}
      END {if(n!=6 || m!=1 || control<4096) exit 1
        for(i=2;i<=6;i++) stats=stats "," delta[i]
        print stats "," control}' "$log" | tee -a "$out/poll.csv"
  done
done
unset RILL_WS_GC RILL_POLL_TRIAL
if [[ -z ${PROFILE_PERF:-} ]]; then exit; fi
profiler=()
if [[ ${GITHUB_ACTIONS:-} == true ]]; then
  [[ $PROFILE_PERF == /usr/bin/perf || $PROFILE_PERF == /usr/lib/linux-tools/*/perf ]]
  profiler=(sudo -n)
fi
profiler+=("$PROFILE_PERF")
"${profiler[@]}" version >> "$out/manifest.txt"
echo 'profile,rate,process,domain,category,samples' > "$out/cpu.csv"
echo 'profile,rate,process,domain,symbol,samples' > "$out/leaves.csv"
for name in level edge-prefix short short-prefix tokio cpp; do
  engine=match-aot-speed-wheel
  unset RILL_POLL_TRIAL
  case $name in
    tokio|cpp) engine=match-$name ;;
    *) export RILL_POLL_TRIAL=$name ;;
  esac
  raw=$out/raw/$name
  chrt --batch 0 taskset -c "$cpus" dotnet "$app" pressure "$engine" \
    4096 6 2 1 4 4 16 16 buffer "$rate" pooled-sleep > "$raw.row" 2> "$raw.log" &
  parent=$!
  for _ in {1..300}; do
    if grep -q '^MEASURE ' "$raw.log"; then break; fi
    if ! kill -0 "$parent" 2>/dev/null; then cat "$raw.log"; exit 1; fi
    sleep .05
  done
  child=$(awk '/^MEASURE / {print $2;exit}' "$raw.log")
  [[ $child =~ ^[0-9]+$ && $(ps -o ppid= -p "$child" | tr -d ' ') == "$parent" ]]
  # Sample only this client and its own server, without changing sysctls.
  "${profiler[@]}" record -q -e cpu-clock -F 997 -g -p "$child,$parent" -o "$raw.perf" -- sleep 4
  wait "$parent"
  "${profiler[@]}" script -i "$raw.perf" -F pid,event,ip,sym,dso > "$raw.stacks"
  node scripts/tokio-samples.mjs stacks "$out" "$name" "$rate" "$raw.stacks" "$parent" "$child"
done
sha256sum --check --status "$out/blind/binaries.sha256"
