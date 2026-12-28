# Zip the server's managed snapshots
# with the client's independent RSS observations in checkpoint order.
ws_checkpoints() {
  local log=$1 prefix=$2 check
  shift 2
  [[ $# == 6 && $(grep -c '^GCPOINT,' "$log") == 6 && $(grep -c '^RESIDENT,' "$log") == 6 ]]
  check=$(grep '^GCCHECK,' "$log" | cut -d, -f2)
  [[ $check =~ ^[0-9]+$ && $check -ge 4096 ]]
  paste -d, <(printf '%s\n' "$@") \
    <(grep '^GCPOINT,' "$log" | cut -d, -f2-) <(grep '^RESIDENT,' "$log" | cut -d, -f2-) \
    | sed "s/^/$prefix,/;s/$/,$check/"
}
