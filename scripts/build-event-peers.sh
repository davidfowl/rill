#!/usr/bin/env bash
# Linux x64 and Arm64 Netty and libuv controls. Build the shared parser first for matched mode.
set -euo pipefail
cd "$(dirname "$0")/.."
src=benchmarks/peers
out=artifacts/peers
mkdir -p "$out/netty"
version=4.1.127.Final
base=https://repo.maven.apache.org/maven2/io/netty
mirror=https://maven-central.storage-download.googleapis.com/maven2/io/netty
case $(uname -m) in
  x86_64) native=linux-x86_64 ;;
  aarch64) native=linux-aarch_64 ;;
  *) echo "Unsupported Netty platform" >&2; exit 1 ;;
esac
cp_entries=()
while read -r digest jar; do
  if [[ $jar == *-linux-*.jar && $jar != *-"$native".jar ]]; then continue; fi
  module=${jar%-$version*}
  path="$out/netty/$jar"
  if [[ ! -f "$path" ]]; then
    # Hosted runners can share a rate-limited Maven Central address.
    # Keep incomplete downloads out of the classpath on a failed attempt.
    fetch=(curl --fail --silent --show-error --location --retry 2 --retry-max-time 20 --max-time 45 --output "$path.part")
    if ! "${fetch[@]}" "$base/$module/$version/$jar"; then
      base=$mirror
      "${fetch[@]}" "$base/$module/$version/$jar"
    fi
    echo "$digest  $path.part" | sha256sum --check -
    mv "$path.part" "$path"
  fi
  echo "$digest  $path" | sha256sum --check -
  cp_entries+=("$path")
done < "$src/netty/SHA256SUMS"
compiler=(javac --release 21)
if [[ -n ${ECJ_JAR:-} ]]; then compiler=(java -jar "$ECJ_JAR" -21 -proc:none); fi
classpath=$(IFS=:; echo "${cp_entries[*]}")
if [[ -n ${UV_SOURCE:-} ]]; then
  uv=(-I"$UV_SOURCE/include" "$UV_SOURCE/libuv.a" -lpthread -ldl -lrt -lm)
else
  read -ra uv <<< "$(pkg-config --cflags --libs libuv)"
fi

case $1 in
  plain)
    "${compiler[@]}" -cp "$classpath" -d "$out/netty" "$src/netty/NettyPeer.java"
    cc -O3 -Wall -Wextra "$src/libuv/peer.c" "${uv[@]}" -lcrypto -o "$out/uv-peer"
    ;;
  matched)
    jdk=${JNI_HOME:-${JAVA_HOME:-}}
    if [[ -z $jdk ]]; then jdk=$(dirname "$(dirname "$(readlink -f "$(command -v javac)")")"); fi
    "${compiler[@]}" -cp "$classpath" -d "$out/netty" "$src/netty/MatchedPeer.java"
    cc -O3 -std=gnu11 -Wall -Wextra -Werror -fPIC -shared -I"$jdk/include" -I"$jdk/include/linux" \
      "$src/netty/wire_jni.c" -L"$out" -lrill_wire -o "$out/libnetty_wire.so"
    cc -O3 -std=gnu11 -Wall -Wextra -Werror -DMATCHED "$src/libuv/peer.c" "${uv[@]}" \
      -L"$out" -lrill_wire -o "$out/uv-matched"
    ;;
  *) exit 2 ;;
esac
