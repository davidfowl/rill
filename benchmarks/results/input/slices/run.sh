#!/usr/bin/env bash
# Local pilot only. Run from the root after the input comparison, passing
# the directory containing the candidate's artifacts/peers and a new output.
set -euo pipefail
host=$(realpath "$1")
out=$(realpath -m "$2")
mkdir "$out"
driver=benchmarks/Rill.Benchmarks/bin/Release/net11.0
app=$PWD/$driver/Rill.Benchmarks.dll
for name in "${!RILL_@}"; do unset "$name"; done
export RILL_WS_TIMER_SLACK_NS=1 RILL_WS_LANES=1 RILL_WS_IDLE_MS=3000 RILL_WS_PACED_WARMUP=1
export RILL_GC=server RILL_GC_REPORT=1 RILL_AOT_FINISH_BATCH=1 RILL_WS_ORDER=paired RILL_WS_COMPLETIONS=fifo
export RILL_SERVER_CPUS=0,1,2,3 RILL_WS_SENDER_CPUS=0,1,2,3 RILL_WS_WORKER_CPUS=0,1,2,3
export RILL_WS_TCPINFO=1 RILL_GROUP_SLOTS=0
{
  uname -srmo
  chrt --version
  sha256sum "$driver"/{Rill.Benchmarks,Rill}.dll
  cd "$host"
  sha256sum artifacts/peers/{librill_wire.so,aot-speed/RillAot}
} > "$out/manifest.txt"
echo "pair,requested_ns,$(dotnet "$app" pressure header)" > "$out/pressure.csv"
echo 'run,thread,cpu,policy,slice_ns' > "$out/threads.csv"
cd "$host"
run=0
for pair in 1 2 3 4; do
  requests=(0 100000)
  if ((pair%2==0)); then requests=(100000 0); fi
  for ns in "${requests[@]}"; do
    ((++run))
    options=(--batch)
    if ((ns)); then options+=(--sched-runtime "$ns"); fi
    log=$out/$run.log
    chrt "${options[@]}" 0 taskset -c "$RILL_SERVER_CPUS" dotnet "$app" pressure match-aot-speed-wheel \
      4096 4 2 "$run" 4 4 16 16 buffer 315000 pooled-sleep > "$log.row" 2> "$log" &
    client=$!
    # Snapshot this launch's threads before measurement. Require a verified
    # policy and affinity on each worker and sender, including inherited slices.
    if ! python3 - "$client" "$log" "$run" "$ns" >> "$out/threads.csv" <<'PY'
import pathlib,re,subprocess,sys,time
client=pathlib.Path('/proc',sys.argv[1],'task')
log=pathlib.Path(sys.argv[2])
for attempt in range(200):
    if log.is_file() and log.read_text().count('SLACK,')==4: break
    time.sleep(0.025)
else: raise RuntimeError('warm-up did not start')
server,=subprocess.check_output(['pgrep','-P',sys.argv[1],'-x','RillAot'],text=True).splitlines()
for root,name in [(client,'Generator'),(pathlib.Path('/proc',server,'task'),'Rill')]:
    seen=set()
    for task in root.iterdir():
        thread=(task/'comm').read_text().strip()
        if not re.fullmatch(name+' [0-3]',thread): continue
        sched=(task/'sched').read_text()
        cpu=re.search(r'Cpus_allowed_list:\s+(\S+)',(task/'status').read_text())[1]
        policy=re.search(r'^policy\s+:\s+(\d+)',sched,re.M)[1]
        duration=re.search(r'^se\.slice\s+:\s+(\d+)',sched,re.M)[1]
        if cpu!=thread[-1] or policy!='3' or sys.argv[4] not in ['0',duration]:
            raise RuntimeError((thread,cpu,policy,duration))
        print(sys.argv[3],thread,cpu,policy,duration,sep=',')
        seen.add(cpu)
    if seen!=set('0123'): raise RuntimeError((name,seen))
if 'MEASURE ' in log.read_text(): raise RuntimeError('observation overlapped measurement')
PY
    then
      wait "$client"
      exit 1
    fi
    wait "$client"
    grep -qx 'PRIMED,39375' "$log"
    grep -qx 'RillAot GC=server processors=4' "$log"
    grep -qx 'RillAot finish=True timers=HierarchicalWheel' "$log"
    sed "s/^/$pair,$ns,/" "$log.row" >> "$out/pressure.csv"
  done
done
