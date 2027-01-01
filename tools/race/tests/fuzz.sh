#!/usr/bin/env bash
# Runs random programs that take locks, and compares what the detector reports with what each
# program knows about itself: fuzz.sh <seeds one at a time> <seeds together> <first seed> <async seeds>.
# Needs build.sh first. RACE and FRAMEWORK are as in run.sh. To look into a difference:
#   dotnet bin/race.dll obj/fuzz/Fuzz.dll <mode> <seed> trace
# and see FUZZ_WITHOUT in Fuzz/Program.cs.
set -uo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
turns=${1:-100} together=${2:-20} first=${3:-1} async=${4:-${2:-20}}
fuzz=obj/fuzz${FRAMEWORK:-}
dotnet build tests/Fuzz -c Release -o "$fuzz" --nologo -v q >/dev/null || exit 1
out=$(mktemp -d)
race=${RACE:-dotnet bin/race.dll}
export out race fuzz

check()
{
    local file=$out/$1.$2 want got=clean
    $race $fuzz/Fuzz.dll "$1" "$2" >"$file.output" 2>"$file"
    want=$(tail -1 "$file.output" | tr -d '\r')
    grep -q '^WARNING: POSSIBLE DEADLOCK' "$file" && got=possible
    grep -q '^DEADLOCK' "$file" && got=stuck
    grep -q '^WARNING: DATA RACE' "$file" && got="$got and a race"
    echo "$1: $want" >>"$file.result"
    [ "$want" = "$got" ] && return
    echo "FAILED: $1 $2 is ${want:-broken}, but the detector says $got"
    cat "$file"
    exit 1
}
export -f check

processors=$(getconf _NPROCESSORS_ONLN 2>/dev/null || nproc)
for ((seed = first; seed < first + turns || seed < first + together || seed < first + async; seed++)); do
    if ((seed < first + turns)); then echo "turns $seed"; fi
    if ((seed < first + together)); then echo "together $seed"; fi
    if ((seed < first + async)); then echo "async $seed"; fi
done | xargs -P "$((processors / 2 + 1))" -n 2 bash -c 'check "$@"' _ || exit 1
echo "The detector was right about every random program:"
cat "$out"/*.result | sort | uniq -c
