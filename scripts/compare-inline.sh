#!/usr/bin/env bash
# Rotate the order within each workload. Optionally include the unmodified 0.3 object server.
set -euo pipefail
cd "$(dirname "$0")/.."
out=${RESULTS:-artifacts/inline}
if [[ -e "$out/network.csv" ]]; then out=$(mktemp -d "$out/run.XXXXXXXX"); fi
mkdir -p "$out"
export RILL_GC=${RILL_GC:-server}
echo "$RILL_GC" > "$out/gc.txt"
echo "Output directory $out" >&2
app=benchmarks/Rill.Benchmarks/bin/Release/net10.0/Rill.Benchmarks.dll
unset RILL_API RILL_RING RILL_EPOLL
variants=(session protocol inline timed inline-timed)
if [[ -n ${1:-} ]]; then
  previous="$1/$app"
  [[ -f "$previous" ]] || { echo "Build the reference tree first" >&2; exit 1; }
  variants=(original "${variants[@]}")
fi
rounds=${ROUNDS:-4}
seconds=${SECONDS_PER_RUN:-2}
ws=${WS_SECONDS:-3}
soak=${SOAK_SECONDS:-0}
if ((rounds < 1 || seconds < 1 || ws < 1 || (soak != 0 && soak < 60))); then exit 1; fi
run_variant() {
  local mode=$1
  shift
  if [[ $mode == original ]]; then
    RILL_API=protocol dotnet "$previous" "$@"
  else
    RILL_API=$mode dotnet "$app" "$@"
  fi
}
for mode in "${variants[@]}"; do
  echo "Memory $mode" >&2
  run_variant "$mode" memory > "$out/$mode-memory.csv"
done
file=$out/network.csv
for ((round=1;round<=rounds;round++)); do
  for work in http redis ws; do
    cases=("${variants[@]}" single four rearm steal)
    if [[ $work == redis ]]; then cases+=(direct); fi
    stride=3
    if (( ${#cases[@]} % 3 == 0 )); then stride=2; fi
    for ((i=0;i<${#cases[@]};i++)); do
      name=${cases[(i+(round-1)*stride)%${#cases[@]}]}
      mode=$name
      workers=2
      policy=Balanced
      case "$name" in
        single) mode=inline; workers=1;;
        four) mode=inline; workers=4;;
        rearm) mode=inline; policy=Rearm;;
        steal) mode=inline; policy=Steal;;
      esac
      echo "$round/$rounds $work $name" >&2
      row=$(run_variant "$mode" bench 1 "$seconds" "$ws" "$workers" "$work" "$policy")
      if [[ ! -f $file ]]; then echo "variant,${row%%$'\n'*}" > "$file"; fi
      echo "$name,$round,${row#*$'\n'1,}" >> "$file"
    done
  done
done
dotnet "$app" dispatch > "$out/dispatch.csv"
dotnet "$app" heartbeats > "$out/heartbeats.csv"
if [[ ${RUN_QUANTUM:-0} == 1 ]]; then dotnet "$app" quantum > "$out/quantum.csv"; fi
if ((soak > 0)); then
  run_variant inline-timed bench 1 1 "$soak" 2 ws Balanced \
    > "$out/inline-timed-soak.csv" 2> "$out/inline-timed-checkpoints.csv"
fi
node scripts/summarize.mjs "$out"
