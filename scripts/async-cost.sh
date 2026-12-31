#!/usr/bin/env bash
# Compare callback and async handlers. Usage: async-cost.sh <part>
#   core     callback protocols before and after OnWake was added to the core
#   models   a 16-byte echo on each rung from callbacks to Rill.Async
#   apps     the HTTP and Redis samples in both models
#   foreign  a request that waits for thread pool work
#   nospin   the same with thread pool idle spinning off, to remove its CPU
#   pause    read interest kept across a pause, with clients that send during it
#   sources  Task, the runtime's IValueTaskSource core and a hand-written source
#   layer    Rill.Async at an older revision (LAYER) against this one
#   handle   Rill.Async on a stack pointer (POINTER) against ConnectionHandle
#   ws       a WebSocket echo with the layers stacked in both orders
#   ws-work  the same with application work and with a handler that sometimes blocks
#   ws-turn  a helper between the handler and Rill.Async, before and after it could
#            continue in the same turn
#   ws-output  replies through a channel (OUTPUT) against ConnectionOutput
#   ws-detail  syscalls, context switches and idle memory of each stack
#   tools    GC, allocation, thread, syscall and CPU detail from external tools
# The timed parts alternate variants and run one of them twice as a noise control.
set -euo pipefail
cd "$(dirname "$0")/.."
root=$PWD
part=$1
out=${RESULTS:-artifacts/async-cost/$part}
mkdir -p "$out"
export DOTNET_gcServer=1 RILL_GC=server
rel=benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
app=$root/$rel
rounds=${ROUNDS:-6}
{
  echo "revision=$(git rev-parse HEAD) part=$part rounds=$rounds"
  uname -srmo
  LC_ALL=C lscpu | grep -E '^(Architecture|Model name|CPU\(s\)|Thread\(s\) per core):'
  dotnet --version
} > "$out/manifest.txt"

# name|app|environment|work, when it differs from the file name
bench() {
  local work=$1 file=$out/${file:-$1}.csv; shift
  local n=$# r i row spec name dll env other
  for ((r = 0; r < rounds; r++)); do
    for ((i = 0; i < n; i++)); do
      spec=${@:$(((i + r) % n + 1)):1}
      IFS='|' read -r name dll env other <<< "$spec"
      # shellcheck disable=SC2086
      row=$(env $env dotnet "$dll" bench 1 2 2 2 "${other:-$work}" Balanced)
      [[ -f $file ]] || echo "variant,round,${row%%$'\n'*}" > "$file"
      echo "$name,$r,${row#*$'\n'}" >> "$file"
    done
  done
}

elevate=()
if [[ ${GITHUB_ACTIONS:-} == true ]]; then elevate=(sudo -n); fi
# The server is a child of the load generator. Attach to it, never to the clients.
server() {
  local i
  for ((i = 0; i < 200; i++)); do
    pid=$(awk '/^SERVER / {print $2; exit}' "$1" 2>/dev/null || true)
    if [[ -n $pid ]]; then return; fi
    sleep .05
  done
  cat "$1" >&2; return 1
}

worktree() {
  local old=$root/artifacts/async-$1
  [[ -d $old ]] || git worktree add --detach "$old" "$2" >&2
  (cd "$old" && dotnet build benchmarks/Rill.Benchmarks -c Release -p:UseSharedCompilation=false -v q >&2)
  echo "$1=$2" >> "$out/manifest.txt"
  echo "$old/$rel"
}

runtime_async() {
  dotnet build benchmarks/Rill.Benchmarks -c Release -p:RuntimeAsync=true -p:UseSharedCompilation=false \
    --artifacts-path "$root/artifacts/runtime-async" -v q >&2
  echo "$root/artifacts/runtime-async/bin/Rill.Benchmarks/release/Rill.Benchmarks.dll"
}

case $part in
core)
  base=${BASE:-f61f6b6311fc70b139ccfb1b18a2eade08c5edbf}
  old=$(worktree base "$base")
  for work in redis ws; do
    bench $work "before|$old|RILL_API=inline-timed" "after|$app|RILL_API=inline-timed" "after-again|$app|RILL_API=inline-timed"
  done
  ;;
models)
  fast=$(runtime_async)
  dotnet "$app" async-cost callbacks > "$out/callbacks.csv"
  dotnet "$fast" async-cost callbacks > "$out/callbacks-runtime-async.csv"
  bench ping "callback|$app|RILL_API=inline-timed" "callback-again|$app|RILL_API=inline-timed" \
    "floor|$app|RILL_API=floor-timed" "async|$app|RILL_API=async-timed" "async-runtime|$fast|RILL_API=async-timed"
  for api in inline floor async; do
    RILL_API=$api-timed dotnet "$app" async-cost idle ping 2000 | sed "s/^/$api,/" >> "$out/idle.csv"
  done
  ;;
