#!/usr/bin/env bash
# Linux x64. Profiles only the server child of this benchmark invocation.
# Keep all timing rows from these runs out of the performance comparison.
set -euo pipefail
cd "$(dirname "$0")/.."
app=benchmarks/Rill.Benchmarks/bin/Release/net10.0/Rill.Benchmarks.dll
out=${RESULTS:-artifacts/profiles}
mkdir -p "$out"
if [[ -e "$out/started" ]]; then out=$(mktemp -d "$out/run.XXXXXXXX"); fi
touch "$out/started"
echo "Diagnostics under $out"
export RILL_GC=server
start_server() {
  local name=$1 work=$2 length=$3
  dotnet "$app" runtime "$name" "$work" 2 "$length" 2 1 > "$out/$tag.csv" &
  driver=$!
  child=
  for _ in {1..100}; do
    child=$(ps -o pid= --ppid "$driver" | awk 'NR==1 {print $1}' || true)
    if [[ -n $child ]]; then break; fi
    sleep .05
  done
  [[ -n $child ]] || { wait "$driver"; echo 'No server child found' >&2; exit 1; }
  sleep 2.5
  ps -L -p "$child" -o pid,tid,comm,pcpu,state > "$out/$tag.threads"
}

profile_managed() {
  local name=$1 work=$2
  tag="$name-$work"
  start_server "$name" "$work" 9
  dotnet-trace collect -p "$child" --profile dotnet-sampled-thread-time,dotnet-common \
    --duration 00:00:00:04 -o "$out/$tag.nettrace" > "$out/$tag-trace.log" &
  trace=$!
  dotnet-counters collect -p "$child" --counters System.Runtime --format csv --refresh-interval 1 \
    --duration 00:00:00:04 -o "$out/$tag-counters.csv"
  wait "$trace"
  wait "$driver"
  dotnet-trace report "$out/$tag.nettrace" topN -n 16 --inclusive > "$out/$tag-top.txt"
  DOTNET_JitDisasm='*Shard*:Service' DOTNET_JitStdOutFile="$out/$tag-jit.txt" \
    dotnet "$app" runtime "$name" "$work" 2 2 1 1 > "$out/$tag-jit.csv"
}

count_calls() {
  local name=$1 work=$2
  tag="$name-$work-syscalls"
  start_server "$name" "$work" 3
  strace -f -c -e trace=epoll_pwait2,epoll_wait,epoll_ctl,sendto,recvfrom,sendmsg,recvmsg,sendfile,write,writev,read,readv,futex \
    -p "$child" 2>"$out/$tag.strace"
  wait "$driver"
  grep -E 'sendfile|sendto|recvfrom|epoll_wait' "$out/$tag.strace"
}

if (($#)); then
  profile_managed "$1" http
  count_calls "$1" http
else
  profile_managed rill http
  profile_managed rill redis
  profile_managed shared http
  for name in rill bulk shared shared-bulk tokio tokio-shared; do count_calls "$name" http; done
  for name in rill tokio; do count_calls "$name" redis; done
fi
