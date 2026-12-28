#!/usr/bin/env bash
# Run the same allocation checks with and without checkpoints. Build isolated
# source copies so the diagnostic counters never enter the shipped assembly.
set -euo pipefail
cd "$(dirname "$0")/.."
mkdir -p artifacts
study=${1:-lock}
case $study in
  lock|gate) profiles=(stock meter explicit explicit-meter); rounds=8 ;;
  array) profiles=(stock meter array array-meter); rounds=16 ;;
  *) echo "Expected lock, array or gate" >&2; exit 2 ;;
esac
out=$PWD/artifacts/worker-stages
if [[ $study == gate ]]; then out=$PWD/artifacts/timer-gate; fi
if [[ -e $out ]]; then out=$(mktemp -d "$out.XXXXXXXX"); fi
mkdir -p "$out"
echo "Data in $out"
probe=$PWD/benchmarks/peers/WorkerAllocations
app() { echo "$out/$1/build/bin/Rill.Benchmarks/release/Rill.Benchmarks.dll"; }
for profile in "${profiles[@]}"; do
  dir=$out/$profile
  mkdir "$dir"
  git archive HEAD Directory.Build.props global.json src samples benchmarks/Rill.Benchmarks | tar -x -C "$dir"
  (
    cd "$dir"
    # The original lock study predates sample array writes. The gate study
    # compares the same two locks with the current sample paths on both sides.
    if [[ $study != gate && $profile != array* ]]; then git apply --reverse --no-index "$probe/array.patch"; fi
    if [[ $profile == *meter ]]; then
      git apply --no-index "$probe/stages.patch"
      cp "$probe/WorkerMeter.cs" src/Rill/
      cp "$probe/TimerHandoff.cs" benchmarks/Rill.Benchmarks/
    fi
    if git apply --no-index --check --reverse "$probe/explicit.patch" 2>/dev/null; then
      if [[ $profile != explicit* ]]; then git apply --no-index --reverse "$probe/explicit.patch"; fi
    else
      git apply --no-index --check "$probe/explicit.patch"
      if [[ $profile == explicit* ]]; then git apply --no-index "$probe/explicit.patch"; fi
    fi
    dotnet build benchmarks/Rill.Benchmarks -c Release -m:1 -p:UseSharedCompilation=false --artifacts-path "$dir/build"
  )
done
{
  echo "revision=$(git rev-parse HEAD) gc=server clients=8 workers=2 rounds=$rounds"
  echo "study=${1:-lock}"
  uname -srmo
  LC_ALL=C lscpu | grep -E '^(Architecture|Model name|Thread\(s\) per core):'
  dotnet --version
  dotnet --list-runtimes | awk '/^Microsoft.NETCore.App / {print $1,$2}'
  (cd "$out" && sha256sum */build/bin/Rill.Benchmarks/release/{Rill.Benchmarks,Rill}.dll)
} > "$out/manifest.txt"
export DOTNET_gcServer=1 RILL_API=inline-timed RILL_ALLOCATION_PROBES=1
echo 'profile,reuse,hold_spins,total_B,enter_B,count' > "$out/handoff.csv"
for profile in "${profiles[1]}" "${profiles[3]}"; do
  DOTNET_TieredCompilation=0 timeout 90s dotnet "$(app "$profile")" timer-handoff 2>"$out/setup-$profile.txt" |
    sed -e '1d' -e "s/^/$profile,/" >> "$out/handoff.csv"
  sed "s/^/$profile,/" "$out/setup-$profile.txt" >> "$out/manifest.txt"
done
echo "profile,$(dotnet "$(app stock)" allocations header)" > "$out/allocations.csv"
echo 'profile,run,work,interval,rounds,worker0_B,worker1_B,gen0,gen1,gen2' > "$out/intervals.csv"
echo 'profile,work,run,index,rounds,worker,bytes,poll,buffer,receive,send,protocol,timer,schedule_gate,due_gate,other,manager,table_length' > "$out/regions.csv"
for ((run=1;run<=rounds;run++)); do
  for k in 0 1 3 2; do
    profile=${profiles[(run-1+k)%4]}
    echo "run=$run profile=$profile"
    log=$out/$profile/$run.log
    dotnet "$(app "$profile")" allocations "$run" 2>"$log" |
      sed "s/^/$profile,/" | tee -a "$out/allocations.csv" || { cat "$log"; exit 1; }
    awk -v p="$profile" -v r="$run" '
      /^Allocation diagnostics for / {work=$4}
      /^(original|[0-8]),/ {print p "," r "," work "," $0}
    ' "$log" >> "$out/intervals.csv"
    sed -n "s/^REGIONS,/$profile,/p" "$log" >> "$out/regions.csv"
  done
done
# Nonzero readings are evidence. The separate uninstrumented CI gate still
# rejects any nonzero sample. Here require all original and follow-up data.
[[ $(wc -l < "$out/allocations.csv") == $((12*rounds+1)) && $(wc -l < "$out/intervals.csv") == $((120*rounds+1)) &&
   $(wc -l < "$out/regions.csv") == $((120*rounds+1)) ]]
node scripts/worker-stages-report.mjs "$out"
if [[ $study == gate ]]; then bash scripts/compare-timer-gate.sh "$out"; fi
