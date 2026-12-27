#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
out=artifacts/peers
mkdir -p "$out"
src=${SEASTAR_SOURCE:-$out/seastar}
if [[ ! -f "$src/include/seastar/core/timer-set.hh" ]]; then
  git clone --depth 1 --branch seastar-25.05.0 https://github.com/scylladb/seastar.git "$src"
fi
[[ $(git -C "$src" rev-parse HEAD) == 8df8212e53577e1d8477a5c901457cd61d88afc7 ]]
includes=()
if [[ -n ${NATIVE_INCLUDE:-} ]]; then includes+=("-isystem" "$NATIVE_INCLUDE"); fi
g++ -O3 -std=c++20 -DSEASTAR_SCHEDULING_GROUPS_COUNT=16 -Wall -Wextra -pthread \
  -isystem "$src/include" "${includes[@]}" benchmarks/peers/cpp/peer.cc -lcrypto -o "$out/cpp-peer"
cargo build --locked --release --manifest-path benchmarks/peers/tokio/Cargo.toml --target-dir "$out/rust"
dotnet build Rill.slnx -c Release -m:1
dotnet benchmarks/Rill.Benchmarks/bin/Release/net10.0/Rill.Benchmarks.dll fixtures "$out"
