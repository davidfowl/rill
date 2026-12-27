#!/usr/bin/env bash
# Build the current tree first. An optional 0.2 source directory adds a fourth variant.
set -euo pipefail
cd "$(dirname "$0")/.."
out=${RESULTS:-artifacts/comparison}
rounds=${ROUNDS:-8}
seconds=${SECONDS_PER_RUN:-2}
ws_seconds=${WS_SECONDS:-4}
if [[ -e "$out/trials.csv" ]]; then
  out=$(mktemp -d "$out/run.XXXXXXXX")
fi
mkdir -p "$out"
echo "Writing results under $out" >&2
if ((rounds < 1 || seconds < 1 || ws_seconds < 1 || (${SOAK_SECONDS:-0} != 0 && ${SOAK_SECONDS:-0} < 60))); then
  echo "Use positive rounds and durations, and at least 60 s for optional soak tests" >&2
  exit 1
fi
app=benchmarks/Rill.Benchmarks/bin/Release/net10.0/Rill.Benchmarks.dll
unset RILL_EPOLL RILL_RING RILL_API
variants=(session protocol timed)
if [[ -n ${1:-} ]]; then
  previous=$1/lab/bin/Release/net10.0/Rill.Lab.dll
  [[ -f "$previous" ]] || { echo "Build the 0.2 baseline first" >&2; exit 1; }
  variants=(baseline "${variants[@]}")
fi

run_variant() {
  local name=$1
  shift
  if [[ $name == baseline ]]; then
    dotnet "$previous" "$@"
  else
    RILL_API=$name dotnet "$app" "$@"
  fi
}

for variant in "${variants[@]}"; do
  echo "Memory sweep for $variant" >&2
  run_variant "$variant" memory > "$out/$variant-memory.csv"
done
file=$out/trials.csv
first=true
for ((round=1;round<=rounds;round++)); do
  for work in http redis ws; do
    for ((i=0;i<${#variants[@]};i++)); do
      variant=${variants[(i+round-1)%${#variants[@]}]}
      echo "$round/$rounds $work $variant" >&2
      row=$(run_variant "$variant" bench 1 "$seconds" "$ws_seconds" 2 "$work" Balanced)
      if [[ $first == true ]]; then
        echo "variant,${row%%$'\n'*}" > "$file"
        first=false
      fi
      echo "$variant,$round,${row#*$'\n'1,}" >> "$file"
    done
  done
done
if [[ ${SOAK_SECONDS:-0} -gt 0 ]]; then
  for variant in "${variants[@]}"; do
    echo "Stateful run for $variant" >&2
    run_variant "$variant" bench 1 1 "$SOAK_SECONDS" 2 ws Balanced \
        > "$out/$variant-soak.csv" 2> "$out/$variant-checkpoints.csv"
  done
fi
dotnet "$app" heartbeats > "$out/heartbeats.csv"
node scripts/summarize.mjs "$out"
