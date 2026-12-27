#!/usr/bin/env bash
# Compare process masks (split) or size and pin threads inside a fixed
# two-core mask per side (lanes). Sample /proc during the measured interval.
set -euo pipefail
cd "$(dirname "$0")/.."
app=benchmarks/Rill.Benchmarks/bin/Release/net10.0/Rill.Benchmarks.dll
study=${STUDY:-split}
case $study in
  split) layouts=(shared one_client blocks alternating one_server) ;;
  lanes) layouts=(blocks two_clients pin_clients two_workers pin_both paired paired16 paired8) ;;
  *) echo 'Expected STUDY=split or lanes' >&2; exit 1 ;;
esac
out=artifacts/split
if [[ -e $out ]]; then out=$(mktemp -d artifacts/split.XXXXXXXX); fi
mkdir -p "$out"
echo "Data in $out"
cpus=${FOUR_CPUS:-$(python3 -c 'import os; print(",".join(map(str, sorted(os.sched_getaffinity(0))[:4])))')}
[[ $cpus =~ ^[0-9]+,[0-9]+,[0-9]+,[0-9]+$ ]] || { echo "Need four allowed logical CPUs" >&2; exit 1; }
IFS=, read -r a b c d <<< "$cpus"
export DOTNET_PROCESSOR_COUNT=4 RILL_GC=server RILL_GC_REPORT=1 RILL_GROUP_SLOTS=0 RILL_AOT_FINISH_BATCH=1
export RILL_WS_IDLE_MS=3000 RILL_WS_ORDER=shuffle RILL_WS_COMPLETIONS=fifo
unset RILL_WS_WORKER_CPUS RILL_WS_SENDER_CPUS RILL_NET_CPUS RILL_WS_READ_PROBES RILL_WS_REPLICA_CPUS
{
  echo "revision=$(git rev-parse HEAD) cpus=$cpus rounds=2 warm=2 seconds=4 policy=SCHED_OTHER processors=4 study=$study"
  uname -srmo
  LC_ALL=C lscpu | grep -E '^(Architecture|Vendor ID|Model name|Thread\(s\) per core|Hypervisor vendor|Virtualization type):'
  lscpu -e=CPU,CORE,SOCKET,CACHE
  if [[ -r /sys/fs/cgroup/cpu.max ]]; then cat /sys/fs/cgroup/cpu.max; fi
  dotnet --version
  sha256sum artifacts/peers/{librill_wire.so,aot-speed/RillAot} "$app" "$(dirname "$app")/Rill.dll"
} | tee "$out/manifest.txt"
echo "layout,client_mask,server_mask,$(dotnet "$app" pressure header)" | tee "$out/pressure.csv"
echo 'layout,run,rate,side,thread,elapsed_ms,user_ms,kernel_ms,on_cpu_ms,run_queue_ms,slices,voluntary,involuntary' > "$out/threads.csv"
echo 'layout,run,rate,counter,delta' > "$out/tcp.csv"
echo 'layout,run,rate,finish,turns,polls,events,repeats' > "$out/lifetime.csv"
rates=(0 300000)
for run in 1 2; do
  for ((p=0;p<2;p++)); do
    rate=${rates[(p+run-1)%2]}
    for ((i=0;i<${#layouts[@]};i++)); do
      layout=${layouts[run==1?i:${#layouts[@]}-1-i]}
      unset RILL_WS_WORKER_CPUS RILL_WS_SENDER_CPUS
      export RILL_WS_ORDER=shuffle
      workers=4 senders=4 window=16
      case $layout in
        shared)      client=$cpus;   server=$cpus ;;
        one_client)  client=$a;      server=$b,$c,$d ;;
        blocks)      client=$a,$b;   server=$c,$d ;;
        two_clients|pin_clients|two_workers|pin_both|paired|paired16|paired8)
          client=$a,$b server=$c,$d senders=2 window=32
          if [[ $layout != two_clients ]]; then export RILL_WS_SENDER_CPUS=$client; fi
          if [[ $layout != two_clients && $layout != pin_clients ]]; then workers=2; fi
          if [[ $layout == pin_both || $layout == paired* ]]; then export RILL_WS_WORKER_CPUS=$server; fi
          if [[ $layout == paired* ]]; then export RILL_WS_ORDER=paired; fi
          if [[ $layout == paired16 ]]; then window=16; fi
          if [[ $layout == paired8 ]]; then window=8; fi ;;
        alternating) client=$a,$c;   server=$b,$d ;;
        one_server)  client=$a,$b,$c; server=$d ;;
      esac
      echo "Trial $layout $run $rate"
      path=$out/$layout-$run-$rate
      RILL_SERVER_CPUS=$server chrt --other 0 taskset -c "$client" dotnet "$app" pressure \
        match-aot-speed-wheel 4096 4 2 "$run" "$workers" "$senders" "$window" 1 buffer "$rate" > "$path.row" 2> "$path.log" &
      parent=$!
      child=
      for ((k=0;k<600;k++)); do
        child=$(awk '$1 == "MEASURE" {print $2}' "$path.log" 2>/dev/null || true)
        if [[ -n $child ]] || ! kill -0 "$parent" 2>/dev/null; then break; fi
        sleep .05
      done
      if [[ ! $child =~ ^[0-9]+$ ]]; then cat "$path.log" >&2; wait "$parent"; exit 1; fi
      # Check live masks on the actual event loop and sender threads. The
      # server starts inside the client mask before taskset replaces it.
      python3 - "$parent" "$client" "$child" "$server" "$senders" "$workers" <<'PY'
import os, sys
def verify(pid, mask, prefix, count, variable):
    pins = os.getenv(variable)
    cpus = list(map(int, mask.split(',')))
    wanted = set(cpus)
    names = {prefix + str(i): i for i in range(count)}
    if pins:
        assert pins == mask and count == len(cpus)
    assert os.sched_getaffinity(int(pid)) == wanted
    directory = '/proc/' + pid + '/task/'
    found = set()
    for tid in os.listdir(directory):
        try:
            with open(directory + tid + '/comm') as f:
                name = f.read().strip()
            if name in names:
                expected = {cpus[names[name]]} if pins else wanted
                assert os.sched_getaffinity(int(tid)) == expected, name
                found.add(name)
        except FileNotFoundError:
            pass
    assert len(found) == count, found
verify(sys.argv[1], sys.argv[2], 'Generator ', int(sys.argv[5]), 'RILL_WS_SENDER_CPUS')
verify(sys.argv[3], sys.argv[4], 'Rill ', int(sys.argv[6]), 'RILL_WS_WORKER_CPUS')
PY
      node scripts/kernel-sample.mjs "$parent" "$child" "$path" 2
      if ! wait "$parent"; then cat "$path.log" >&2; exit 1; fi
      grep -q '^RillAot GC=server processors=4' "$path.log"
      grep -q '^READY,1,' "$path.log"
      sed "s/^/$layout,${client//,/+},${server//,/+},/" "$path.row" | tee -a "$out/pressure.csv"
      sed -n "s/^READY,/$layout,$run,$rate,/p" "$path.log" >> "$out/lifetime.csv"
      awk -F, -v prefix="$layout,$run,$rate," '$2 ~ /^(Generator|Rill) [0-3]$/ {print prefix $0}' \
        "$path-threads.csv" >> "$out/threads.csv"
      tail -n +2 "$path-tcp.csv" | sed "s/^/$layout,$run,$rate,/" >> "$out/tcp.csv"
    done
  done
done
cat "$out/lifetime.csv" "$out/threads.csv" "$out/tcp.csv"
node scripts/disjoint-report.mjs "$out"
