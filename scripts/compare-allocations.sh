#!/usr/bin/env bash
# Linux Native AOT. Match the optimized reply policy and timer settings.
set -euo pipefail
cd "$(dirname "$0")/.."
case ${1:-standard} in
  standard) protocols=(sample matched) ;;
  workloads|sample-workloads)
    # In this probe both ends of the 4,096 connections live in one process.
    if [[ $(ulimit -n) != unlimited ]] && (( $(ulimit -n) < 8400 )); then
      echo 'Workload counts need at least 8,400 available descriptors' >&2
      exit 1
    fi
    protocols=("$1") ;;
  *) echo "Expected standard, workloads or sample-workloads" >&2; exit 1 ;;
esac
out=artifacts/worker-allocations
if [[ -e $out ]]; then out=$(mktemp -d artifacts/worker-allocations.XXXXXXXX); fi
mkdir -p "$out"
echo "Data in $out"
case $(uname -m) in
  x86_64) rid=linux-x64 ;;
  aarch64) rid=linux-arm64 ;;
  *) exit 1 ;;
esac
app=benchmarks/Rill.Benchmarks
bash scripts/build-wire.sh
dotnet run --project "$app" -c Release -- fixtures artifacts/peers
dotnet publish "$app" -c Release -r "$rid" -m:1 -p:PublishAot=true -p:AllocationProbe=true \
  -p:CppCompilerAndLinker=gcc -p:UseSharedCompilation=false -p:OptimizationPreference=Speed \
  --artifacts-path "$PWD/$out/build" -o "$out/aot"
exe=$out/aot/Rill.Benchmarks
export RILL_API=inline-timed RILL_IDLE_MS=3000 LD_LIBRARY_PATH=$PWD/artifacts/peers
{
  echo "revision=$(git rev-parse HEAD) compiler=NativeAOT gc=server rounds=3 handshake=${MATCH_HANDSHAKE:-openssl}"
  uname -srmo
  LC_ALL=C lscpu | grep -E '^(Architecture|Vendor ID|Model name|Thread\(s\) per core|Hypervisor vendor|Virtualization type):'
  dotnet --version
  sha256sum artifacts/peers/{librill_wire.so,http.bin,redis.bin} "$exe"
} | tee "$out/manifest.txt"
echo "protocol,$("$exe" header)" | tee "$out/allocations.csv"
for r in 1 2 3; do
  for protocol in "${protocols[@]}"; do
    "$exe" "$protocol" "$r" | sed "s/^/$protocol,/" | tee -a "$out/allocations.csv"
  done
done
# Keep nonzero readings and fail only after collecting every valid interval.
awk -F, -v n="$((1+9*${#protocols[@]}))" 'NR==1 {next} NF!=13 || $10!=0 || $11!=0 || $12<4096 || $13<4096 {bad=1} END {exit (NR!=n || bad)}' "$out/allocations.csv"