apps)
  for work in redis http; do
    bench $work "callback|$app|RILL_API=inline-timed" "callback-again|$app|RILL_API=inline-timed" "async|$app|RILL_API=async-timed"
  done
  ;;
foreign)
  bench hop "callback|$app|RILL_API=inline-timed RILL_LAZY_PAUSE=0" "callback-again|$app|RILL_API=inline-timed RILL_LAZY_PAUSE=0" "async|$app|RILL_API=async-timed RILL_LAZY_PAUSE=0" \
    "callback-lazy|$app|RILL_API=inline-timed RILL_LAZY_PAUSE=1" "async-lazy|$app|RILL_API=async-timed RILL_LAZY_PAUSE=1"
  bench task "callback|$app|RILL_API=inline-timed RILL_LAZY_PAUSE=0" "async|$app|RILL_API=async-timed RILL_LAZY_PAUSE=0"
  ;;
pause)
  # With two requests outstanding the next one is usually sent during the pause. The
  # delay work pauses for a millisecond, so there it always is.
  for run in "hop 2" "delay 1" "delay 2"; do
    read -r work depth <<< "$run"
    pipe=RILL_PIPELINE=$depth
    file=$work-depth$depth bench "$work" "callback|$app|RILL_API=inline-timed RILL_LAZY_PAUSE=0 $pipe" \
      "callback-again|$app|RILL_API=inline-timed RILL_LAZY_PAUSE=0 $pipe" \
      "callback-lazy|$app|RILL_API=inline-timed RILL_LAZY_PAUSE=1 $pipe" \
      "async|$app|RILL_API=async-timed RILL_LAZY_PAUSE=0 $pipe" "async-lazy|$app|RILL_API=async-timed RILL_LAZY_PAUSE=1 $pipe"
    for lazy in 0 1; do
      env RILL_REPORT_PID=1 RILL_API=inline-timed RILL_LAZY_PAUSE=$lazy $pipe \
        dotnet "$app" bench 1 5 1 2 "$work" Balanced > /dev/null 2> "$out/pid.log" &
      load=$!
      server "$out/pid.log"
      sleep 2.5
      "${elevate[@]}" timeout -s INT 1.5 strace -f -c -o "$out/$work-depth$depth-lazy$lazy.strace" -p "$pid" 2> /dev/null || true
      wait $load
      rm -f "$out/pid.log"
    done
  done
  ;;
sources)
  dotnet "$app" async-cost callbacks > "$out/callbacks.csv"
  bench ping "task|$app|RILL_API=floor-task" "core|$app|RILL_API=floor-timed" "core-again|$app|RILL_API=floor-timed" \
    "source|$app|RILL_API=floor-source"
  bench hop "task|$app|RILL_API=async-timed|task" "core|$app|RILL_API=async-timed|hop" "core-again|$app|RILL_API=async-timed|hop" \
    "source|$app|RILL_API=async-timed|hop-source"
  ;;
layer)
  # The default revision has SetDeadline, a connection timer, in place of tokens.
  old=$(worktree layer "${LAYER:-28dc7cb61f4ed6d9d58c7df804707f3e8b7f95dc}")
  for spec in "before-none|$old|async" "before-deadline|$old|async-timed" "none|$app|async" "token|$app|async-token" "timeout|$app|async-timed"; do
    IFS='|' read -r name dll api <<< "$spec"
    RILL_API=$api dotnet "$dll" async-cost idle ping 2000 | sed "s/^/$name,/" >> "$out/idle.csv"
  done
  dotnet "$app" async-cost callbacks > "$out/callbacks.csv"
  dotnet "$old" async-cost callbacks > "$out/callbacks-before.csv"
  for work in ping redis; do
    bench $work "before-deadline|$old|RILL_API=async-timed" "before-deadline-again|$old|RILL_API=async-timed" "before-none|$old|RILL_API=async" \
      "none|$app|RILL_API=async" "token|$app|RILL_API=async-token" "timeout|$app|RILL_API=async-timed"
  done
  ;;
handle)
  old=$(worktree pointer "${POINTER:-03c05473cec6d4a091a3d055cde752f32d863c53}")
  dotnet "$old" async-cost callbacks > "$out/callbacks-pointer.csv"
  dotnet "$app" async-cost callbacks > "$out/callbacks-handle.csv"
  dotnet "$old" async-cost callbacks > "$out/callbacks-pointer-again.csv"
  dotnet "$app" async-cost callbacks > "$out/callbacks-handle-again.csv"
  for name in pointer handle; do
    if [[ $name == pointer ]]; then dll=$old; else dll=$app; fi
    RILL_API=async dotnet "$dll" async-cost idle ping 2000 | sed "s/^/$name,/" >> "$out/idle.csv"
  done
  for work in ping redis; do
    bench $work "pointer|$old|RILL_API=async" "pointer-again|$old|RILL_API=async" "handle|$app|RILL_API=async" \
      "callback-before|$old|RILL_API=inline" "callback-after|$app|RILL_API=inline"
  done
  ;;
