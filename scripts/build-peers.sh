#!/usr/bin/env bash
# Optional Linux x64 benchmarks. Third-party build outputs stay under artifacts/.
set -euo pipefail
cd "$(dirname "$0")/.."
src=benchmarks/peers
out=artifacts/peers
mkdir -p "$out/netty"
dotnet build Rill.slnx -c Release
cargo build --locked --release --manifest-path "$src/tokio/Cargo.toml" --target-dir "$out/rust"

bash scripts/build-event-peers.sh plain
dotnet benchmarks/Rill.Benchmarks/bin/Release/net10.0/Rill.Benchmarks.dll fixtures "$out"
