#!/usr/bin/env bash
# Use the exact two source trees from the matched TCP comparison.
set -euo pipefail
stage=$1 out=$2 rid=$3 cpu=$4
for name in baseline candidate; do
  src=$stage/$name
  (cd "$src"
    common=(benchmarks/Rill.Benchmarks -c Release -m:1 -p:ContextProbe=true -p:UseSharedCompilation=false)
    dotnet build "${common[@]}" -o "$stage/jit-$name"
    dotnet publish "${common[@]}" -r "$rid" -p:PublishAot=true -p:CppCompilerAndLinker=gcc \
      -p:OptimizationPreference=Speed --artifacts-path "$stage/build-probe-$name" -o "$stage/aot-$name")
done
(
  cd "$stage"
  echo "cpu=$cpu tiering=off rounds=10 warm=64 passes=512 idle_ms=3000"
  sha256sum {baseline,candidate}/src/Rill/IProtocol.cs {jit-baseline,jit-candidate}/{Rill.dll,Rill.Benchmarks.dll} \
    {aot-baseline,aot-candidate}/Rill.Benchmarks
  # The benchmark server and the callback probe use different parsers.
  # List static direct calls in the actual matched server on each architecture.
  python3 - <<'PY'
import re,subprocess
for name in ['baseline','candidate']:
    exe=name+'/artifacts/peers/aot-speed/RillAot'
    symbols=subprocess.check_output(['nm','-S',exe+'.dbg'],text=True)
    functions={}
    for line in symbols.splitlines():
        m=re.fullmatch(r'([0-9a-f]+) ([0-9a-f]+) [tT] (.*)',line)
        if m:
            functions[int(m[1],16)]=(m[3],int(m[2],16))
    for start,(method,size) in functions.items():
        if method!='RillAot_MatchedProtocol__OnRead': continue
        print(name,method,size,'bytes')
        asm=subprocess.check_output(['objdump','-d','--no-show-raw-insn','--start-address='+str(start),
            '--stop-address='+str(start+size),exe],text=True)
        for offset,op,target in re.findall(r'^\s*([a-f0-9]+):\s+(callq?|bl)\s+([0-9a-f]+)\b',asm,re.M):
            print('+%d %s %s'%(int(offset,16)-start,op,functions.get(int(target,16),(target,))[0]))
        break
    else: print(name,'OnRead unavailable as a separate symbol')
PY
) | tee "$out/calls.txt"

export DOTNET_TieredCompilation=0 RILL_API=inline-timed RILL_IDLE_MS=3000 DOTNET_gcServer=1
echo 'mode,profile,run,sessions,passes,frequency,ticks,ns_per_turn,allocated_B' | tee "$out/context.csv"
for mode in jit aot; do
  for r in {1..10}; do
    names=(baseline candidate)
    if ((r%2==0)); then names=(candidate baseline); fi
    for name in "${names[@]}"; do
      if [[ $mode == jit ]]; then command=(dotnet "$stage/jit-$name/Rill.Benchmarks.dll")
      else command=("$stage/aot-$name/Rill.Benchmarks"); fi
      # Keep four logical processors visible to Server GC on a single allowed CPU.
      DOTNET_PROCESSOR_COUNT=4 taskset -c "$cpu" "${command[@]}" | sed "s/^/$mode,$name,$r,/" | tee -a "$out/context.csv"
    done
  done
done
