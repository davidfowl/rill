#!/usr/bin/env bash
# Compare the production scheduler on a fixed ready stream. No TCP numbers
# come from these two private executables.
set -euo pipefail
cd "$(dirname "$0")/.."
cpu=${1:-$(python3 -c 'import os; print(min(os.sched_getaffinity(0)))')}
[[ $cpu =~ ^[0-9]+$ ]]
case $(uname -m) in
  x86_64) rid=linux-x64 ;;
  aarch64) rid=linux-arm64 ;;
  *) exit 1 ;;
esac
base=1e6267720d03abde138b8839920233f3ded2fb91
revision=167411f3e79ccc1e4cdabe7ada330017ff521561
mkdir -p artifacts
out=$(mktemp -d "$PWD/artifacts/replay.XXXXXXXX")
echo "Data in $out"
export DOTNET_TieredCompilation=0 DOTNET_PROCESSOR_COUNT=2 DOTNET_gcServer=1
{
  echo "baseline=$base cpu=$cpu rid=$rid gc=server tiered=0 rounds=6"
  uname -srmo
  LC_ALL=C lscpu | grep '^Model name:'
  dotnet --version
  dotnet --list-runtimes | awk '/^Microsoft.NETCore.App 11/ {print $1,$2}'
  sha256sum benchmarks/peers/DispatchReplay.cs scripts/compare-dispatch-replay.sh
} > "$out/replay.txt"
for name in linked prefix; do
  src=$out/$name
  mkdir "$src"
  git archive "$base" Directory.Build.props global.json src | tar -x -C "$src"
  file=src/Rill/Scheduler.cs
  if [[ $name == prefix ]]; then git show "$revision:$file" > "$src/$file"; fi
  (cd "$out" && sha256sum "$name/$file") >> "$out/replay.txt"
  cp benchmarks/peers/DispatchReplay.cs "$src/src/Rill/"
  sed -i 's/status = Service(ref c, ref entry.ProtocolState, id, home);/status = ReplayTurn(ref c, id);/' "$src/$file"
  [[ $(grep -Fc 'status = ReplayTurn(ref c, id);' "$src/$file") == 1 ]]
  (cd "$src"
    common=(-c Release -m:1 -p:UseSharedCompilation=false -p:OutputType=Exe -p:ServerGarbageCollection=true)
    dotnet build src/Rill "${common[@]}" -o jit
    dotnet publish src/Rill "${common[@]}" -r "$rid" -p:PublishAot=true -p:OptimizationPreference=Speed \
      -p:CppCompilerAndLinker=gcc --artifacts-path "$src/build" -o aot)
  (cd "$out" && sha256sum "$name"/{jit/Rill.dll,aot/Rill}) >> "$out/replay.txt"
done
echo 'mode,profile,round,batch,turns,ns1,ns2,ns3,ns4,ns5' > "$out/replay.csv"
for mode in jit aot; do
  for round in {1..6}; do
    names=(linked prefix)
    if ((round%2==0)); then names=(prefix linked); fi
    for name in "${names[@]}"; do
      taskset -c "$cpu" "$out/$name/$mode/Rill" | sed "s/^/$mode,$name,$round,/" >> "$out/replay.csv"
    done
  done
done
for file in replay.txt replay.csv; do
  echo "BEGIN $file"
  cat "$out/$file"
  echo "END $file"
done
