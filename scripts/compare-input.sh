#!/usr/bin/env bash
# Called after both matched servers have been published. Replay without
# changing either TCP executable or adding a branch to the runtime.
set -euo pipefail
stage=$1 out=$2 rid=$3 cpu=$4 candidate=$5
export DOTNET_TieredCompilation=0 DOTNET_PROCESSOR_COUNT=4 DOTNET_gcServer=1
echo "replay_cpu=$cpu rounds=10 slots=4096 passes=256 limit=512 tiered=0" >> "$out/manifest.txt"
sha256sum benchmarks/peers/InputReplay.cs scripts/compare-input.sh >> "$out/manifest.txt"
for name in baseline candidate; do
  src=$stage/$name
  if [[ $name == candidate ]]; then src=$candidate; fi
  tmp=$stage/input-$name
  mkdir "$tmp"
  cp "$src"/{Directory.Build.props,global.json} "$src"/src/Rill/*.{cs,csproj} benchmarks/peers/InputReplay.cs "$tmp/"
  (
    cd "$tmp"
    flags=(-c Release -m:1 -p:UseSharedCompilation=false -p:OutputType=Exe -p:ServerGarbageCollection=true)
    dotnet build Rill.csproj "${flags[@]}" -o jit
    dotnet publish Rill.csproj "${flags[@]}" -r "$rid" -p:PublishAot=true -p:OptimizationPreference=Speed \
      -p:CppCompilerAndLinker=gcc --artifacts-path "$stage/build-input-$name" -o aot
  )
  (cd "$stage" && sha256sum "input-$name"/{Connections.cs,jit/Rill.dll,aot/Rill}) >> "$out/manifest.txt"
done
echo 'runtime,profile,run,mode,turns,ns,allocated_B,checksum' > "$out/input.csv"
# Inspect the calls in the matched server as well as the isolated loop.
for name in baseline candidate; do
  for binary in "$stage/$name/artifacts/peers/aot-speed/RillAot" "$stage/input-$name/aot/Rill"; do
    echo "$name ${binary##*/}"
    python3 - "$binary" <<'PY'
import re,subprocess,sys
binary=sys.argv[1]
symbols=subprocess.check_output(['nm','-S',binary+'.dbg'],text=True)
functions={}
for address,size,symbol in re.findall(r'^([a-f0-9]+) ([a-f0-9]+) [tT] (\S+)$',symbols,re.M):
    functions[int(address,16)]=(symbol,int(size,16))
for start,(name,size) in functions.items():
    if not name.endswith(('RillAot_MatchedState>__Service','_InputReplay__Visit')): continue
    print(name,size,'bytes')
    asm=subprocess.check_output(['objdump','-d','--no-show-raw-insn','--start-address='+str(start),
        '--stop-address='+str(start+size),binary],text=True)
    for offset,target in re.findall(r'^\s*([a-f0-9]+):\s+(?:callq?|bl)\s+([a-f0-9]+)\b',asm,re.M):
        method,extent=functions.get(int(target,16),('',0))
        if method.startswith('Rill_Rill_Connection__'):
            print('+%d %s %d bytes'%(int(offset,16)-start,method,extent))
    break
else: raise RuntimeError('missing caller')
PY
  done
done > "$out/input-code.txt"
for runtime in jit aot; do
  for run in {1..10}; do
    names=(baseline candidate)
    if ((run%2==0)); then names=(candidate baseline); fi
    for name in "${names[@]}"; do
      taskset -c "$cpu" "$stage/input-$name/$runtime/Rill" | sed "s/^/$runtime,$name,$run,/" >> "$out/input.csv"
    done
  done
done
