#!/usr/bin/env bash
# After the Nettle shared build and speed-optimized Native AOT publish.
set -euo pipefail
cd "$(dirname "$0")/.."
cpus=${FOUR_CPUS:-$(python3 -c 'import os; print(",".join(map(str,sorted(os.sched_getaffinity(0))[:4])))')}
[[ $cpus =~ ^[0-9]+,[0-9]+,[0-9]+,[0-9]+$ ]]
IFS=, read -r a b c d <<< "$cpus"
[[ $(printf '%d\n' "$a" "$b" "$c" "$d" | sort -u | wc -l) == 4 ]]
app=benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
study=${1:-verification}
case $study in
  verification) client=$a,$b workers=2 policy=other ;;
  ownership) client=$cpus workers=4 policy=batch ;;
  reserve|capacity|slack) client=$cpus workers=4 policy=batch ;;
  segments) client=$a,$b workers=2 policy=batch ;;
  *) echo "Expected verification, ownership, reserve, capacity, slack or segments" >&2; exit 1 ;;
esac
capacity=0
if [[ $study == capacity || $study == slack ]]; then capacity=1; fi
out=artifacts/$study
if [[ -e $out ]]; then out=$(mktemp -d "$out.XXXXXXXX"); fi
mkdir -p "$out"
echo "Data in $out"
export RILL_GC=server RILL_GC_REPORT=1 RILL_AOT_FINISH_BATCH=1 RILL_WS_PACED_WARMUP=1
export RILL_WS_IDLE_MS=3000 RILL_WS_COMPLETIONS=fifo RILL_WS_ORDER=shuffle RILL_SERVER_CPUS=$c,$d
unset RILL_WS_WORKER_CPUS RILL_WS_REPLICA_CPUS RILL_NET_CPUS RILL_WS_READ_PROBES DOTNET_PROCESSOR_COUNT RILL_WS_LANES
unset RILL_WS_TCPINFO RILL_WS_VERIFIER_CPUS RILL_WS_DRIVER RILL_WS_CLIENT_WORK_NS RILL_WS_TIMER_SLACK_NS
if [[ $study == ownership || $study == reserve || $capacity == 1 ]]; then
  export RILL_WS_SENDER_CPUS=$cpus RILL_WS_WORKER_CPUS=$cpus RILL_SERVER_CPUS=$cpus
  unset RILL_WS_VERIFIER_CPUS
fi
readelf -d artifacts/peers/librill_wire.so | grep 'NEEDED.*libnettle\.' >/dev/null
{
  echo "revision=$(git rev-parse HEAD) client=$client server=$RILL_SERVER_CPUS workers=$workers rounds=3 warm=2 seconds=4"
  if [[ $study == slack ]]; then
    echo "study=slack paired=$cpus policy=batch window=16 refill=16"
    echo 'loaded_ns=1000 rate=315000 slack_ns=50000,1'
  elif [[ $study == reserve || $study == capacity ]]; then
    echo "study=$study paired=$cpus disjoint_client=$a,$b disjoint_server=$c,$d policy=batch window=16 refill=16"
    if [[ $study == capacity ]]; then echo 'loaded_ns=1000 rate=315000 lost_claim=reserve'; fi
  fi
  uname -srmo
  LC_ALL=C lscpu | grep -E '^(Architecture|Vendor ID|Model name|Thread\(s\) per core|Hypervisor vendor|Virtualization type):'
  lscpu -e=CPU,CORE,SOCKET,CACHE
  if [[ $study == segments ]]; then
    for cpu in "$a" "$b" "$c" "$d"; do
      dir=/sys/devices/system/cpu/cpu$cpu
      echo "cpu=$cpu siblings=$(cat "$dir/topology/thread_siblings_list") L2=$(cat "$dir/cache/index2/shared_cpu_list" 2>/dev/null || echo unknown)"
    done
  fi
  if [[ -r /sys/fs/cgroup/cpu.max ]]; then cat /sys/fs/cgroup/cpu.max; fi
  dotnet --version
  dotnet --list-runtimes | awk '/^Microsoft.NETCore.App / {print $1,$2}'
  pkg-config --modversion nettle
  rustc --version
  g++ -dumpfullversion
  java -version 2>&1
  if [[ $study == slack ]]; then
    sha256sum "$app" artifacts/peers/{librill_wire.so,aot-speed/RillAot,cpp-matched,rust/release/tokio-matched} \
      benchmarks/Rill.Benchmarks/{ArrivalBatch,RefreshLab}.cs scripts/compare-verification.sh
  else
    sha256sum "$app" artifacts/peers/{librill_wire.so,aot-speed/RillAot,cpp-matched,rust/release/tokio-matched,uv-matched,libnetty_wire.so,netty/Matched*.class} \
      benchmarks/peers/Kestrel/bin/Release/net11.0/Rill.KestrelPeer.dll
  fi
} | tee "$out/manifest.txt"
if [[ $study == segments ]]; then
  dotnet "$app" poller-study | grep '^accept' | tee "$out/accept.csv"
