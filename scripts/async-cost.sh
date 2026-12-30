#!/usr/bin/env bash
# Compare callback and async handlers. Usage: async-cost.sh <part>
#   core     callback protocols before and after OnWake was added to the core
#   models   a 16-byte echo on each rung from callbacks to Rill.Async
#   apps     the HTTP and Redis samples in both models
#   foreign  a request that waits for thread pool work
#   nospin   the same with thread pool idle spinning off, to remove its CPU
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

# name|app|environment
bench() {
  local work=$1 file=$out/$1.csv; shift
  local n=$# r i row spec name dll env
  for ((r = 0; r < rounds; r++)); do
    for ((i = 0; i < n; i++)); do
      spec=${@:$(((i + r) % n + 1)):1}
      IFS='|' read -r name dll env <<< "$spec"
      # shellcheck disable=SC2086
      row=$(env $env dotnet "$dll" bench 1 2 2 2 "$work" Balanced)
      [[ -f $file ]] || echo "variant,round,${row%%$'\n'*}" > "$file"
      echo "$name,$r,${row#*$'\n'}" >> "$file"
    done
  done
}

runtime_async() {
  dotnet build benchmarks/Rill.Benchmarks -c Release -p:RuntimeAsync=true -p:UseSharedCompilation=false \
    --artifacts-path "$root/artifacts/runtime-async" -v q >&2
  echo "$root/artifacts/runtime-async/bin/Rill.Benchmarks/release/Rill.Benchmarks.dll"
}

case $part in
core)
  base=${BASE:-f61f6b6311fc70b139ccfb1b18a2eade08c5edbf}
  old=$root/artifacts/async-base
  [[ -d $old ]] || git worktree add --detach "$old" "$base" >&2
  (cd "$old" && dotnet build benchmarks/Rill.Benchmarks -c Release -p:UseSharedCompilation=false -v q >&2)
  echo "base=$base" >> "$out/manifest.txt"
  for work in redis ws; do
    bench $work "before|$old/$rel|RILL_API=inline-timed" "after|$app|RILL_API=inline-timed" "after-again|$app|RILL_API=inline-timed"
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
  bench hop "callback|$app|RILL_API=inline-timed" "callback-again|$app|RILL_API=inline-timed" "async|$app|RILL_API=async-timed" \
    "callback-lazy|$app|RILL_API=inline-timed RILL_LAZY_PAUSE=1" "async-lazy|$app|RILL_API=async-timed RILL_LAZY_PAUSE=1"
  bench task "callback|$app|RILL_API=inline-timed" "async|$app|RILL_API=async-timed"
  ;;
nospin)
  off=DOTNET_ThreadPool_UnfairSemaphoreSpinLimit=0
  bench hop "callback|$app|RILL_API=inline-timed $off" "callback-again|$app|RILL_API=inline-timed $off" "async|$app|RILL_API=async-timed $off" \
    "callback-lazy|$app|RILL_API=inline-timed RILL_LAZY_PAUSE=1 $off" "async-lazy|$app|RILL_API=async-timed RILL_LAZY_PAUSE=1 $off"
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
  elevate=()
  if [[ ${GITHUB_ACTIONS:-} == true ]]; then elevate=(sudo -n); fi
  perf=${PROFILE_PERF:-$(command -v perf || true)}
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
