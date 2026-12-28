#!/usr/bin/env bash
# Build the common Linux application protocol. Only the upgrade uses the
# selected dependency. All servers load this exact shared object.
set -euo pipefail
cd "$(dirname "$0")/.."
out=${1:-artifacts/peers}
case ${MATCH_HANDSHAKE:-openssl} in
  openssl) flags=(-lcrypto) ;;
  nettle) flags=(-DWIRE_NETTLE -lnettle) ;;
  *) echo 'Expected MATCH_HANDSHAKE=openssl or nettle' >&2; exit 1 ;;
esac
mkdir -p "$out"
if [[ ${WIRE_TIMESTAMPS:-0} == 1 ]]; then
  [[ $out != artifacts/peers ]] || { echo 'Use a separate diagnostic directory' >&2; exit 1; }
  flags+=(-DWIRE_TIMESTAMPS)
fi
gcc -O3 -std=gnu11 -Wall -Wextra -Werror -fPIC -shared benchmarks/peers/matched/wire.c \
  "${flags[@]}" -o "$out/librill_wire.so"
