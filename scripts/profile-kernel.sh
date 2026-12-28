#!/usr/bin/env bash
# Trace only processes we start here. Each attachment gets a separate trial.
set -euo pipefail
unset RILL_WS_READ_PROBES
cd "$(dirname "$0")/.."
app=benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
out=${RESULTS:-artifacts/kernel}
mkdir -p "$out"
if [[ -e $out/manifest.txt ]]; then out=$(mktemp -d "$out/run.XXXXXXXX"); fi
echo "Output in $out" >&2
export RILL_GC=server RILL_WS_ORDER=shuffle RILL_WS_IDLE_MS=3000 RILL_WS_COMPLETIONS=fifo
export RILL_SERVER_CPUS=${RILL_SERVER_CPUS:-1,3}
clients=${TWO_CPUS:-0,2}
workers=${WORKERS:-1}
read -ra engines <<< "${PEERS:-match-rill match-limit match-tokio match-cpp}"
read -ra modes <<< "${MODES:-passive server-cpu client-cpu server-wall client-wall}"
{
  echo "workers=$workers server=$RILL_SERVER_CPUS client=$clients"
  uname -srmo
  getconf CLK_TCK
  dotnet --version
  strace --version 2>/dev/null | head -1 || true
} > "$out/manifest.txt"
for mode in "${modes[@]}"; do
  case "$mode" in passive|server-cpu|client-cpu|server-wall|client-wall|server-stacks|client-stacks) ;; *) exit 2 ;; esac
  if [[ $mode == *-stacks ]]; then perf version; fi
  dotnet "$app" pressure header > "$out/$mode.csv"
  for engine in "${engines[@]}"; do
    [[ $engine =~ ^match-[a-z]+$ ]] || exit 2
    tag=$out/$mode-$engine
    echo "$mode $engine" >&2
    seconds=8
    if [[ $mode != passive && $mode != *-stacks ]]; then seconds=5; fi
    taskset -c "$clients" dotnet "$app" pressure "$engine" 4096 "$seconds" 2 1 "$workers" 2 36 1 buffer \
      >> "$out/$mode.csv" 2>"$tag.log" &
    parent=$!
    for _ in {1..300}; do
      if grep -q '^MEASURE ' "$tag.log"; then break; fi
      if ! kill -0 "$parent" 2>/dev/null; then cat "$tag.log"; wait "$parent"; exit 1; fi
      sleep .05
    done
    child=$(awk '/^MEASURE /{print $2;exit}' "$tag.log")
    [[ $child =~ ^[0-9]+$ && $(ps -o ppid= -p "$child" | tr -d ' ') == "$parent" ]]
    if [[ $mode == passive ]]; then
      sleep .5
      node scripts/kernel-sample.mjs "$parent" "$child" "$tag" 6
    else
      pid=$child
      if [[ $mode == client-* ]]; then pid=$parent; fi
      if [[ $mode == *-stacks ]]; then
        # Only on a host that permits kernel sampling for the selected process.
        # The raw capture stays under the ignored output directory.
        perf record -e cpu-clock:k -F 499 --call-graph fp -p "$pid" -o "$tag.data" -- sleep 5
        wait "$parent"
        perf report --stdio --no-children -i "$tag.data" > "$tag.txt"
        continue
      fi
      flags=()
      if [[ $mode == *-wall ]]; then flags+=(-w); fi
      status=0
      timeout -s INT 2.5s strace -f -qq -c "${flags[@]}" -p "$pid" -o "$tag.txt" || status=$?
      [[ $status == 124 ]] && grep -q 'total' "$tag.txt" || { echo "Trace failed ($status)" >&2; wait "$parent"; exit 1; }
    fi
    wait "$parent"
  done
done
