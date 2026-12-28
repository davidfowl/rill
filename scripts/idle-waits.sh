#!/usr/bin/env bash
# Linux x64/arm64. Run after a Release build of Rill.Benchmarks with Nettle installed.
set -euo pipefail
cd "$(dirname "$0")/.."
app=$PWD/benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
base=f37aa6585a303a88cdb35d704c1912372b114eff
candidate=${IDLE_VERSION:-$(git rev-parse HEAD)}
[[ $candidate =~ ^[0-9a-f]{40}$ ]]
mkdir -p artifacts
out=$(mktemp -d "$PWD/artifacts/idle-waits.XXXXXXXX")
echo "Data in $out"
stage=$out/build
rid=linux-x64
if [[ $(uname -m) == aarch64 ]]; then rid=linux-arm64; fi
MATCH_HANDSHAKE=nettle bash scripts/build-wire.sh "$stage"
for name in before after; do
  revision=$base
  if [[ $name == after ]]; then revision=$candidate; fi
  tree=$stage/$name
  mkdir "$tree"
  git archive "$revision" Directory.Build.props global.json src samples benchmarks/peers/RillAot benchmarks/Rill.Benchmarks | tar -x -C "$tree"
  peers=$tree/artifacts/peers
  (cd "$tree" && dotnet publish benchmarks/peers/RillAot -c Release -r "$rid" -m:1 \
    -p:CppCompilerAndLinker=gcc -p:UseSharedCompilation=false -p:OptimizationPreference=Speed \
    -p:DefineConstants=RILL_REUSE_OUTPUT --artifacts-path "$tree/build" -o "$peers/aot-speed")
  ln "$stage/librill_wire.so" "$peers/librill_wire.so"
done
export RILL_GC=server RILL_GC_REPORT=1 RILL_AOT_FINISH_BATCH=1 RILL_WS_IDLE_PROBE=1
unset RILL_WS_WORKER_CPUS RILL_NET_CPUS RILL_SERVER_CPUS DOTNET_PROCESSOR_COUNT
{
  echo "before=$base after=$candidate harness=$(git rev-parse HEAD) CLK_TCK=$(getconf CLK_TCK)"
  uname -srmo
  strace --version | head -1
  dotnet --version
  sha256sum benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll
  (cd "$stage" && sha256sum librill_wire.so {before,after}/artifacts/peers/aot-speed/RillAot)
} | tee "$out/manifest.txt"
echo 'version,run,mode,rss_KiB,timed_out,ready,detached,elapsed_ms,cpu_ticks,voluntary,involuntary' | tee "$out/idle.csv"
sample() {
  # Field names in /proc/PID/stat may contain spaces inside parentheses.
  local stat
  stat=$(<"/proc/$1/stat")
  read -ra fields <<< "${stat##*) }"
  local switches
  switches=$(awk '/^voluntary_ctxt_switches:/{v+=$2} /^nonvoluntary_ctxt_switches:/{i+=$2} END{print v,i}' /proc/"$1"/task/*/status)
  echo "$(date +%s%3N) $((fields[11]+fields[12])) $switches"
}
for run in 1 2 3; do
  for mode in trace passive; do
    order=(before after)
    if [[ $mode == trace && $run == 2 || $mode == passive && $run != 2 ]]; then order=(after before); fi
    for name in "${order[@]}"; do
      tag=$out/$run-$mode-$name
      (cd "$stage/$name" && exec dotnet "$app" runtime match-aot-speed-wheel resident-timed 4 1 1 "$run") \
        > "$tag.row" 2> "$tag.log" &
      parent=$!
      for _ in {1..400}; do
        if grep -q '^IDLE ' "$tag.log"; then break; fi
        if ! kill -0 "$parent" 2>/dev/null; then cat "$tag.log"; wait "$parent"; exit 1; fi
        sleep .05
      done
      pid=$(awk '/^IDLE /{print $2;exit}' "$tag.log")
      [[ $pid =~ ^[0-9]+$ && $(ps -o ppid= -p "$pid" | tr -d ' ') == "$parent" ]]
      if [[ $mode == trace ]]; then
        status=0
        timeout -s INT 3.25s strace -ff -qq -s 0 -p "$pid" -e trace=epoll_wait,epoll_pwait2 -o "$tag.trace" || status=$?
        [[ $status == 124 ]]
        row=$(awk '/^epoll_/ {if (/detached/) d++; else if (/ = 0$/) t++; else if (/ = [1-9][0-9]*$/) r++; else exit 1}
          END{if(t==0) exit 1; printf "%d,%d,%d,,,,",t,r,d}' "$tag".trace.*)
      else
        read -r start cpu vol invol < <(sample "$pid")
        sleep 3.25
        read -r stop total voluntary forced < <(sample "$pid")
        row=",,,$((stop-start)),$((total-cpu)),$((voluntary-vol)),$((forced-invol))"
      fi
      wait "$parent"
      grep -q '^RillAot GC=server ' "$tag.log"
      grep -qx 'RillAot finish=True timers=HierarchicalWheel' "$tag.log"
      rss=$(awk -F, '$4==4096 && $5==300000 {print $7}' "$tag.row")
      [[ $rss =~ ^[1-9][0-9]*$ ]]
      echo "$name,$run,$mode,$rss,$row" | tee -a "$out/idle.csv"
    done
  done
done
