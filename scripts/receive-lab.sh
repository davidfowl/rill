#!/usr/bin/env bash
# Run after scripts/build-matched.sh on a Linux x64 or Arm64 machine with four CPUs.
# Baseline and candidate have identical compiler options and one shared parser.
set -euo pipefail
cd "$(dirname "$0")/.."
root=$PWD
relative=benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
app=$root/$relative
layout=${LAYOUT:-paired}
study=$layout
reserve=0
case $study in
  prefix|constants|input) layout=paired; reserve=1 ;;
  shared315) layout=shared; reserve=1 ;;
  isolated315|isolated-overlap) layout=isolated ;;
  refresh|turn|write|dequeue|readwait|waitbatch|context|scratch) layout=paired ;;
esac
case $layout in
  paired)
    builds=(baseline candidate)
    profiles=(baseline candidate tokio cpp)
    order=(0 1 3 2)
    rounds=4 stride=1 warm=2 policy=batch ordering=paired ;;
  shared|isolated)
    builds=(candidate)
    profiles=(candidate tokio cpp libuv netty kestrel)
    order=(0 1 5 2 4 3)
    rounds=3 stride=2 warm=4 policy=other ordering=shuffle ;;
  *) echo "Expected LAYOUT=paired, shared, shared315, isolated, isolated315, isolated-overlap, refresh, turn, write, dequeue, readwait, waitbatch, context, prefix, constants, input or scratch" >&2; exit 1 ;;
esac
out=$root/artifacts/receive
if [[ -e $out ]]; then out=$(mktemp -d "$root/artifacts/receive.XXXXXXXX"); fi
mkdir -p "$out"
echo "Data in $out"
base=23095c30b8f69016d5724eebe095b8a7e2e285c0
# The handoff experiment stays available without complicating the runtime.
# The six-transport comparison defaults to the source being developed.
version=${RILL_RX_VERSION:-}
if [[ $study == refresh ]]; then
  base=7df80dabf65ad2e0a3a84b9e9b7fb16cf845e892
  # The old connection API predates direct array writes. Use the original
  # timer study's matched protocol on both sides of this comparison.
  version=archived
elif [[ $study == turn ]]; then
  base=b2e0fb7aa9f977a123f205307a5bf3d766e3add4
  version=archived
elif [[ $study == write ]]; then
  base=b4a0feab10444b76676ff82d6928f4d337f794c6
  version=archived
elif [[ $study == dequeue ]]; then
  base=85b4f7f300ec9073f2811586125e24fd9c5e05e9
  version=archived
elif [[ $study == readwait ]]; then
  base=ad150d0e099c6f17a07014289cc0e0a67e2a7bb3
  version=archived
elif [[ $study == waitbatch ]]; then
  base=16bed54c5deaec70d1626ff39d8faa8a59a2bcd7
  version=archived
elif [[ $study == context ]]; then
  base=3d91530ce7425f2553b14d31059fb55797866d8a
  version=archived
elif [[ $study == scratch ]]; then
  base=178e12b8ef8758a33ced38c0eb619f138e5354bc
  version=archived
elif [[ $study == prefix || ($study == shared315 && $version == archived) ]]; then
  base=1e6267720d03abde138b8839920233f3ded2fb91
  version=archived
elif [[ $study == constants ]]; then
  base=167411f3e79ccc1e4cdabe7ada330017ff521561
  version=archived
elif [[ $study == input ]]; then
  base=e618d6ada442d0d9b96fdb35ac29cda884dc7f81
  version=archived
elif ((reserve)); then
  base=1e6267720d03abde138b8839920233f3ded2fb91
  version=working
elif [[ -z $version ]]; then
  if [[ $layout == paired ]]; then version=scratch; else version=working; fi
