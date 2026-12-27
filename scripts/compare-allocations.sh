#!/usr/bin/env bash
# Linux Native AOT. Match the optimized reply policy and timer settings.
set -euo pipefail
cd "$(dirname "$0")/.."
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
  for protocol in sample matched; do
    "$exe" "$protocol" "$r" | sed "s/^/$protocol,/" | tee -a "$out/allocations.csv"
  done
done
# Keep nonzero readings and fail only after collecting every valid interval.
awk -F, 'NR==1 {next} NF!=13 || $10!=0 || $11!=0 || $12<4096 || $13<4096 {bad=1} END {exit (NR!=19 || bad)}' "$out/allocations.csv"
