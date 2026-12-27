#!/usr/bin/env bash
# Native AOT controls. Keep separate build trees so the switches never
# carry over to the normal host. All builds verify Server GC on startup.
set -euo pipefail
cd "$(dirname "$0")/.."
args=(benchmarks/peers/RillAot -c Release -r linux-x64 -p:CppCompilerAndLinker=gcc -p:UseSharedCompilation=false -m:1)
dotnet publish "${args[@]}" -o artifacts/peers/aot
dotnet publish "${args[@]}" --artifacts-path "$PWD/artifacts/small-host" -o artifacts/peers/aot-small \
  -p:OptimizationPreference=Size -p:IlcFoldIdenticalMethodBodies=true -p:StackTraceSupport=false \
  -p:DebuggerSupport=false -p:UseSystemResourceKeys=true
if [[ ${MATCH_SPEED:-0} == 1 ]]; then
  dotnet publish "${args[@]}" --artifacts-path "$PWD/artifacts/fast-host" -o artifacts/peers/aot-speed \
    -p:OptimizationPreference=Speed
fi
if [[ ${MATCH_SLOTS:-0} == 1 ]]; then
  dotnet publish "${args[@]}" --artifacts-path "$PWD/artifacts/slot-host" -o artifacts/peers/aot-slots \
    -p:OptimizationPreference=Speed -p:DefineConstants=RILL_SLOT_STUDY
fi
if [[ ${MATCH_REUSE:-0} == 1 ]]; then
  dotnet publish "${args[@]}" --artifacts-path "$PWD/artifacts/reuse-host" -o artifacts/peers/aot-reuse \
    -p:DefineConstants=RILL_REUSE_OUTPUT
fi
if [[ ${REFERENCE:-0} == 1 ]]; then
  root=$PWD
  ref=$(mktemp -d "$root/artifacts/aot-reference.XXXXXXXX")
  git archive 87ad006b0e78fa81ad846c81a73229e75c8f4a6a Directory.Build.props global.json src samples benchmarks |
    tar -x -C "$ref"
  (cd "$ref" && dotnet publish "${args[@]}" -o "$root/artifacts/peers/aot-reference")
fi