nospin)
  off=DOTNET_ThreadPool_UnfairSemaphoreSpinLimit=0
  bench hop "callback|$app|RILL_API=inline-timed RILL_LAZY_PAUSE=0 $off" "callback-again|$app|RILL_API=inline-timed RILL_LAZY_PAUSE=0 $off" "async|$app|RILL_API=async-timed RILL_LAZY_PAUSE=0 $off" \
    "callback-lazy|$app|RILL_API=inline-timed RILL_LAZY_PAUSE=1 $off" "async-lazy|$app|RILL_API=async-timed RILL_LAZY_PAUSE=1 $off"
  ;;
ws)
  for depth in 1 8; do
    env=RILL_PIPELINE=$depth
    file=echo-depth$depth bench wsecho "callback|$app|RILL_API=ws-callback $env" "callback-again|$app|RILL_API=ws-callback $env" \
      "over-async|$app|RILL_API=ws-over-async $env" "async-over|$app|RILL_API=async-over-ws $env" \
      "over-async-pool|$app|RILL_API=ws-over-async-pool $env" "async-over-pool|$app|RILL_API=async-over-ws-pool $env" \
      "async-over-direct|$app|RILL_API=async-over-ws-direct $env" \
      "app-over-async|$app|RILL_API=ws-over-async-app $env" "app-channel|$app|RILL_API=async-over-ws-channel $env" \
      "app-pool|$app|RILL_API=async-over-ws-app $env" "app-direct|$app|RILL_API=async-over-ws-app-direct $env"
  done
  ;;
ws-work)
  for env in RILL_WS_SPIN=20 RILL_WS_SPIN=100 RILL_WS_STALL=256; do
    file=${env#RILL_WS_} bench wsecho "callback|$app|RILL_API=ws-callback $env" "over-async|$app|RILL_API=ws-over-async $env" \
      "over-async-pool|$app|RILL_API=ws-over-async-pool $env" "async-over-pool|$app|RILL_API=async-over-ws-pool $env" \
      "async-over-direct|$app|RILL_API=async-over-ws-direct $env"
  done
  ;;
ws-turn)
  # This tree with only the async layer taken back to an earlier revision.
  worktree turn HEAD > /dev/null
  git -C artifacts/async-turn checkout "${TURN:-b22ebe5}" -- src/Rill.Async
  old=$(worktree turn HEAD)
  for spec in "wsecho 1" "wsecho 8" "ping 1" "hop 1"; do
    read -r work depth <<< "$spec"
    api=async; [[ $work == wsecho ]] && api=ws-over-async-helper
    env="RILL_API=$api RILL_PIPELINE=$depth"
    file=$work-depth$depth bench "$work" "before|$old|$env" "before-again|$old|$env" "after|$app|$env"
  done
  ;;
ws-output)
  old=$(worktree output "${OUTPUT:-fa92bf3}")
  for depth in 1 8; do
    env=RILL_PIPELINE=$depth
    file=echo-depth$depth bench wsecho "callback|$app|RILL_API=ws-callback $env" "channel|$old|RILL_API=async-over-ws-channel $env" \
      "channel-again|$old|RILL_API=async-over-ws-channel $env" "output|$app|RILL_API=async-over-ws-channel $env" \
      "output-worker|$app|RILL_API=async-over-ws-channel-worker $env" "handwritten|$app|RILL_API=async-over-ws-app $env" \
      "over-async|$app|RILL_API=ws-over-async-app $env"
  done
  for spec in "channel|$old|async-over-ws-channel" "output|$app|async-over-ws-channel" "handwritten|$app|async-over-ws-app"; do
    IFS='|' read -r name dll api <<< "$spec"
    RILL_API=$api dotnet "$dll" async-cost idle wsecho 2000 < /dev/null | sed "s/^/$name,/" >> "$out/idle.csv"
  done
  ;;
