#!/usr/bin/env bash
# After scripts/build-matched.sh with Nettle. Keep the stock AOT build and
# the two-worker poller experiment in different directories.
set -euo pipefail
cd "$(dirname "$0")/.."
root=$PWD
app=$root/benchmarks/Rill.Benchmarks/bin/Release/net10.0/Rill.Benchmarks.dll
out=$root/artifacts/paired-poll
if [[ -e $out ]]; then out=$(mktemp -d "$out.XXXXXXXX"); fi
stage=$out/stage
mkdir -p "$stage/artifacts/peers"
ln -s "$root"/artifacts/peers/{librill_wire.so,http.bin,redis.bin} "$stage/artifacts/peers/"
case $(uname -m) in
  aarch64) rid=linux-arm64 ;;
  x86_64) rid=linux-x64 ;;
  *) exit 2 ;;
esac
cpus=${FOUR_CPUS:-$(python3 -c 'import os; print(",".join(map(str,sorted(os.sched_getaffinity(0))[:4])))')}
[[ $cpus =~ ^[0-9]+,[0-9]+,[0-9]+,[0-9]+$ ]]
IFS=, read -r a b c d <<< "$cpus"
[[ $(printf '%d\n' "$a" "$b" "$c" "$d" | sort -u | wc -l) == 4 ]]
export RILL_GC=server RILL_GC_REPORT=1 RILL_AOT_FINISH_BATCH=1 RILL_WS_PACED_WARMUP=1
export RILL_WS_IDLE_MS=3000 RILL_WS_ORDER=shuffle RILL_WS_COMPLETIONS=fifo RILL_TIMERS=HierarchicalWheel
unset RILL_WS_WORKER_CPUS RILL_NET_CPUS RILL_WS_TCPINFO RILL_WS_DRIVER RILL_WS_READ_PROBES RILL_WS_LANES DOTNET_PROCESSOR_COUNT
unset RILL_WS_GC RILL_POLL_TRIAL RILL_WS_REPLICA_CPUS RILL_WS_VERIFIER_CPUS
readelf -d artifacts/peers/librill_wire.so | grep 'NEEDED.*libnettle\.' >/dev/null
for kind in stock study; do
  constants=RILL_REUSE_OUTPUT
  dir=$root
  if [[ $kind == study ]]; then constants+=%3BRILL_POLL_PAIR; dir=$stage; fi
  dotnet publish benchmarks/peers/RillAot -c Release -r "$rid" -m:1 \
    -p:CppCompilerAndLinker=gcc -p:UseSharedCompilation=false -p:OptimizationPreference=Speed \
    -p:DefineConstants="$constants" --artifacts-path "$out/build-$kind" -o "$dir/artifacts/peers/aot-speed"
done
node tests/matched.mjs --aot-speed
for trial in level edge short pair-level pair-edge pair-short; do
  echo "Check $trial"
  (cd "$stage" && RILL_POLL_TRIAL=$trial node "$root/tests/matched.mjs" --poll-trial)
done
export RILL_SERVER_CPUS=$c,$d RILL_WS_SENDER_CPUS=$a,$b
{
  echo "revision=$(git rev-parse HEAD) client=$a,$b server=$c,$d policy=other workers=2 rounds=3 warm=2 seconds=4"
  uname -srmo
  LC_ALL=C lscpu | grep -E '^(Architecture|Vendor ID|Model name|Thread\(s\) per core|Hypervisor vendor|Virtualization type):'
  lscpu -e=CPU,CORE,SOCKET,CACHE
  if [[ -r /sys/fs/cgroup/cpu.max ]]; then cat /sys/fs/cgroup/cpu.max; fi
  dotnet --version
  pkg-config --modversion nettle
  rustc --version
  g++ -dumpfullversion
  sha256sum benchmarks/Rill.Benchmarks/bin/Release/net10.0/Rill.Benchmarks.dll \
    artifacts/peers/{librill_wire.so,aot-speed/RillAot,cpp-matched,rust/release/tokio-matched}
  (cd "$out" && sha256sum stage/artifacts/peers/aot-speed/RillAot)
} | tee "$out/manifest.txt"
echo 'END MANIFEST'
echo "profile,$(dotnet "$app" pressure header)" | tee "$out/pressure.csv"
echo 'profile,rate,run,turns,polls,events,repeats,blocks,calls,forwarded,merged,sleeps,read_B,written_B,allocated_B,gen0,gen1,gen2,pause_ticks,control_B' | tee "$out/poll.csv"
profiles=(level pair-short tokio pair-level edge stock short cpp pair-edge)
for run in 1 2 3; do
  for i in "${!profiles[@]}"; do
    rates=(0 315000)
    if (( (i+run)%2==0 )); then rates=(315000 0); fi
    for rate in "${rates[@]}"; do
      pos=$(( (i+3*(run-1)+4*(rate/315000))%9 ))
      profile=${profiles[pos]}
      engine=match-aot-speed-wheel
      dir=$root
      unset RILL_WS_GC RILL_POLL_TRIAL
      case $profile in
        tokio|cpp) engine=match-$profile ;;
        stock) ;;
        *) dir=$stage; export RILL_POLL_TRIAL=$profile RILL_WS_GC=1 ;;
      esac
      mode=(16 1 buffer 0)
      if (( rate )); then mode=(16 16 buffer "$rate" pooled-batch); fi
      log=$out/$run-$profile-$rate
      echo "Trial $run $profile $rate"
      if ! (cd "$dir" && timeout 50s chrt --other 0 taskset -c "$RILL_WS_SENDER_CPUS" \
        dotnet "$app" pressure "$engine" 4096 4 2 "$run" 2 2 "${mode[@]}") \
        >"$log.row" 2>"$log.log"; then cat "$log.log"; exit 1; fi
      if [[ $engine == match-aot-speed-wheel ]]; then
        grep -qx 'RillAot GC=server processors=2' "$log.log"
        grep -qx 'RillAot finish=True timers=HierarchicalWheel' "$log.log"
      fi
      if (( rate )); then grep -qx 'PRIMED,39375' "$log.log"; fi
      if [[ $dir == "$stage" ]]; then
        awk -F, -v p="$profile" -v r="$rate" -v t="$run" '
          $1=="GCPOINT" {n++; if(n==5) for(i=2;i<=6;i++) base[i]=$i
                             if(n==6) for(i=2;i<=6;i++) delta[i]=$i-base[i]}
          $1=="GCCHECK" {control=$2}
          $1=="POLLPAIR" {m++; if($2!=p || NF!=13) exit 1
            stats=p "," r "," t; for(i=3;i<=13;i++) stats=stats "," $i}
          END {if(n!=6 || m!=1 || control<4096) exit 1
            for(i=2;i<=6;i++) stats=stats "," delta[i]
            print stats "," control}' "$log.log" | tee -a "$out/poll.csv"
      fi
      sed "s/^/$profile,/" "$log.row" | tee -a "$out/pressure.csv"
    done
  done
done
echo 'END TRIALS'
node scripts/paired-poll-report.mjs "$out"
cat "$out/summary.md"