fi
case $version in
  working) revision=$(git rev-parse HEAD) ;;
  archived)
    case $study in
      refresh) revision=b218c3b581d467fa3c3e701da2f2f8584cad9606 ;;
      turn) revision=50f051f548985eafa6b03dadaa89e5eb55cfbc63 ;;
      write) revision=bf6683c3f658d77adc56f6f4f36fc75f55159ae7 ;;
      dequeue) revision=283c91c0a6b219d2a6bc825befab6a6856549bda ;;
      readwait) revision=d98d7cfddca0d1cbb7ad80662b96e7a2626d034c ;;
      waitbatch) revision=700164da1c9b146360a8a38562c6543e01500ece ;;
      context) revision=c0c42c3b8a8534d24a86bcf551d52c1670ac9c97 ;;
      prefix|shared315) revision=167411f3e79ccc1e4cdabe7ada330017ff521561 ;;
      constants) revision=74c3c24d90f74daad2fb6fa864ad81e59a46dae9 ;;
      scratch) revision=bfff8846036f5526ff39a40273ec5fae7e1a66d9 ;;
      input) revision=6672f9047d70911e0e800fbace5f37bd01b34546 ;;
      *) exit 1 ;;
    esac ;;
  scratch) revision=3b25bd18c31e10526d4fc0677e27caa284812a1e ;;
  *) echo "Expected RILL_RX_VERSION=working or scratch" >&2; exit 1 ;;
esac
case $(uname -m) in
  x86_64) rid=linux-x64 ;;
  aarch64) rid=linux-arm64 ;;
  *) exit 1 ;;
esac
build=diagnostic
symbols=RILL_SLOT_STUDY%3BRILL_REUSE_OUTPUT
if [[ $study != paired && $version != scratch ]]; then
  build=optimized
  symbols=RILL_REUSE_OUTPUT
fi
wire=artifacts/peers/librill_wire.so
if readelf -d "$wire" | grep -q 'NEEDED.*libnettle\.'; then
  provider=nettle
elif readelf -d "$wire" | grep -q 'NEEDED.*libcrypto\.'; then
  provider=libcrypto
else
  echo "Unknown WebSocket handshake provider" >&2; exit 1
fi
stage=$(mktemp -d "$root/artifacts/hosts.XXXXXXXX")
if [[ $version != working ]]; then
  mkdir "$stage/candidate"
  git archive "$revision" Directory.Build.props global.json src samples benchmarks | tar -x -C "$stage/candidate"
fi
if [[ $layout == paired ]]; then
  mkdir "$stage/baseline"
  if [[ $study == scratch || $study == constants ]]; then
    # The poller and all callers must agree on the buffer contract.
    git archive "$base" Directory.Build.props global.json src samples benchmarks/Rill.Benchmarks \
      benchmarks/peers | tar -x -C "$stage/baseline"
  elif [[ $study != paired ]]; then
    # Both hosts use the same protocol, compiler flags and common wire library.
    case $study in
      refresh|context) file=src/Rill/IProtocol.cs ;;
      turn|dequeue|readwait|prefix) file=src/Rill/Scheduler.cs ;;
      waitbatch) file=src/Rill/Poller.cs ;;
      input) file=src/Rill/Connections.cs ;;
      write) file=benchmarks/Rill.Benchmarks/MatchedProtocol.cs ;;
      *) exit 1 ;;
    esac
    git archive "$revision" Directory.Build.props global.json src samples benchmarks | tar -x -C "$stage/baseline"
    git show "$base:$file" > "$stage/baseline/$file"
  else
    git archive "$base" Directory.Build.props global.json src samples benchmarks | tar -x -C "$stage/baseline"
  fi
fi
for name in "${builds[@]}"; do
  src=$root
  if [[ $name == baseline || $version != working ]]; then src=$stage/$name; fi
  if [[ $src != "$root" ]]; then cp Directory.Build.props global.json "$src/"; fi
  dst=$stage/$name/artifacts/peers
  (cd "$src" && dotnet publish benchmarks/peers/RillAot -c Release -r "$rid" -m:1 \
    -p:CppCompilerAndLinker=gcc -p:UseSharedCompilation=false -p:OptimizationPreference=Speed \
    -p:DefineConstants="$symbols" \
    --artifacts-path "$stage/build-$name" -o "$dst/aot-speed")
  ln -s "$root"/artifacts/peers/{librill_wire.so,http.bin,redis.bin} "$dst/"
done