fi
echo "scenario,profile,$(dotnet "$app" pressure header)" | tee "$out/pressure.csv"
if [[ $study == verification ]]; then
  echo "scenario,profile,run,updates,posted,return_p99_us,after_write_p99_us,peak,waits,wait_ns,longest_wait_ns,writer_cpu_ns,reader_cpu_ns,write_ns,write_p99_us,write_max_us,return_miss_500us" | tee "$out/split.csv"
  cases=(batch low elastic split burst grouped reserve)
elif [[ $study == segments ]]; then
  echo 'scenario,profile,run,sockets,updates,bytes_sent,bytes_received,bytes_retransmitted,data_out,data_in,segs_out,segs_in,retransmits,rwnd_limited_us,sndbuf_limited_us' | tee "$out/tcp.csv"
  cases=(direct315 reverse360 shared315 mixed315 direct360 reverse315 info315)
elif [[ $study == reserve || $capacity == 1 ]]; then
  export RILL_WS_LANES=1
  echo 'scenario,profile,run,lane,updates,dispatch_by_end,verified_by_end,cpu_ns,dispatch_p99_us,p99_us,scheduled_p99_us,dispatch_miss_500us,scheduled_miss_500us,dispatch_max_us,scheduled_max_us' | tee "$out/lanes.csv"
  cases=(spin315 separate360 fixed315 park360 separate315 spin360 park315)
  if [[ $capacity == 1 ]]; then
    echo 'scenario,profile,run,lane,updates,ns,work_cpu_ns' > "$out/work.csv"
    cases=(park315 separateDueLoaded315 due315 separateParkLoaded315 parkLoaded315 separateDue315 dueLoaded315 separatePark315)
    if [[ $study == slack ]]; then
      echo 'scenario,profile,run,lane,inherited_ns,slack_ns' > "$out/slack.csv"
      cases=(park315 parkTightLoaded315 parkTight315 parkLoaded315)
    fi
  fi
else
  cases=(paired315 shuffle360 paired300 shuffle315 paired360 shuffle300)
