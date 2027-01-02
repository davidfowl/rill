#!/usr/bin/env bash
# Runs every case under the detector. A racy one and one that can deadlock
# must be reported, and a clean one must not. Repeat with: run.sh <times>. Needs build.sh first.
# Set RACE to a command to test that instead, as package.sh does, and FRAMEWORK to
# net8.0 and so on for another version of .NET.
set -uo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
times=${1:-3}
cases=obj/cases${FRAMEWORK:-}
dotnet build tests/Cases -c Release -o "$cases" --nologo -v q || exit 1
out=$(mktemp -d)
race=${RACE:-dotnet bin/race.dll}
export out race cases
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
    limit $race $options $cases/Cases.dll "$name" >"$file.output" 2>"$file" # apart, or one can end up inside the other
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
        limit $race --framework --verbose $options $cases/Cases.dll "$name" 2>&1 | grep -v ' methods, '
        exit 1
    fi
}
export -f check

names=$(dotnet $cases/Cases.dll | tr -d '\r')
processors=$(getconf _NPROCESSORS_ONLN 2>/dev/null || nproc)
for round in $(seq "$times"); do for name in $names; do echo "$name $round"; done; done | grep -v '^clean-many-threads ' |
    xargs -P "$((processors / 2 + 1))" -n 2 bash -c 'check "$@"' _ || exit 1
# By itself, as macOS has a limit on the threads of all programs together. There,
# .NET ends with a stack overflow, without the detector too.
for round in $(seq "$times"); do check clean-many-threads "$round"; done

# Both sides of a race show the whole stack.
for frame in InnerFrame MiddleFrame OuterFrame Together StartCallback; do
    [ "$(grep -c "\.$frame" "$out/racy-stackalloc.1")" -ge 2 ] || { echo "FAILED: no $frame"; cat "$out/racy-stackalloc.1"; exit 1; }
done

# Only the reference is a race, and not what it leads to.
[ "$(grep -c 'WARNING: DATA RACE' "$out/racy-reference.1")" = 1 ] || { echo "FAILED: more than the reference"; cat "$out/racy-reference.1"; exit 1; }

# Files of .NET are told from the program's by their folder.
$race --verbose $cases/Cases.dll clean-shared-framework 2>&1 | grep -q 'netstandard (framework)' ||
    { echo "FAILED: netstandard isn't seen as part of .NET"; exit 1; }

# Wait asks for a lock too, though it doesn't look like it.
grep -q 'calls Monitor.Wait on lock' "$out/deadlock-wait.1" || { echo "FAILED: Wait isn't named"; cat "$out/deadlock-wait.1"; exit 1; }

# What the locks are called, whichever is first, and whether it owns up to its limits.
expect() { grep -qF "$2" "$out/$1.1" || { echo "FAILED: $1 doesn't say: $2"; cat "$out/$1.1"; exit 1; }; }
for name in ' is Names.gate' ' is Names.Modern' ' is an element of Names.stripes' ' is Names.Root' ' is an array' ' is an object of type Names' \
    ' is typeof(Names)' ' is an object of type System.Collections.Generic.List`1' ' (this)' ' (wanted)' ' (mine)' ' (kept)'; do
    expect deadlock-names "$name"
done
# It can't know what `first ? gate : stripes[0]` is, so the names are there for one report only.
for name in ' is Names.gate' ' is an element of Names.stripes'; do
    [ "$(grep -cF "$name" "$out/deadlock-names.1")" = 1 ] || { echo "FAILED: a wrong name"; cat "$out/deadlock-names.1"; exit 1; }
done
expect stuck-task-chain 'runs a task that task '
expect stuck-task-wait 'and is waiting for task '
expect stuck-task-self 'this thread is waiting for itself'
expect stuck-join 'to end:'
expect deadlock-limit-held 'may be missed: a thread held more than 32 locks'
expect deadlock-limit-orders 'may be missed: there were more than 262,144 orders'
expect racy-limit-stacks 'may be missed: there were too many different stacks'
missed=4
if grep -q 'threads, as this system allows no more' "$out/clean-many-threads.1.output"; then missed=3 # macOS
else expect clean-many-threads 'may be missed: more than 2,048 threads ran at once'; fi
[ "$(cat "$out"/*.1 | grep -c 'may be missed')" = $missed ] || { echo "FAILED: a limit that wasn't hit"; grep 'may be missed' "$out"/*.1; exit 1; }

# Every lock that the framework took was seen to be let go of. One that wasn't hides deadlocks and makes them up.
for name in clean-tasks clean-concurrent deadlock-after-waits; do
    $race --verbose $cases/Cases.dll $name 2>&1 | grep 'still held' && { echo "FAILED: $name leaves locks behind"; exit 1; }
done

# What was unloaded before the report still has its names.
expect racy-unloaded 'Box.Value by thread'
expect racy-unloaded 'Extremes.RaceInCopy'
expect deadlock-unloaded 'Extremes.OrderInCopy'
# Settings that make no sense are as if they weren't there.
for value in -1 0 x 99999999999999999999; do
    RACE_SHADOW_MB=$value RACE_DELAY=$value limit $race $cases/Cases.dll clean-lock >/dev/null 2>&1 || { echo "FAILED: RACE_SHADOW_MB=$value"; exit 1; }
done

# Hiding a race that is known, and a program that fails by itself.
echo '*Racy.Field*   # known' >"$out/suppressions"
$race --suppress "$out/suppressions" $cases/Cases.dll racy-field >/dev/null 2>&1 || { echo "FAILED: --suppress"; exit 1; }
echo 'Names.*' >"$out/locks"
$race --suppress "$out/locks" $cases/Cases.dll deadlock-names >/dev/null 2>&1 || { echo "FAILED: --suppress for locks"; exit 1; }
$race $cases/Cases.dll no-such-case >/dev/null 2>&1
case $? in 0 | 66) false ;; esac || { echo "FAILED: the program's own exit code"; exit 1; }
# The report names the field and the line of both sides.
[ "$(grep -c 'Box.Value by thread' "$out/racy-field.1")" -ge 2 ] && grep -q 'Program.cs:[0-9]' "$out/racy-field.1" ||
    { echo "FAILED: what the report says"; cat "$out/racy-field.1"; exit 1; }
echo "$(echo "$names" | wc -l) cases passed, $times times each${FRAMEWORK:+, on $FRAMEWORK}"