# Select explicitly allowed CPUs. Do not report a four-pair run with fewer.
cpus=${FOUR_CPUS:-$(python3 -c 'import os; print(",".join(map(str, sorted(os.sched_getaffinity(0))[:4])))')}
[[ $cpus =~ ^[0-9]+,[0-9]+,[0-9]+,[0-9]+$ ]] || { echo "Need four allowed logical CPUs" >&2; exit 1; }
workers=4
client=$cpus
export RILL_GC=server RILL_GC_REPORT=1 RILL_GROUP_SLOTS=0 RILL_AOT_FINISH_BATCH=1
export RILL_WS_IDLE_MS=3000 RILL_WS_ORDER=$ordering RILL_WS_COMPLETIONS=fifo RILL_SERVER_CPUS=$cpus
unset RILL_WS_WORKER_CPUS RILL_WS_SENDER_CPUS RILL_NET_CPUS
if [[ $layout == paired ]]; then
  export RILL_WS_WORKER_CPUS=$cpus RILL_NET_CPUS=$cpus RILL_WS_SENDER_CPUS=$cpus
elif [[ $layout == isolated ]]; then
  # Two disjoint CPU masks. The OS can schedule the two workers on either
  # server CPU. Each WebSocket sender has its own core on a non-SMT guest.
  IFS=, read -r a b c d <<< "$cpus"
  if [[ $(printf '%s\n' "$a" "$b" "$c" "$d" | sort -nu | wc -l) != 4 ]]; then exit 1; fi
  workers=2
  client=$a,$b
  export RILL_SERVER_CPUS=$c,$d RILL_WS_SENDER_CPUS=$client
fi
unset RILL_WS_READ_PROBES RILL_WS_REPLICA_CPUS RILL_WS_PACED_WARMUP RILL_WS_LANES
unset RILL_WS_TCPINFO RILL_WS_IDLE_PROBE RILL_WS_DRIVER
unset RILL_WS_CLIENT_WORK_NS RILL_WS_TIMER_SLACK_NS RILL_WS_GC RILL_POLL_TRIAL
unset RILL_WS_ISOLATED_CPU RILL_WS_VERIFIER_CPUS RILL_LEAF_US
{
  echo "baseline=$base candidate=$revision version=$version harness=$(git rev-parse HEAD) cpus=$cpus layout=$layout rounds=$rounds warm=$warm seconds=4 policy=SCHED_${policy^^}"
  echo "study=$study client=$client server=$RILL_SERVER_CPUS workers=$workers"
  echo "build=$build rid=$rid provider=$provider $(pkg-config --modversion "$provider")"
  if ((reserve)); then
    echo "sessions=4096 rate=315000 window=16 refill=16 slack_ns=1 added_ns=1000 tcp_info=1"
    sourceDir=$root
    if [[ $version != working ]]; then sourceDir=$stage/candidate; fi
    (cd "$sourceDir" && sha256sum src/Rill/{Scheduler,Server,Poller}.cs)
    sha256sum scripts/receive-lab.sh
    if [[ $study == prefix ]]; then (cd "$stage" && sha256sum baseline/src/Rill/Scheduler.cs); fi
  fi
  uname -srmo
  LC_ALL=C lscpu | grep -E '^(Architecture|Vendor ID|Model name|Thread\(s\) per core|Hypervisor vendor|Virtualization type):'
  lscpu -e=CPU,CORE,SOCKET,CACHE
  if [[ -r /sys/fs/cgroup/cpu.max ]]; then cat /sys/fs/cgroup/cpu.max; fi
  dotnet --version
  dotnet --list-runtimes | awk '/^Microsoft.NETCore.App / {print $1,$2}'
  rustc --version
  g++ -dumpfullversion
  sha256sum artifacts/peers/{librill_wire.so,http.bin,redis.bin,cpp-matched,rust/release/tokio-matched} \
    "$relative" benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.dll
  for name in "${builds[@]}"; do (cd "$stage" && sha256sum "$name/artifacts/peers/aot-speed/RillAot"); done
  if [[ $layout != paired ]]; then
    java -version 2>&1
    if [[ -n ${UV_SOURCE:-} ]]; then
      # Match the static build path in build-event-peers.sh. An unrelated
      # system libuv.pc may be missing or report a different version.
      awk '/^#define UV_VERSION_MAJOR / {major=$3}
           /^#define UV_VERSION_MINOR / {minor=$3}
           /^#define UV_VERSION_PATCH / {patch=$3}
           END {if(!major || minor=="" || patch=="") exit 1
                print "libuv static " major "." minor "." patch}' "$UV_SOURCE/include/uv/version.h"
      (cd "$UV_SOURCE" && sha256sum libuv.a)
    else
      pkg-config --modversion libuv
    fi
    sha256sum artifacts/peers/{uv-matched,libnetty_wire.so,netty/Matched*.class} \
      benchmarks/peers/Kestrel/bin/Release/net11.0/Rill.KestrelPeer.dll
  fi
} | tee "$out/manifest.txt"
if [[ $study == input ]]; then
  [[ $provider == nettle ]]
  # Run the identical old server and the same harness against itself first.
  # Keep both the private host and the regular artifacts tree intact.
  mkdir "$stage/control"
  ln -s "$root/benchmarks" "$stage/control/"
  ln -s "$stage/baseline/artifacts" "$stage/control/"
  FOUR_CPUS="$cpus" BLIND_OUTPUT="$out/blind" BLIND_ROOT="$stage/control" BLIND_REVISION="$base" \
    bash scripts/blind-baseline.sh --paired-built
  inputSource=$root
  if [[ $version != working ]]; then inputSource=$stage/candidate; fi
  bash scripts/compare-input.sh "$stage" "$out" "$rid" "${cpus%%,*}" "$inputSource"
