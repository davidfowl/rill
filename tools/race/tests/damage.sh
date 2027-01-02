#!/usr/bin/env bash
# Damages the signatures in a program at random, and checks that it runs under the detector
# if it does without: damage.sh <programs> <first seed>. Needs build.sh first, and run.sh,
# which builds the program. RACE and FRAMEWORK are as in run.sh.
set -uo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
programs=${1:-40} first=${2:-1}
cases=obj/cases${FRAMEWORK:-}
make=obj/rewrite
dotnet build tests/Rewrite -c Release -o $make --nologo -v q >/dev/null || exit 1
out=$(mktemp -d)
race=${RACE:-dotnet bin/race.dll}
export out race make cases

check()
{
    local seed=$1 dir=$out/$1 names=(clean-shapes clean-lock clean-hashtable clean-synchronized)
    local name=${names[$((seed % 4))]}
    mkdir "$dir"
    dotnet $make/Rewrite.dll damage "$seed" $cases/Cases.dll "$dir/Cases.dll" || { echo "FAILED: $seed can't be made"; exit 1; }
    cp $cases/Cases.runtimeconfig.json "$dir"
    dotnet "$dir/Cases.dll" $name >"$dir/without" 2>&1 || { echo "doesn't run"; return; }
    $race "$dir/Cases.dll" $name >"$dir/with" 2>"$dir/reports"
    local code=$?
    # With types that aren't what they were, a report can be right.
    if [ $code != 0 ] && [ $code != 66 ] || ! cmp -s "$dir/without" "$dir/with"; then
        echo "FAILED: $seed, $name: exit $code. In $dir:"
        head -20 "$dir/with" "$dir/reports"
        exit 1
    fi
    echo "runs"
    rm "$dir/Cases.dll"
}
export -f check

processors=$(getconf _NPROCESSORS_ONLN 2>/dev/null || nproc)
results=$(seq "$first" $((first + programs - 1)) | xargs -P "$processors" -I{} bash -c 'check {} 2>/dev/null' 2>/dev/null) || { echo "$results" | grep -v "^runs$\|^doesn't run$"; exit 1; }
echo "$(grep -c '^runs$' <<<"$results") of $programs damaged programs run, and do the same under the detector${FRAMEWORK:+, on $FRAMEWORK}"
