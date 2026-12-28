#!/usr/bin/env bash
# Isolate the sample decoder from other changes to the networking library.
set -euo pipefail
cd "$(dirname "$0")/.."
base=bfff8846036f5526ff39a40273ec5fae7e1a66d9
frame=samples/Rill.WebSockets/WebSocketFrame.cs
case $(uname -m) in
  x86_64) rid=linux-x64 ;;
  aarch64) rid=linux-arm64 ;;
  *) exit 1 ;;
esac
mkdir -p artifacts
out=$(mktemp -d "$PWD/artifacts/inline-mask.XXXXXXXX")
echo "Data in $out"
{
  echo "baseline=$base rid=$rid tiered=0 gc=server"
  uname -srmo
  LC_ALL=C lscpu | grep '^Model name:'
  dotnet --version
  dotnet --list-runtimes | awk '/^Microsoft.NETCore.App 11/ {print $1,$2}'
} > "$out/manifest.txt"
for name in baseline candidate; do
  dir=$out/$name
  mkdir "$dir"
  git archive "$base" Directory.Build.props global.json src samples benchmarks/Rill.Benchmarks \
    benchmarks/peers/RillAot benchmarks/peers/{Context,Echo}Probe.cs | tar -x -C "$dir"
  if [[ $name == candidate ]]; then cp "$frame" "$dir/$frame"; fi
  (cd "$dir"
    flags=(-c Release -m:1 -p:UseSharedCompilation=false)
    dotnet build benchmarks/Rill.Benchmarks "${flags[@]}" -p:ContextProbe=true -o jit
    dotnet publish benchmarks/peers/RillAot "${flags[@]}" -r "$rid" -p:CppCompilerAndLinker=gcc \
      -p:OptimizationPreference=Speed -p:DefineConstants=RILL_REUSE_OUTPUT --artifacts-path "$dir/build" -o aot)
  (cd "$out" && sha256sum "$name"/{"$frame",jit/Rill.Benchmarks.dll,aot/RillAot}) >> "$out/manifest.txt"
  # Check the echo responses while generating code. Ignore instrumented timings.
  DOTNET_TieredCompilation=0 DOTNET_gcServer=1 DOTNET_PROCESSOR_COUNT=4 \
    RILL_API=inline-timed RILL_IDLE_MS=3000 DOTNET_JitDisasm='Rill.Samples.WebSocketFrame:Decode' \
    DOTNET_JitStdOutFile="$dir/jit.txt" dotnet "$dir/jit/Rill.Benchmarks.dll" echo > "$dir/echo.csv"
  sed -e 's/[[:space:]]*$//' -e '/^$/d' "$dir/jit.txt" > "$out/$name.jit.asm"
  dotnet run --file scripts/Codegen.cs -- websocket "$dir/aot/RillAot" "$dir/native.txt" > "$dir/symbols.txt"
  awk '/^RillAot_/ {keep=/WebSocketFrame__Decode /} keep && NF {sub(/[[:space:]]+$/,"");print}' \
    "$dir/native.txt" | sed "s|$dir/aot/RillAot|RillAot|" > "$out/$name.aot.asm"
  grep '^; Total bytes' "$out/$name.jit.asm"
  grep '^RillAot_' "$out/$name.aot.asm"
done
for file in manifest.txt {baseline,candidate}.{jit,aot}.asm; do
  echo "BEGIN $file"
  cat "$out/$file"
  echo "END $file"
done
