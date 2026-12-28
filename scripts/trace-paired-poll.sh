#!/usr/bin/env bash
# Run after compare-paired-poll.sh. Reuse the binaries for all nine profiles.
set -euo pipefail
cd "$(dirname "$0")/.."
root=$PWD
study=$(realpath "${1:-artifacts/paired-poll}")
out=$(mktemp -d "$study/trace.XXXXXXXX")
echo "$out"
app=benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
# Reject a stale stage, for example after another build replaced a server.
grep -E '^[a-f0-9]{64}  artifacts/peers/' "$study/manifest.txt" | sha256sum -c
(cd "$study" && grep -E '^[a-f0-9]{64}  stage/' manifest.txt | sha256sum -c)
read -r _ client server _ < "$study/manifest.txt"
[[ $client =~ ^client=[0-9]+,[0-9]+$ && $server =~ ^server=[0-9]+,[0-9]+$ ]]
export RILL_SERVER_CPUS=${server#server=} RILL_WS_SENDER_CPUS=${client#client=}
export RILL_GC=server RILL_GC_REPORT=1 RILL_AOT_FINISH_BATCH=1 RILL_TIMERS=HierarchicalWheel
export RILL_WS_IDLE_MS=3000 RILL_WS_ORDER=shuffle RILL_WS_COMPLETIONS=fifo
unset RILL_WS_WORKER_CPUS RILL_NET_CPUS RILL_WS_TCPINFO RILL_WS_DRIVER RILL_WS_READ_PROBES RILL_WS_LANES DOTNET_PROCESSOR_COUNT
unset RILL_WS_GC RILL_WS_REPLICA_CPUS RILL_WS_VERIFIER_CPUS
{
  echo "client_revision=$(git rev-parse HEAD) $client $server"
  strace --version | head -1
  uname -srmo
  sha256sum "$app"
  sha256sum < "$study/manifest.txt"
} > "$out/tracer.txt"
echo 'profile,call,result,count' > "$out/trace.csv"
echo "profile,$(dotnet "$app" pressure header)" > "$out/traced.csv"
for profile in stock tokio cpp level edge short pair-level pair-edge pair-short; do
  unset RILL_POLL_TRIAL
  dir=$root
  engine=match-aot-speed-wheel
  case $profile in
    tokio|cpp) engine=match-$profile ;;
    stock) ;;
    *) dir=$study/stage; export RILL_POLL_TRIAL=$profile ;;
  esac
  log=$out/$profile
  echo "Trace $profile"
  (cd "$dir" && exec chrt --other 0 taskset -c "$RILL_WS_SENDER_CPUS" \
    dotnet "$root/$app" pressure "$engine" 4096 4 2 1 2 2 16 1 buffer 0) \
    > "$log.row" 2> "$log.log" &
  parent=$!
  for _ in {1..300}; do
    if grep -q '^MEASURE ' "$log.log"; then break; fi
    if ! kill -0 "$parent" 2>/dev/null; then cat "$log.log"; exit 1; fi
    sleep .05
  done
  child=$(awk '/^MEASURE / {print $2;exit}' "$log.log")
  [[ $child =~ ^[0-9]+$ && $(ps -o ppid= -p "$child" | tr -d ' ') == "$parent" ]]
  rc=0
  timeout -s INT 1.5s strace -ff -s 0 -qq -p "$child" -o "$log.trace" || rc=$?
  [[ $rc == 124 ]]
  node scripts/tokio-samples.mjs trace "$out" "$profile" 0 "$log.trace".[0-9]*
  if ! wait "$parent"; then cat "$log.log"; exit 1; fi
  if [[ $engine == match-aot-speed-wheel ]]; then
    grep -qx 'RillAot GC=server processors=2' "$log.log"
    grep -qx 'RillAot finish=True timers=HierarchicalWheel' "$log.log"
  fi
  sed "s/^/$profile,/" "$log.row" >> "$out/traced.csv"
done
cp "$study"/{manifest.txt,pressure.csv,poll.csv} "$out/"
node scripts/paired-poll-report.mjs "$out"
echo "Combined report at $out/summary.md"
