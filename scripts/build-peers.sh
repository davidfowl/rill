#!/usr/bin/env bash
# Optional Linux x64 benchmarks. Third-party build outputs stay under artifacts/.
set -euo pipefail
cd "$(dirname "$0")/.."
src=benchmarks/peers
out=artifacts/peers
mkdir -p "$out/netty"
dotnet build Rill.slnx -c Release
cargo build --locked --release --manifest-path "$src/tokio/Cargo.toml" --target-dir "$out/rust"

version=4.1.127.Final
base=https://repo.maven.apache.org/maven2/io/netty
cp_entries=()
while read -r digest jar; do
  module=${jar%-$version*}
  path="$out/netty/$jar"
  if [[ ! -f "$path" ]]; then
    curl --fail --silent --show-error --location "$base/$module/$version/$jar" --output "$path"
  fi
  echo "$digest  $path" | sha256sum --check -
  cp_entries+=("$path")
done < "$src/netty/SHA256SUMS"
compiler=(javac --release 21)
if [[ -n ${ECJ_JAR:-} ]]; then compiler=(java -jar "$ECJ_JAR" -21 -proc:none); fi
classpath=$(IFS=:; echo "${cp_entries[*]}")
"${compiler[@]}" -cp "$classpath" -d "$out/netty" "$src/netty/NettyPeer.java"

if [[ -n ${UV_SOURCE:-} ]]; then
  uv=(-I"$UV_SOURCE/include" "$UV_SOURCE/libuv.a" -lpthread -ldl -lrt -lm)
else
  read -ra uv <<< "$(pkg-config --cflags --libs libuv)"
fi
cc -O3 -Wall -Wextra "$src/libuv/peer.c" "${uv[@]}" -lcrypto -o "$out/uv-peer"
dotnet benchmarks/Rill.Benchmarks/bin/Release/net10.0/Rill.Benchmarks.dll fixtures "$out"
