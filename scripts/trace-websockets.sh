#!/usr/bin/env bash
# Run on Linux after building the shared protocol and the speed AOT host.
# Keep raw traces under artifacts/. Never use traced timings for comparison.
# Pass --all to include ordinary HTTP and pipelined Redis on both ends.
set -euo pipefail
cd "$(dirname "$0")/.."
out=artifacts/syscalls
mkdir -p "$out"
out=$(mktemp -d "$out/trace.XXXXXXXX")
echo "$out"
app=benchmarks/Rill.Benchmarks/bin/Release/net10.0/Rill.Benchmarks.dll
export RILL_GC=server RILL_GC_REPORT=1 RILL_AOT_FINISH_BATCH=1 RILL_WS_IDLE_MS=3000
export RILL_WS_ORDER=shuffle RILL_WS_COMPLETIONS=fifo
unset RILL_WS_WORKER_CPUS RILL_WS_SENDER_CPUS RILL_WS_READ_PROBES RILL_WS_TCPINFO RILL_WS_PACED_WARMUP RILL_WS_DRIVER
engine=match-aot-speed-wheel
command=(dotnet "$app" pressure "$engine" 4096 4 2 1 2 2 16 16 buffer)
{
  echo "revision=$(git rev-parse HEAD)"
  uname -srmo
  strace --version | head -1
  dotnet --version
  sha256sum "$app" artifacts/peers/{aot-speed/RillAot,librill_wire.so}
} > "$out/manifest.txt"
# A ptrace stop per setup call can stretch serial admission past the
# three-second deadline. Only disable idle expiry for the setup trace.
RILL_WS_IDLE_MS=0 strace -ff -qq -s 0 --seccomp-bpf -e trace=socket,connect,accept,accept4,setsockopt,fcntl,ioctl,epoll_ctl \
  -o "$out/setup" "${command[@]}" > "$out/setup.row" 2> "$out/setup.log"
trace_side() {
  local side=$1 tag=$2
  shift 2
  "$@" > "$out/$tag.row" 2> "$out/$tag.log" &
  client=$!
  for _ in {1..500}; do
    if grep -q '^MEASURE ' "$out/$tag.log"; then break; fi
    if ! kill -0 "$client" 2>/dev/null; then cat "$out/$tag.log" >&2; wait "$client"; exit 1; fi
    sleep .05
  done
  server=$(awk '/^MEASURE /{print $2;exit}' "$out/$tag.log")
  [[ $server =~ ^[0-9]+$ && $(ps -o ppid= -p "$server" | tr -d ' ') == "$client" ]]
  # A separate file per thread avoids ambiguous unfinished/resumed pairs.
  rc=0
  timeout -s INT 1s strace -ff -qq -s 0 -p "${!side}" -o "$out/$tag" || rc=$?
  wait "$client"
  [[ $rc == 124 ]]
}
for side in server client; do trace_side "$side" "$side" "${command[@]}"; done
if [[ ${1:-} == --all ]]; then
  export RILL_TRACE_NETWORK=1
  for work in http redis; do
    for side in server client; do
      trace_side "$side" "$side-$work" dotnet "$app" network "$engine" "$work" 2 4 2 1
    done
  done
fi
node scripts/syscall-report.mjs "$out"
cat "$out/calls.csv"
