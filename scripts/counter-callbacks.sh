#!/usr/bin/env bash
# Measure single-update callbacks, including timer renewal and write completion.
# No socket, syscall or WebSocket burst is in the timed loop.
set -euo pipefail
cd "$(dirname "$0")/.."
mkdir -p artifacts
out=$(mktemp -d "$PWD/artifacts/counter-callbacks.XXXXXXXX")
echo "$out"
case $(uname -m) in
  x86_64) rid=linux-x64 ;;
  aarch64) rid=linux-arm64 ;;
  *) exit 2 ;;
esac
cpu=${CPU:-2}
[[ $cpu =~ ^[0-9]+$ ]]
base=1f1a108ee40bd09e916ec3a1c13d30dc0bd7a2af
first=089cf41046731c496ff94429ef6143cce101f24f
final=8879d780427b466f3437ba0cbb92d849a3c9a72a
file=samples/Rill.WebSockets/WebSocketProtocol.cs
for name in baseline candidate tuned; do
  mkdir "$out/$name"
  git archive "$first" Directory.Build.props global.json src samples benchmarks/Rill.Benchmarks \
    benchmarks/peers/{ContextProbe,EchoProbe}.cs | tar -x -C "$out/$name"
  cp Directory.Build.props global.json "$out/$name/"
  case $name in
    baseline) git archive "$base" "$file" | tar -x -C "$out/$name" ;;
    tuned) git archive "$final" "$file" | tar -x -C "$out/$name" ;;
  esac
  (cd "$out/$name"
   dotnet publish benchmarks/Rill.Benchmarks -c Release -m:1 -r "$rid" -p:CppCompilerAndLinker=gcc \
     -p:OptimizationPreference=Speed -p:UseSharedCompilation=false -p:ContextProbe=true \
     -p:PublishAot=true --artifacts-path "$out/$name/probe-build" -o probe)
done
cd "$out"
{
  echo "baseline=$base candidate=$first tuned=$final cpu=$cpu"
  uname -srmo
  dotnet --version
  dotnet --list-runtimes | awk '/^Microsoft.NETCore.App / { print $1,$2 }'
  sha256sum {baseline,candidate,tuned}/{probe/Rill.Benchmarks,"$file"}
} > callbacks.txt
export RILL_API=inline-timed RILL_IDLE_MS=3000 DOTNET_gcServer=1 DOTNET_PROCESSOR_COUNT=2
echo 'profile,run,sessions,passes,frequency,ticks,ns_update,allocated_B' > callback.csv
for r in {1..12}; do
  case $((r%6)) in
    0) names=(baseline candidate tuned) ;;
    1) names=(tuned candidate baseline) ;;
    2) names=(candidate baseline tuned) ;;
    3) names=(baseline tuned candidate) ;;
    4) names=(candidate tuned baseline) ;;
    5) names=(tuned baseline candidate) ;;
  esac
  for name in "${names[@]}"; do
    row=$(taskset -c "$cpu" "$name/probe/Rill.Benchmarks")
    echo "$name,$r,$row" | tee -a callback.csv
  done
done
