#!/usr/bin/env bash
# AOT probe runs independently of the matched server and its timed trials.
set -euo pipefail
stage=$1 out=$2 rid=$3 cpu=$4 candidate=$5
for name in baseline candidate; do
  src=$stage/baseline
  if [[ $name == candidate ]]; then src=$candidate; fi
  (cd "$src" && dotnet publish benchmarks/Rill.Benchmarks -c Release -r "$rid" -m:1 \
    -p:PublishAot=true -p:PollBatchProbe=true -p:CppCompilerAndLinker=gcc -p:UseSharedCompilation=false \
    -p:OptimizationPreference=Speed --artifacts-path "$stage/probe-build-$name" -o "$stage/probe-$name")
done
{
  echo "CPU $cpu"
  (cd "$stage" && sha256sum probe-{baseline,candidate}/Rill.Benchmarks)
  for name in baseline candidate; do
    host=$stage/$name/artifacts/peers/aot-speed/RillAot
    address=$(nm "$host.dbg" | awk '$3=="Rill_Rill_Poller_Epoll__Wait" {print $1}')
    [[ $address =~ ^[a-f0-9]+$ ]]
    echo "$name Rill_Rill_Poller_Epoll__Wait"
    objdump -d --no-show-raw-insn --start-address="0x$address" --stop-address="$((16#$address+192))" "$host" \
      | awk '/^ *[0-9a-f]+:/ {sub(/^ +/,""); sub(/ *<.*/,""); gsub(/[[:space:]]+/," "); print}'
  done
} | tee "$out/wait-code.txt"
echo 'profile,run,capacity,active,iterations,ns1,ns2,ns3,ns4,ns5,ns6,ns7,ns8,ns9' | tee "$out/wait.csv"
for run in {1..6}; do
  names=(baseline candidate)
  if ((run%2==0)); then names=(candidate baseline); fi
  for name in "${names[@]}"; do
    taskset -c "$cpu" "$stage/probe-$name/Rill.Benchmarks" | sed "s/^/$name,$run,/" | tee -a "$out/wait.csv"
  done
done
