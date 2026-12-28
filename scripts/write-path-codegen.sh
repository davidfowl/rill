#!/usr/bin/env bash
# Use the two uninstrumented builds from compare-worker-stages.sh array.
# Keep the sample driver, write helpers and manager test. Omit unrelated
# methods and normalize absolute addresses in the instruction stream.
set -euo pipefail
cd "$(dirname "$0")/.."
input=${1:-artifacts/worker-stages}
out=${2:-$input/codegen}
mkdir -p "$out"
for profile in stock array; do
  app="$input/$profile/build/bin/Rill.Benchmarks/release/Rill.Benchmarks.dll"
  for mode in tiered full; do
    if [[ $mode == tiered ]]; then
      tiering=1
      methods='Rill.Samples.ProtocolDriver:Apply Rill.PendingWrite:Set Rill.ConnectionContext:TryWrite *:TryGetMemoryManager *:TryGetArray'
    else
      tiering=0
      methods='Rill.Samples.*Protocol:OnRead Rill.Samples.ProtocolDriver:Apply Rill.PendingWrite:Set Rill.ConnectionContext:TryWrite *:Service'
    fi
    file=$out/$profile-$mode
    raw=$(mktemp "$(realpath "$input")/jit.XXXXXXXX")
    DOTNET_gcServer=1 DOTNET_TieredCompilation=$tiering DOTNET_JitDisasm="$methods" DOTNET_JitStdOutFile="$raw" \
      RILL_API=inline-timed dotnet "$app" allocations 1 > "$file.csv" 2>"$file.log" || { cat "$file.log"; exit 1; }
    awk '/^; Assembly listing for method / {
      keep=($0 ~ /Rill.Samples.ProtocolDriver:Apply|Rill.PendingWrite:Set|Rill.ConnectionContext:TryWrite|MemoryMarshal:TryGetMemoryManager/)
    }
    keep {sub(/[[:space:]]+$/, "");print}
    /^; Total bytes of code / {keep=0}' "$raw" |
      sed -E 's/0x[0-9A-Fa-f]{8,}/0xADDR/g' > "$file.asm"
    grep -q 'Rill.Samples.ProtocolDriver:Apply' "$file.asm"
  done
done
