#!/usr/bin/env bash
# Standalone relative-timer CPU cost. No sockets or kernel polling.
set -euo pipefail
cd "$(dirname "$0")/.."
out=artifacts/refresh-cost
if [[ -e $out ]]; then out=$(mktemp -d artifacts/refresh-cost.XXXXXXXX); fi
mkdir -p "$out"
echo "Data in $out"
case $(uname -m) in
  x86_64) rid=linux-x64 ;;
  aarch64) rid=linux-arm64 ;;
  *) exit 1 ;;
esac
baseline=7df80dabf65ad2e0a3a84b9e9b7fb16cf845e892
revision=$(git rev-parse HEAD)
app=benchmarks/Rill.Benchmarks
cpu=$(python3 -c 'import os; print(min(os.sched_getaffinity(0)))')
stage=$(mktemp -d "$PWD/artifacts/refresh-build.XXXXXXXX")
for version in before after; do
  dir=$stage/$version
  mkdir "$dir"
  git archive "$revision" Directory.Build.props global.json src samples \
    "$app/Rill.Benchmarks.csproj" "$app/BenchmarkTimers.cs" | tar -x -C "$dir"
  # Limit the comparison to the one file under study. Both trees use
  # exactly the same benchmark entry point and compiler options.
  if [[ $version == before ]]; then
    git show "$baseline:src/Rill/IProtocol.cs" > "$dir/src/Rill/IProtocol.cs"
  fi
  git show "$revision:benchmarks/peers/TimerRefresh.cs" > "$dir/$app/Program.cs"
  (cd "$dir"
    dotnet build "$app" -c Release -m:1 -p:UseSharedCompilation=false -o jit
    dotnet publish "$app" -c Release -r "$rid" -m:1 -p:PublishAot=true \
      -p:CppCompilerAndLinker=gcc -p:UseSharedCompilation=false -p:OptimizationPreference=Speed \
      --artifacts-path "$dir/publish" -o aot)
done
{
  echo "revision=$revision baseline=$baseline cpu=$cpu rounds=10 delay_ms=3000 warm=32 tiering=off"
  uname -srmo
  LC_ALL=C lscpu | grep -E '^(Architecture|Vendor ID|Model name|Thread\(s\) per core|Hypervisor vendor|Virtualization type):'
  lscpu -e=CPU,CORE,SOCKET,CACHE
  dotnet --version
  (cd "$stage" && sha256sum {before,after}/{src/Rill/IProtocol.cs,jit/Rill.dll,jit/Rill.Benchmarks.dll,aot/Rill.Benchmarks})
} | tee "$out/manifest.txt"
export DOTNET_TieredCompilation=0
versions=(before after)
echo 'mode,version,run,frequency,sessions,rounds,delay_ticks,elapsed_ticks,ns_per_reset,allocated_B' | tee "$out/refresh.csv"
for mode in jit aot; do
  for ((r=1;r<=10;r++)); do
    for ((i=0;i<2;i++)); do
      version=${versions[(i+r-1)%2]}
      dir=$stage/$version
      if [[ $mode == jit ]]; then command=(dotnet "$dir/jit/Rill.Benchmarks.dll")
      else command=("$dir/aot/Rill.Benchmarks"); fi
      taskset -c "$cpu" "${command[@]}" 3000 | sed "s/^/$mode,$version,$r,/" | tee -a "$out/refresh.csv"
    done
  done
done
node scripts/refresh-report.mjs "$out"
cat "$out/summary.md"
