#!/usr/bin/env bash
# Inspect the same fully optimized JIT timer methods as the reset study.
# This is an independent diagnostic run. Ignore its elapsed timings.
set -euo pipefail
cd "$(dirname "$0")/.."
input=${1:-artifacts/timer-gate}
grep -qx 'study=gate' "$input/manifest.txt"
out=${2:-$input/codegen}
mkdir -p "$out"
for profile in stock explicit; do
  app="$input/$profile/build/bin/Rill.Benchmarks/release/Rill.Benchmarks.dll"
  raw=$(mktemp "$(realpath "$input")/timers.XXXXXXXX")
  DOTNET_gcServer=1 DOTNET_TieredCompilation=0 \
    DOTNET_JitDisasm='Rill.Timers:ScheduleLocked Rill.Timers:CancelBound Rill.Timers:TakeDue' \
    DOTNET_JitStdOutFile="$raw" dotnet "$app" deadlines heap 4096 4 1 >/dev/null
  file=$out/$profile.asm
  sed -E 's/[[:space:]]+$//; s/0x[0-9A-Fa-f]{8,}/0xADDR/g' "$raw" |
    awk '/^; Assembly listing/ {body=1} body {print} /^; Total bytes of code/ {body=0}' > "$file"
  grep '^; Assembly listing' "$file"
done
