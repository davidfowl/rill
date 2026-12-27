#!/usr/bin/env bash
# One binary per compilation mode, two paths, identical storage and checks.
set -euo pipefail
cd "$(dirname "$0")/.."
out=artifacts/write-range
if [[ -e $out ]]; then out=$(mktemp -d artifacts/write-range.XXXXXXXX); fi
mkdir -p "$out"
echo "Data in $out"
case $(uname -m) in
  x86_64) rid=linux-x64 ;;
  aarch64) rid=linux-arm64 ;;
  *) exit 1 ;;
esac
app=benchmarks/Rill.Benchmarks
cpu=$(python3 -c 'import os; print(min(os.sched_getaffinity(0)))')
stage=$(mktemp -d "$PWD/artifacts/write-build.XXXXXXXX")
revision=$(git rev-parse HEAD)
git archive "$revision" Directory.Build.props global.json src samples \
  "$app/Rill.Benchmarks.csproj" "$app/BenchmarkTimers.cs" | tar -x -C "$stage"
git show "$revision:benchmarks/peers/WriteRange.cs" > "$stage/$app/Program.cs"
(cd "$stage"
  dotnet build "$app" -c Release -m:1 -p:UseSharedCompilation=false -o jit
  dotnet publish "$app" -c Release -r "$rid" -m:1 -p:PublishAot=true \
    -p:CppCompilerAndLinker=gcc -p:UseSharedCompilation=false -p:OptimizationPreference=Speed \
    --artifacts-path "$stage/publish" -o aot)
{
  echo "revision=$revision cpu=$cpu trials=10 warm=32 tiering=off"
  uname -srmo
  LC_ALL=C lscpu | grep -E '^(Architecture|Vendor ID|Model name|Thread\(s\) per core|Hypervisor vendor|Virtualization type):'
  dotnet --version
  (cd "$stage" && sha256sum src/Rill/{IProtocol,SharedPayload}.cs "$app/Program.cs" jit/{Rill,Rill.Benchmarks}.dll aot/Rill.Benchmarks)
} | tee "$out/manifest.txt"
export DOTNET_TieredCompilation=0
paths=(memory array)
echo 'mode,path,trial,frequency,sessions,rounds,length,elapsed_ticks,ns_per_write,allocated_B,checksum' | tee "$out/write.csv"
for mode in jit aot; do
  if [[ $mode == jit ]]; then command=(dotnet "$stage/jit/Rill.Benchmarks.dll")
  else command=("$stage/aot/Rill.Benchmarks"); fi
  for ((r=1;r<=10;r++)); do
    for size in 18 1136; do
      for i in 0 1; do
        path=${paths[(r-1+i)%2]}
        taskset -c "$cpu" "${command[@]}" "$path" "$size" |
          sed "s/^/$mode,$path,$r,/" | tee -a "$out/write.csv"
      done
    done
  done
done
node scripts/write-report.mjs "$out"
cat "$out/summary.md"
