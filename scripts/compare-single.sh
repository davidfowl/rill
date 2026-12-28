#!/usr/bin/env bash
# Linux matched WebSocket processes. One listener and four worker/sender pairs.
set -euo pipefail
cd "$(dirname "$0")/.."
study=${STUDY:-single}
out=${RESULTS:-artifacts/$study}
app=benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
profiles=(aot-speed tokio cpp)
rounds=${ROUNDS:-3}
case "$study" in
  single)   modes=(unpaced fixed) ;;
  lean)     modes=(unpaced fixed); profiles=(aot-speed-reuse tokio cpp) ;;
  arrivals) modes=(fixed pooled) ;;
  slots)    modes=(0 1); profiles=(aot-slots); rounds=${ROUNDS:-4} ;;
  dispatch) modes=(unpaced); profiles=(default home finish both tokio cpp); order=(0 1 5 2 4 3); rounds=${ROUNDS:-6} ;;
  dispatch-paced) modes=(fixed); profiles=(default finish tokio cpp); order=(0 1 3 2); rounds=${ROUNDS:-4} ;;
  *) echo "Expected single, arrivals, slots, dispatch, dispatch-paced or lean" >&2; exit 1 ;;
esac
mkdir -p "$out"
if [[ -e $out/manifest.txt ]]; then out=$(mktemp -d "$out/run.XXXXXXXX"); fi
out=$(realpath "$out")
echo "Output in $out" >&2
export RILL_GC=server RILL_GC_REPORT=1 RILL_WS_COMPLETIONS=fifo RILL_WS_IDLE_MS=3000 RILL_WS_ORDER=paired
unset RILL_WS_READ_PROBES RILL_WS_REPLICA_CPUS RILL_GROUP_SLOTS RILL_AOT_FINISH_BATCH
export RILL_WS_WORKER_CPUS=${FOUR_CPUS:-0,1,2,3}
export RILL_WS_SENDER_CPUS="$RILL_WS_WORKER_CPUS" RILL_SERVER_CPUS="$RILL_WS_WORKER_CPUS"
cwd=$PWD
prefix=profile
variant=${profiles[0]}
if [[ $study == slots ]]; then
  prefix=grouped
  # The two orders use exactly the same binary in a private asset directory.
  cwd=$(mktemp -d "$PWD/artifacts/slots.XXXXXXXX")
  mkdir -p "$cwd/artifacts/peers"
  ln -s "$PWD/artifacts/peers/aot-slots" "$cwd/artifacts/peers/aot"
  ln -s "$PWD/artifacts/peers/librill_wire.so" "$cwd/artifacts/peers/librill_wire.so"
elif [[ $study == dispatch* || $study == lean ]]; then
  variant=aot-speed-reuse
  if [[ $study == dispatch* ]]; then
    variant=aot-dispatch
    echo 'profile,run,finish,turns,polls,events,repeats' > "$out/lifetime.csv"
  fi
  lean=$(mktemp -d "$PWD/artifacts/lean.XXXXXXXX")
  mkdir -p "$lean/artifacts/peers"
  ln -s "$PWD/artifacts/peers/$variant" "$lean/artifacts/peers/aot-speed"
  ln -s "$PWD/artifacts/peers/librill_wire.so" "$lean/artifacts/peers/librill_wire.so"
fi
{
  echo "rounds=$rounds $study=1 cpus=$RILL_SERVER_CPUS"
  LC_ALL=C chrt -p "$$" | sed -n '1s/^.*: /policy=/p'
  uname -srmo
  lscpu -e=CPU,CORE,CACHE
  if [[ -r /sys/fs/cgroup/cpu.max ]]; then cat /sys/fs/cgroup/cpu.max; fi
  dotnet --version
  if [[ $study == slots ]]; then
    sha256sum artifacts/peers/{librill_wire.so,aot-slots/RillAot} "$app"
  else
    rustc --version
    g++ --version | head -1
    sha256sum artifacts/peers/librill_wire.so "artifacts/peers/$variant/RillAot" artifacts/peers/{cpp-matched,rust/release/tokio-matched} "$app" "$(dirname "$app")/Rill.dll"
  fi
} > "$out/manifest.txt"
echo "$prefix,$(dotnet "$app" pressure header)" > "$out/pressure.csv"
app=$PWD/$app
for ((r=1;r<=rounds;r++)); do
  for ((j=0;j<${#modes[@]};j++)); do
    mode=${modes[(r+j-1)%${#modes[@]}]}
    for ((i=0;i<${#profiles[@]};i++)); do
      profile=${profiles[(r+i+j-1)%${#profiles[@]}]}
      if [[ $study == dispatch* ]]; then
        # Each profile precedes every other one exactly once within
        # rounds over one complete rotation.
        profile=${profiles[(r-1+order[i])%${#profiles[@]}]}
      fi
      label=$profile
      engine=match-$profile
      dir=$cwd
      if [[ $profile == aot-speed || $profile == aot-speed-reuse ]]; then engine=match-aot-speed-wheel; fi
      if [[ $profile == aot-speed-reuse ]]; then dir=$lean; fi
      if [[ $study == dispatch* ]]; then
        unset RILL_AOT_FINISH_BATCH RILL_GROUP_SLOTS
        if [[ $profile != tokio && $profile != cpp ]]; then
          dir=$lean
          engine=match-aot-speed-wheel
          export RILL_GROUP_SLOTS=0 RILL_AOT_FINISH_BATCH=0
          if [[ $profile == home || $profile == both ]]; then export RILL_GROUP_SLOTS=1; fi
          if [[ $profile == finish || $profile == both ]]; then export RILL_AOT_FINISH_BATCH=1; fi
        fi
      fi
      case "$mode" in
        0|1) label=$mode; engine=match-aot-wheel; export RILL_GROUP_SLOTS="$mode"; args=(0) ;;
        unpaced) args=(0) ;;
        fixed) args=(300000) ;;
        pooled) args=(300000 pooled) ;;
      esac
      echo "$r $profile $mode" >&2
      log=$out/$profile-$r.log
      (
        cd "$dir"
        if [[ -n ${RILL_AOT_FINISH_BATCH:-} ]]; then exec 2>"$log"; fi
        taskset -c "$RILL_WS_SENDER_CPUS" dotnet "$app" pressure \
          "$engine" 4096 4 2 "$r" 4 4 16 1 buffer "${args[@]}"
      ) | sed "s/^/$label,/" >> "$out/pressure.csv"
      if [[ -n ${RILL_AOT_FINISH_BATCH:-} ]]; then
        grep -q "^READY,$RILL_AOT_FINISH_BATCH," "$log"
        sed -n "s/^READY,/$label,$r,/p" "$log" >> "$out/lifetime.csv"
      fi
    done
  done
done
node scripts/locality-report.mjs "$out"
