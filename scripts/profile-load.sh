#!/usr/bin/env bash
# Linux. Profile only fresh children of our load generator, never a server found by name.
set -euo pipefail
cd "$(dirname "$0")/.."
app=benchmarks/Rill.Benchmarks/bin/Release/net10.0/Rill.Benchmarks.dll
out=${RESULTS:-artifacts/load-profile}
mkdir -p "$out"
if [[ -e "$out/started" ]]; then out=$(mktemp -d "$out/run.XXXXXXXX"); fi
touch "$out/started"
echo "Output in $out"
export RILL_GC=server
launch() {
  local name=$1 clients=$2 duration=$3
  tag=$out/$4
  dotnet "$app" refresh "$name" "$clients" "$duration" 3 1 > "$tag.csv" 2>"$tag.log" &
  parent=$!
  for _ in {1..300}; do
    if grep -q '^MEASURE ' "$tag.log"; then break; fi
    if ! kill -0 "$parent" 2>/dev/null; then cat "$tag.log"; wait "$parent"; exit 1; fi
    sleep .05
  done
  child=$(awk '/^MEASURE /{print $2;exit}' "$tag.log")
  [[ -n $child && $(ps -o ppid= -p "$child" | tr -d ' ') == "$parent" ]]
}
case ${1:-all} in
  all|os)
    for engine in heap wheel; do
      n=${CLIENTS:-12288}
      seconds=${LOAD_SECONDS:-60}
      launch "$engine" "$n" "$seconds" "$engine-$n"
      node scripts/linux-sample.mjs "$child" "$tag" "$((seconds-2))"
      wait "$parent"
      tail -1 "$tag-process.csv"
    done
    ;;
esac
case ${1:-all} in
  all|trace)
    for engine in heap wheel; do
      launch "$engine" 4096 13 "$engine-eventpipe"
      dotnet-stack report -p "$child" > "$tag-stacks.txt"
      dotnet-trace collect -p "$child" --profile dotnet-sampled-thread-time,dotnet-common \
        --duration 00:00:00:05 -o "$tag.nettrace" > "$tag-trace.log" &
      trace=$!
      dotnet-counters collect -p "$child" --counters System.Runtime --format csv --refresh-interval 1 \
        --duration 00:00:00:05 -o "$tag-counters.csv"
      wait "$trace"
      wait "$parent"
      dotnet-trace report "$tag.nettrace" topN -n 20 --inclusive > "$tag-top.txt"
      launch "$engine" 1024 6 "$engine-syscalls"
      strace -f -c -e trace=epoll_pwait2,epoll_wait,epoll_ctl,sendto,recvfrom,read,write,futex,clone,clone3,mmap,munmap,mprotect \
        -p "$child" 2>"$tag.strace"
      wait "$parent"
    done
    ;;
esac
