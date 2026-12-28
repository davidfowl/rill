#!/usr/bin/env bash
# Linux. The AOT probe uses the sources staged by receive-lab.sh.
# Run "bash scripts/compare-poll-batches.sh jit [cpu]" for a separate JIT run.
set -euo pipefail
if [[ $1 == jit ]]; then
  cd "$(dirname "$0")/.."
  cpu=${2:-$(python3 -c 'import os; print(min(os.sched_getaffinity(0)))')}
  [[ $cpu =~ ^[0-9]+$ ]]
  mkdir -p artifacts
  out=$(mktemp -d "$PWD/artifacts/poll-jit.XXXXXXXX")
  echo "Data in $out"
  stage=$out/build
  base=178e12b8ef8758a33ced38c0eb619f138e5354bc
  revision=bfff8846036f5526ff39a40273ec5fae7e1a66d9
  export DOTNET_TieredCompilation=0 DOTNET_gcServer=1 DOTNET_PROCESSOR_COUNT=2
  {
    echo "study=scratch compiler=JIT cpu=$cpu tiered=0 gc=server baseline=$base candidate=$revision"
    uname -srmo
    LC_ALL=C lscpu | grep '^Model name:'
    dotnet --version
    dotnet --list-runtimes | awk '/^Microsoft.NETCore.App 11/ {print $1,$2}'
  } > "$out/manifest.txt"
  echo "CPU $cpu" > "$out/wait-code.txt"
  for name in baseline candidate; do
    rev=$base
    if [[ $name == candidate ]]; then rev=$revision; fi
    src=$stage/$name
    mkdir -p "$src"
    git archive "$rev" Directory.Build.props global.json src benchmarks/Rill.Benchmarks benchmarks/peers/PollBatch.cs | tar -x -C "$src"
    (cd "$src" && dotnet build benchmarks/Rill.Benchmarks -c Release -m:1 -p:PollBatchProbe=true \
      -p:UseSharedCompilation=false -o "$stage/probe-$name")
    (cd "$stage" && sha256sum probe-"$name"/{Rill.dll,Rill.Benchmarks.dll,Rill.Benchmarks}) >> "$out/wait-code.txt"
    # Keep the disassembler out of all timed processes.
    DOTNET_JitDisasm='*:Wait' DOTNET_JitDisasmAssemblies=Rill DOTNET_JitStdOutFile="$out/$name.txt" \
      taskset -c "$cpu" "$stage/probe-$name/Rill.Benchmarks" >/dev/null
    sed -e 's/[[:space:]]*$//' -e '/^$/d' "$out/$name.txt" >> "$out/wait-code.txt"
  done
else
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
  {
    for name in baseline candidate; do
      host=$stage/$name/artifacts/peers/aot-speed/RillAot
      nm -S "$host.dbg" | awk -v p="$name" '$3=="t" && $4~/^Rill_Rill_(Poller_Epoll__(Wait|WaitNative|ScratchBytes)|Server_.*<RillAot_MatchedProtocol__RillAot_MatchedState>__(Loop|AcceptLoop))$/ {print p,$2,$4}'
    done
  } > "$out/wait-symbols.txt"
fi
echo 'profile,run,capacity,active,iterations,ns1,ns2,ns3,ns4,ns5,ns6,ns7,ns8,ns9' | tee "$out/wait.csv"
for run in {1..6}; do
  names=(baseline candidate)
  if ((run%2==0)); then names=(candidate baseline); fi
  for name in "${names[@]}"; do
    taskset -c "$cpu" "$stage/probe-$name/Rill.Benchmarks" | sed "s/^/$name,$run,/" | tee -a "$out/wait.csv"
  done
done

if [[ $1 == jit ]]; then node scripts/poll-batch-report.mjs "$out"; fi
