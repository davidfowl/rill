#!/usr/bin/env bash
# Linux. Install the dependencies described in docs/native.md.
set -euo pipefail
cd "$(dirname "$0")/.."
out=artifacts/peers
src=${SEASTAR_SOURCE:-$out/seastar}
if [[ ! -e "$src/include/seastar/core/timer-set.hh" ]]; then
  git clone --depth 1 --branch seastar-25.05.0 https://github.com/scylladb/seastar.git "$src"
fi
[[ $(git -C "$src" rev-parse HEAD) == 8df8212e53577e1d8477a5c901457cd61d88afc7 ]]
includes=()
if [[ -n ${NATIVE_INCLUDE:-} ]]; then includes+=("-isystem" "$NATIVE_INCLUDE"); fi
mkdir -p "$out"
gcc -O3 -std=gnu11 -Wall -Wextra -Werror -fPIC -shared benchmarks/peers/matched/wire.c -lcrypto -o "$out/librill_wire.so"
g++ -O3 -std=c++20 -DMATCHED -DSEASTAR_SCHEDULING_GROUPS_COUNT=16 -Wall -Wextra -pthread \
  -isystem "$src/include" "${includes[@]}" benchmarks/peers/cpp/peer.cc -L"$out" -lrill_wire -o "$out/cpp-matched"
cargo rustc --locked --release --manifest-path benchmarks/peers/tokio/Cargo.toml --target-dir "$out/rust" \
  --features matched --bin tokio-matched -- -L "native=$PWD/$out"
dotnet build Rill.slnx -c Release -m:1 -p:UseSharedCompilation=false
dotnet benchmarks/Rill.Benchmarks/bin/Release/net10.0/Rill.Benchmarks.dll fixtures "$out"
sha256sum "$out/librill_wire.so"
if [[ ${MATCH_SHARED:-0} == 1 ]]; then bash scripts/build-event-peers.sh matched; fi