fi
if [[ $study == constants ]]; then
  # Capture loop entry through the first stack reservations outside timed runs.
  for name in baseline candidate; do
    host=$stage/$name/artifacts/peers/aot-speed/RillAot
    for method in Loop AcceptLoop; do
      symbol=$(nm -S "$host.dbg" | awk -v m="$method" '$3=="t" && $4~/^Rill_Rill_Server_2(_Shard)?<RillAot_MatchedProtocol__RillAot_MatchedState>__/ && $4~("__"m"$") {print $1,$2}')
      read -r address size <<< "$symbol"
      [[ $address =~ ^[a-f0-9]+$ && $size =~ ^[a-f0-9]+$ ]]
      echo "$name $method $((16#$size)) bytes"
      objdump -d --no-show-raw-insn --start-address="0x$address" --stop-address="$((16#$address+320))" "$host" |
        awk '/^ *[0-9a-f]+:/ {sub(/^ +/,""); sub(/ *<.*/,""); gsub(/[[:space:]]+/," "); sub(/ $/,""); print}'
    done
  done > "$out/stack-code.txt"
fi
if [[ $study == waitbatch || $study == scratch ]]; then
  bash scripts/compare-poll-batches.sh "$stage" "$out" "$rid" "${cpus%%,*}" "$stage/candidate"
  node scripts/poll-batch-report.mjs "$out"
  cat "$out/wait.md"
fi
if [[ $study == context ]]; then
  bash scripts/compare-context.sh "$stage" "$out" "$rid" "${cpus%%,*}"
  node scripts/context-report.mjs "$out"
  cat "$out/context.md"
fi
if [[ $study == context || $study == isolated315 || $study == scratch || $study == isolated-overlap || $reserve == 1 ]]; then
  export RILL_WS_PACED_WARMUP=1
fi
for kind in pressure network resident; do
  echo "profile,$(dotnet "$app" "$kind" header)" | tee "$out/$kind.csv"
done
echo "profile,run,mode,finish,turns,polls,events,repeats" > "$out/lifetime.csv"

# The paired study balances all four positions and predecessors. The
# six-peer screen takes three alternating rows of a six-row rotation.
works=(saturated fixed http redis idle)
if ((reserve)); then
  works=(saturated fixed http loaded redis idle)
  head -1 "$out/pressure.csv" > "$out/loaded.csv"
  echo 'profile,run,mode,lane,updates,dispatched,verified,cpu_ns,dispatch_p99_us,p99_us,scheduled_p99_us,dispatch_misses,scheduled_misses,max_dispatch_us,max_scheduled_us,prior_slack_ns,slack_ns,extra_ns,work_ns' > "$out/lanes.csv"
  echo 'profile,run,mode,sockets,updates,sent_B,received_B,resent_B,requests,replies,segments_out,segments_in,retransmits,window_us,buffer_us' > "$out/tcp.csv"