fi
# Three independent processes per cell. Rotate order within each scenario.
profiles=(rill cpp tokio libuv netty kestrel)
for run in 1 2 3; do
  for i in "${!cases[@]}"; do
    which=$(( (i + (run-1)*2) % ${#cases[@]} ))
    scenario=${cases[which]}
    count=6 rate=300000 window=256 refill=1 pacing=split
    case $scenario in
      direct*|reverse*|mixed*|shared*|info*)
        rate=$(( ${scenario: -3} * 1000 ))
        count=3 pacing=pooled-batch window=16 refill=16
        export RILL_WS_ORDER=paired RILL_WS_WORKER_CPUS=$c,$d
        unset RILL_WS_TCPINFO
        case $scenario in
          reverse*) export RILL_WS_WORKER_CPUS=$d,$c ;;
          mixed*) export RILL_WS_ORDER=shuffle ;;
          shared*) export RILL_WS_ORDER=shuffle; unset RILL_WS_WORKER_CPUS; count=6 ;;
          info*) export RILL_WS_TCPINFO=1; count=1 ;;
        esac ;;
      low) rate=120000 count=1 ;;
      split) count=3 ;;
      grouped) refill=16 count=1 ;;
      burst) rate=360000 count=3 ;;
      batch) rate=315000 pacing=pooled-batch window=16 refill=8 ;;
      elastic) rate=315000 pacing=pooled-elastic refill=8 ;;
      reserve) rate=360000 pacing=pooled-elastic refill=8 ;;
      fixed*|spin*|park*|due*|separate*)
        rate=$(( ${scenario: -3} * 1000 ))
        workers=4 count=3 client=$cpus window=16 refill=16 pacing=pooled-batch
        export RILL_WS_ORDER=paired RILL_WS_WORKER_CPUS=$cpus RILL_SERVER_CPUS=$cpus
        case $scenario in
          fixed*) pacing=batch ;;
          park*) pacing=pooled-sleep ;;
          separate*)
            workers=2 count=6 client=$a,$b
            export RILL_WS_ORDER=shuffle RILL_SERVER_CPUS=$c,$d
            unset RILL_WS_WORKER_CPUS ;;
        esac ;;
      paired*|shuffle*)
        export RILL_WS_ORDER=${scenario%???}
        rate=$(( ${scenario: -3} * 1000 ))
        count=3 window=16 pacing=fixed ;;
    esac
    if [[ $capacity == 1 ]]; then
      count=3 pacing=pooled-sleep
      if [[ $study == slack ]]; then
        export RILL_WS_TIMER_SLACK_NS=50000
        if [[ $scenario == *Tight* ]]; then export RILL_WS_TIMER_SLACK_NS=1; fi
      fi
      if [[ $scenario == due* || $scenario == separateDue* ]]; then pacing=pooled-due; fi
      unset RILL_WS_CLIENT_WORK_NS
      if [[ $scenario == *Loaded* ]]; then export RILL_WS_CLIENT_WORK_NS=1000; fi
    fi
    mode=("$pacing")
    if [[ $study == reserve || $capacity == 1 ]]; then
      senders=$workers
      export RILL_WS_SENDER_CPUS=$client
    elif [[ $pacing == fixed ]]; then
      senders=4
      mode=()
    elif [[ $pacing == split ]]; then
      senders=1
      export RILL_WS_SENDER_CPUS=$a RILL_WS_VERIFIER_CPUS=$b
    else
      senders=2
      export RILL_WS_SENDER_CPUS=$a,$b
      unset RILL_WS_VERIFIER_CPUS
    fi
    for ((j=0; j<count; j++)); do
      profile=${profiles[(j+run-1+which)%count]}
      engine=match-$profile
      if [[ $profile == rill ]]; then engine=match-aot-speed-wheel; fi
      log=$out/$run-$scenario-$profile.log
      echo "Trial $run $scenario $profile"
      if ! chrt --"$policy" 0 taskset -c "$client" dotnet "$app" pressure "$engine" 4096 4 2 "$run" "$workers" "$senders" "$window" "$refill" buffer "$rate" "${mode[@]}" \
        >"$log.row" 2>"$log"; then cat "$log"; exit 1; fi
      grep -qx "PRIMED,$((rate/8))" "$log"
      if [[ $profile == rill ]]; then
        grep -qx "RillAot GC=server processors=$workers" "$log"
        grep -qx 'RillAot finish=True timers=HierarchicalWheel' "$log"
      fi
      if [[ $profile == kestrel ]]; then grep -q '^kestrel GC=server ' "$log"; fi
      if [[ $scenario == info* ]]; then
        [[ $(grep -c '^TCPINFO,' "$log") == 1 ]]
        sed -n "s/^TCPINFO,/$scenario,$profile,$run,/p" "$log" | tee -a "$out/tcp.csv"
      fi
      if [[ $pacing == split ]]; then
        [[ $(grep -c '^SPLIT,' "$log") == 1 ]]
        sed -n "s/^SPLIT,/$scenario,$profile,$run,/p" "$log" | tee -a "$out/split.csv"
      fi
      if [[ $study == reserve || $capacity == 1 ]]; then
        [[ $(grep -c '^LANE,' "$log") == "$senders" ]]
        sed -n "s/^LANE,/$scenario,$profile,$run,/p" "$log" | sort -t, -k4,4n | tee -a "$out/lanes.csv"
      fi
      if [[ $study == slack ]]; then
        [[ $(grep -c '^SLACK,' "$log") == "$senders" ]]
        sed -n "s/^SLACK,/$scenario,$profile,$run,/p" "$log" | sort -t, -k4,4n >> "$out/slack.csv"
      fi
      if [[ $capacity == 1 && $scenario == *Loaded* ]]; then
        [[ $(grep -c '^WORK,' "$log") == "$senders" ]]
        sed -n "s/^WORK,/$scenario,$profile,$run,/p" "$log" | sort -t, -k4,4n >> "$out/work.csv"
      fi
      sed "s/^/$scenario,$profile,/" "$log.row" | tee -a "$out/pressure.csv"
    done
  done
done
if [[ $study == segments ]]; then
  node scripts/segments-report.mjs "$out"
else
  node scripts/verification-report.mjs "$out"
fi
cat "$out/summary.md"
