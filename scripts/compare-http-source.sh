#!/usr/bin/env bash
# Run after scripts/build-matched.sh. Keep ordinary writes and the complete
# HTTP response unchanged. The start offset includes the response header.
set -euo pipefail
cd "$(dirname "$0")/.."
app=benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
out=artifacts/source
if [[ -e $out ]]; then out=$(mktemp -d artifacts/source.XXXXXXXX); fi
mkdir -p "$out"
out=$(realpath "$out")
echo "Data in $out"
stage=$(mktemp -d "$PWD/artifacts/offset.XXXXXXXX")
dir=$stage/artifacts/peers
mkdir -p "$dir"
dotnet publish benchmarks/peers/RillAot -c Release -r linux-x64 -m:1 \
  -p:CppCompilerAndLinker=gcc -p:UseSharedCompilation=false -p:OptimizationPreference=Speed \
  -p:DefineConstants=RILL_SLOT_STUDY%3BRILL_REUSE_OUTPUT%3BRILL_HTTP_LAYOUT \
  --artifacts-path "$stage/temp" -o "$dir/aot-speed"
ln -s "$PWD"/artifacts/peers/{librill_wire.so,http.bin,redis.bin} "$dir/"
export RILL_NET_CPUS=${FOUR_CPUS:-$(python3 -c 'import os; print(",".join(map(str, sorted(os.sched_getaffinity(0))[:4])))')}
export RILL_GC=server RILL_GC_REPORT=1 RILL_GROUP_SLOTS=0 RILL_AOT_FINISH_BATCH=1
export RILL_SERVER_CPUS=$RILL_NET_CPUS
unset RILL_WS_WORKER_CPUS RILL_WS_REPLICA_CPUS RILL_WS_SENDER_CPUS RILL_HTTP_OFFSET
{
  echo "revision=$(git rev-parse HEAD) cpus=$RILL_SERVER_CPUS rounds=3 warm=2 seconds=4 policy=SCHED_BATCH"
  uname -srmo
  lscpu -e=CPU,CORE,SOCKET,CACHE
  getconf PAGESIZE
  dotnet --version
  rustc --version
  g++ -dumpfullversion
  sha256sum artifacts/peers/{librill_wire.so,http.bin,cpp-matched,rust/release/tokio-matched} "$app"
  (cd "$dir" && sha256sum aot-speed/RillAot)
} | tee "$out/manifest.txt"
echo "placement,offset,$(dotnet "$app" network header)" | tee "$out/network.csv"
app=$PWD/$app
cases=(original 0 8 16 tokio 32 64 128 cpp 512 2048 4080)
for run in 1 2 3; do
  for ((i=0;i<12;i++)); do
    placement=${cases[((run-1)*4+i*5)%12]}
    engine=match-aot-speed-wheel
    cwd=$stage
    unset RILL_HTTP_OFFSET
    case $placement in
      original) ;;
      tokio|cpp) engine=match-$placement; cwd=$PWD ;;
      *) export RILL_HTTP_OFFSET=$placement ;;
    esac
    echo "Trial $run $placement"
    log=$out/$run-$placement.log
    if ! (cd "$cwd" && chrt --batch 0 taskset -c "$RILL_SERVER_CPUS" dotnet "$app" network \
        "$engine" http 4 4 2 "$run" 2>"$log") > "$out/row"; then cat "$log" >&2; exit 1; fi
    offset=
    if [[ $engine == match-aot-speed-wheel ]]; then
      grep -q '^READY,1,' "$log" || { cat "$log" >&2; exit 1; }
      grep -q '^RillAot GC=server ' "$log"
      offset=$(sed -n 's/^OFFSET,//p' "$log")
      [[ $offset =~ ^[0-9]+$ && ( $placement == original || $placement == "$offset" ) ]]
    fi
    sed "s/^/$placement,$offset,/" "$out/row" | tee -a "$out/network.csv"
  done
done
node scripts/http-source-report.mjs "$out"