fi
for ((r=1;r<=rounds;r++)); do
  for ((w=0;w<${#works[@]};w++)); do
    mode=${works[(r+w-1)%${#works[@]}]}
    for pos in "${order[@]}"; do
      name=${profiles[((r-1)*stride+pos)%${#profiles[@]}]}
      engine=match-$name
      dir=$root
      unset RILL_WS_LANES RILL_WS_TIMER_SLACK_NS RILL_WS_CLIENT_WORK_NS RILL_WS_TCPINFO
      if [[ $name == baseline || $name == candidate ]]; then
        engine=match-aot-speed-wheel
        dir=$stage/$name
      fi
      case $mode in
        saturated|fixed|loaded)
          if ((reserve)); then export RILL_WS_TCPINFO=1; fi
          rate=0
          if [[ $mode == fixed ]]; then rate=300000; fi
          file=pressure
          args=(pressure "$engine" 4096 4 "$warm" "$r" "$workers" "$workers" 16 1 buffer "$rate")
          if [[ ($study == context || $study == isolated315) && $mode == fixed ]]; then
            args=(pressure "$engine" 4096 4 "$warm" "$r" "$workers" "$workers" 16 16 buffer 315000 pooled-batch)
          elif [[ $mode == loaded || ( ($study == scratch || $study == isolated-overlap || $reserve == 1) && $mode == fixed ) ]]; then
            if [[ $mode == loaded ]]; then
              file=loaded
              export RILL_WS_CLIENT_WORK_NS=1000
            fi
            export RILL_WS_LANES=1 RILL_WS_TIMER_SLACK_NS=1
            window=16
            if [[ $study == isolated-overlap ]]; then window=24; fi
            args=(pressure "$engine" 4096 4 "$warm" "$r" "$workers" "$workers" "$window" 16 buffer 315000 pooled-sleep)
          fi ;;
        http|redis)
          file=network
          args=(network "$engine" "$mode" "$workers" 4 "$warm" "$r") ;;
        idle)
          file=resident
          args=(runtime "$engine" resident-timed "$workers" 1 1 "$r") ;;
      esac
      echo "Trial $r $mode $name"
      log=$out/$r-$mode-$name.log
      if ! (cd "$dir" && chrt --"$policy" 0 taskset -c "$client" dotnet "$app" "${args[@]}" 2>"$log") \
          | sed "s/^/$name,/" | tee -a "$out/$file.csv"; then
        cat "$log" >&2
        exit 1
      fi
      if [[ $engine == match-kestrel ]]; then grep -q '^kestrel GC=server ' "$log"; fi
      if [[ ${RILL_WS_PACED_WARMUP:-0} == 1 && ($mode == fixed || $mode == loaded) ]]; then grep -qx 'PRIMED,39375' "$log"; fi
      if [[ ${RILL_WS_TCPINFO:-0} == 1 ]]; then
        [[ $(grep -c '^TCPINFO,' "$log") == 1 ]]
        sed -n "s/^TCPINFO,/$name,$r,$mode,/p" "$log" >> "$out/tcp.csv"
      fi
      if [[ ${RILL_WS_LANES:-0} == 1 ]]; then
        [[ $(grep -c '^SLACK,.*,1$' "$log") == "$workers" ]]
        [[ $(grep -c '^LANE,' "$log") == "$workers" ]]
        if ((reserve)); then
          awk -F, -v id="$name,$r,$mode" '
            /^SLACK,/{prior[$2]=$3; slack[$2]=$4}
            /^WORK,/{cost[$2]=$4; work[$2]=$5; count[$2]=$3}
            /^LANE,/{
              if ($2 in count && count[$2]!=$3) exit 1
              print id "," substr($0,6) "," prior[$2] "," slack[$2] "," cost[$2]+0 "," work[$2]+0
            }' "$log" >> "$out/lanes.csv"
        fi
      fi
      if [[ $engine == match-aot-speed-wheel ]]; then
        grep -q '^RillAot GC=server ' "$log"
        if [[ $build == optimized ]]; then
          grep -q '^RillAot finish=True timers=HierarchicalWheel$' "$log"
          if grep -q '^READY,' "$log"; then exit 1; fi
          continue
        fi
        grep -q '^READY,1,' "$log"
        sed -n "s/^READY,/$name,$r,$mode,/p" "$log" | tee -a "$out/lifetime.csv"
      fi
    done
  done
done

# Run the separate instrumented JIT control only after the AOT measurements.
if [[ $study == input ]]; then (cd "$stage/control" && sha256sum --check --status "$out/blind/binaries.sha256"); fi
DOTNET_gcServer=1 RILL_API=inline-timed RILL_ALLOCATION_PROBES=1 dotnet "$app" allocations 1 \
  2> "$out/intervals.txt" | tee "$out/allocations.csv"
cat "$out/intervals.txt"
node scripts/receive-report.mjs "$out"
cat "$out/summary.md"
