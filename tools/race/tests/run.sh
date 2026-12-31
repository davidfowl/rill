#!/usr/bin/env bash
# Runs every case under the detector. A racy one and one that can deadlock
# must be reported, and a clean one must not. Repeat with: run.sh <times>. Needs build.sh first.
# Set RACE to a command to test that instead, as package.sh does.
set -uo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
times=${1:-3}
dotnet build tests/Cases -c Release -o obj/cases --nologo -v q || exit 1
out=$(mktemp -d)
race=${RACE:-dotnet bin/race.dll}
export out race
limit()
{
    if command -v timeout >/dev/null; then timeout 120 "$@"; else "$@"; fi # macOS has none
}
export -f limit

check()
{
    local name=$1 round=$2 options=
    # Every other round with delays, which must not cause false reports either.
    [ $((round % 2)) = 0 ] && options=--delay=100
    case $name in stuck-*) options="$options --stop-on-deadlock" ;; esac
    local file=$out/$name.$round
    limit $race $options obj/cases/Cases.dll "$name" >"$file.output" 2>"$file" # apart, or one can end up inside the other
    local code=$? want=0
    case $name in
    racy-*) want=66 && grep -q '^WARNING: DATA RACE' "$file" || code="$code, no race" ;;
    deadlock-*) want=66 && grep -q '^WARNING: POSSIBLE DEADLOCK' "$file" || code="$code, no deadlock"
        grep -q '^DEADLOCK' "$file" && code="$code, but it isn't stuck" ;;
    stuck-*) want=66 && grep -q '^DEADLOCK' "$file" || code="$code, not stuck" ;;
    esac
    case $name in stuck-*) ;; *) grep -q '^done' "$file.output" || code="$code, not done" ;; esac
    if [ "$code" != "$want" ]; then
        echo "FAILED: $name, round $round: exit $code, not $want"
        cat "$file.output" "$file"
        echo "--- once more, in detail"
        limit $race --framework --verbose $options obj/cases/Cases.dll "$name" 2>&1 | grep -v ' methods, '
        exit 1
    fi
}
export -f check

names=$(dotnet obj/cases/Cases.dll | tr -d '\r')
processors=$(getconf _NPROCESSORS_ONLN 2>/dev/null || nproc)
for round in $(seq "$times"); do for name in $names; do echo "$name $round"; done; done |
    xargs -P "$((processors / 2 + 1))" -n 2 bash -c 'check "$@"' _ || exit 1

# Both sides of a race show the whole stack.
for frame in InnerFrame MiddleFrame OuterFrame Together StartCallback; do
    [ "$(grep -c "\.$frame" "$out/racy-stackalloc.1")" -ge 2 ] || { echo "FAILED: no $frame"; cat "$out/racy-stackalloc.1"; exit 1; }
done

# Files of .NET are told from the program's by their folder.
$race --verbose obj/cases/Cases.dll clean-shared-framework 2>&1 | grep -q 'netstandard (framework)' ||
    { echo "FAILED: netstandard isn't seen as part of .NET"; exit 1; }

# Wait asks for a lock too, though it doesn't look like it.
grep -q 'calls Monitor.Wait on lock' "$out/deadlock-wait.1" || { echo "FAILED: Wait isn't named"; cat "$out/deadlock-wait.1"; exit 1; }

# Hiding a race that is known, and a program that fails by itself.
echo '*Racy.Field*   # known' >"$out/suppressions"
$race --suppress "$out/suppressions" obj/cases/Cases.dll racy-field >/dev/null 2>&1 || { echo "FAILED: --suppress"; exit 1; }
$race obj/cases/Cases.dll no-such-case >/dev/null 2>&1
case $? in 0 | 66) false ;; esac || { echo "FAILED: the program's own exit code"; exit 1; }
# The report names the field and the line of both sides.
[ "$(grep -c 'Box.Value by thread' "$out/racy-field.1")" -ge 2 ] && grep -q 'Program.cs:[0-9]' "$out/racy-field.1" ||
    { echo "FAILED: what the report says"; cat "$out/racy-field.1"; exit 1; }
echo "$(echo "$names" | wc -l) cases passed, $times times each"