ws-detail)
  models="ws-callback ws-over-async async-over-ws ws-over-async-pool async-over-ws-pool async-over-ws-direct ws-over-async-app async-over-ws-channel async-over-ws-app"
  for api in $models; do
    RILL_API=$api dotnet "$app" async-cost idle wsecho 2000 < /dev/null | sed "s/^/$api,/" >> "$out/idle.csv"
    RILL_REPORT_PID=1 RILL_API=$api dotnet "$app" bench 1 4 1 2 wsecho Balanced > "$out/$api.row" 2> "$out/$api.log" &
    load=$!
    server "$out/$api.log"
    sleep 2
    switches() { cat /proc/"$pid"/task/*/status | awk -v api="$api" -v at="$1" '/ctxt_switches/ {n+=$2} END {print api "," at "," n}'; }
    switches start >> "$out/switches.csv"; sleep 1; switches end >> "$out/switches.csv"
    # Counts per message hold even though tracing slows the server.
    "${elevate[@]}" timeout -s INT 1.5 strace -f -c -o "$out/$api.strace" -p "$pid" 2> /dev/null || true
    wait $load
    rm "$out/$api.log"
  done
  ;;
tools)
  DOTNET_ROOT=$(dirname "$(readlink -f "$(command -v dotnet)")")
  export DOTNET_ROOT
  trap 'jobs -p | xargs -r kill 2> /dev/null || true' EXIT
  export DOTNET_ROLL_FORWARD=Major RILL_REPORT_PID=1 DOTNET_PerfMapEnabled=1
  tools=$root/artifacts/dotnet-tools
  for tool in counters trace gcdump; do
    [[ -x $tools/dotnet-$tool ]] || dotnet tool install "dotnet-$tool" --tool-path "$tools" >&2
  done
  dotnet build scripts/AllocationTypes.cs -c Release -o artifacts/allocation-types -v q >&2
  perf=${PROFILE_PERF:-$(command -v perf || true)}
  for work in ${WORKS-ping hop task}; do
    for api in inline async; do
      name=$work-$api
      echo "== $name" >&2
      RILL_API=$api-timed dotnet "$app" async-cost threads $work > "$out/$name.threads.csv" 2> /dev/null
      RILL_API=$api-timed dotnet "$app" bench 1 15 1 2 $work Balanced > "$out/$name.row" 2> "$out/$name.log" &
      load=$!
      server "$out/$name.log"
      sleep 2.5
      "$tools/dotnet-counters" collect -p "$pid" --counters System.Runtime --refresh-interval 1 --duration 00:00:04 \
        --format csv -o "$out/$name.counters.csv" > /dev/null
      if [[ -n $perf ]]; then
        "${elevate[@]}" "$perf" record -q -e cpu-clock -F 997 -p "$pid" -o "$out/$name.perf" -- sleep 3 >&2 || true
      fi
      # Ratios within the traced window hold even though tracing slows the server.
      "${elevate[@]}" timeout -s INT 1.5 strace -f -c -o "$out/$name.strace" -p "$pid" 2> /dev/null || true
      wait $load
      if [[ -n $perf ]]; then
        "${elevate[@]}" "$perf" report -f -i "$out/$name.perf" --stdio --no-children --sort comm,sym -w 20,110 2> /dev/null |
          grep -vE '^(#|$)' | head -45 > "$out/$name.symbols.txt" || true
        "${elevate[@]}" rm -f "$out/$name.perf"
      fi
      RILL_API=$api-timed dotnet "$app" bench 1 6 1 2 $work Balanced > /dev/null 2> "$out/$name.log" &
      load=$!
      server "$out/$name.log"
      sleep 2.5
      "$tools/dotnet-trace" collect -p "$pid" --profile gc-verbose --duration 00:00:03 -o "$out/$name.nettrace" > /dev/null
      wait $load
      dotnet artifacts/allocation-types/AllocationTypes.dll "$out/$name.nettrace" > "$out/$name.types.txt"
      rm -f "$out/$name.log" "$out/$name.nettrace"
    done
  done
  for api in ${IDLE-inline floor async}; do
    mkfifo "$out/hold"
    RILL_API=$api-timed dotnet "$app" async-cost idle ping 2000 < "$out/hold" > "$out/idle-$api.csv" 2> "$out/idle.log" &
    load=$!
    exec 7> "$out/hold"
    server "$out/idle.log"
    for ((i = 0; i < 200; i++)); do [[ $(wc -l < "$out/idle-$api.csv") -ge 2 ]] && break; sleep .05; done
    "$tools/dotnet-gcdump" collect -p "$pid" -o "$out/$api.gcdump" > /dev/null
    "$tools/dotnet-gcdump" report "$out/$api.gcdump" |
      awk '$1 ~ /^[0-9,]+$/ && $2 ~ /^[0-9,]+$/ { b=$1; n=$2; gsub(",","",b); gsub(",","",n); $1=$2=""; if (n >= 1000) print b*n, n, b, $0 }' |
      sort -rn | sed '1i total_B count object_B type' > "$out/idle-$api.types.txt"
    echo >&7; exec 7>&-
    wait $load
    rm -f "$out/hold" "$out/idle.log" "$out/$api.gcdump"
  done
  ;;
*) echo "Unknown part $part" >&2; exit 2 ;;
esac
