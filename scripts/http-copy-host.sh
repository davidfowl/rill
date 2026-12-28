#!/usr/bin/env bash
# Run after MATCH_HANDSHAKE=nettle bash scripts/build-matched.sh.
set -euo pipefail
cd "$(dirname "$0")/.."
case $(uname -m) in
  x86_64) rid=linux-x64 ;;
  aarch64) rid=linux-arm64 ;;
  *) exit 1 ;;
esac
stage=$PWD/artifacts/http-copy-host
bin=$stage/artifacts/peers
mkdir -p "$bin"
for file in http.bin redis.bin librill_wire.so; do
  test -s "artifacts/peers/$file"
  ln -sfn "$PWD/artifacts/peers/$file" "$bin/$file"
done
dotnet publish benchmarks/peers/RillAot -c Release -r "$rid" -m:1 \
  -p:CppCompilerAndLinker=gcc -p:UseSharedCompilation=false -p:OptimizationPreference=Speed \
  -p:DefineConstants=RILL_REUSE_OUTPUT%3BRILL_HTTP_LAYOUT -p:StripSymbols=false \
  --artifacts-path "$stage/build" -o "$bin/aot-speed"
root=$PWD
cd "$stage"
RILL_GC=server RILL_GC_REPORT=1 RILL_HTTP_SOURCE=line RILL_AOT_FINISH_BATCH=1 RILL_TIMERS=HierarchicalWheel \
  node "$root/tests/matched.mjs" --poll-trial
