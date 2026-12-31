#!/usr/bin/env bash
# Checks that programs of random IL do the same with and without the detector, which rewrites
# them: rewrite.sh <programs> <first seed> <methods in each>. Nothing is reported either, as
# they have one thread. Needs build.sh first. RACE and FRAMEWORK are as in run.sh.
set -uo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
programs=${1:-20} first=${2:-1} methods=${3:-150}
make=obj/rewrite
dotnet build tests/Rewrite -c Release -o $make --nologo -v q >/dev/null || exit 1
framework=${FRAMEWORK:-net11.0} version=${FRAMEWORK:-net11.0}
version=${version#net}
out=$(mktemp -d)
race=${RACE:-dotnet bin/race.dll}
export out race make methods version framework

check()
{
    local seed=$1 dir=$out/$1 options= tiers=1
    mkdir "$dir"
    dotnet $make/Rewrite.dll "$seed" "$methods" "${version%.*}" "$dir/program.dll" || { echo "FAILED: $seed can't be made"; exit 1; }
    echo "{\"runtimeOptions\":{\"tfm\":\"$framework\",\"framework\":{\"name\":\"Microsoft.NETCore.App\",\"version\":\"$version.0\"}}}" >"$dir/program.runtimeconfig.json"
    # In turn as usual, all optimized, and with collections and delays all the time.
    [ $((seed % 3)) = 1 ] && tiers=0
    [ $((seed % 3)) = 2 ] && options=--delay=5 && export DOTNET_GCgen0size=0x10000
    export DOTNET_TieredCompilation=$tiers
    dotnet "$dir/program.dll" >"$dir/without" 2>&1
    local code=$?
    # There are programs that .NET's own compiler crashes on, such as 504.
    [ $code -ge 128 ] && { echo "$seed crashes .NET without the detector, so it's left out"; return; }
    [ $code = 0 ] || { echo "FAILED: $seed doesn't run by itself"; tail "$dir/without"; exit 1; }
    grep -q 'InvalidProgram\|BadImage' "$dir/without" && { echo "FAILED: $seed isn't valid"; exit 1; }
    $race $options "$dir/program.dll" >"$dir/with" 2>"$dir/reports"
    code=$?
    if [ $code = 0 ] && [ ! -s "$dir/reports" ] && ! cmp -s "$dir/without" "$dir/with"; then
        # .NET's optimizer has mistakes of its own, and different code hits different ones. One
        # in the rewriting is there without the optimizer too.
        export DOTNET_JITMinOpts=1
        dotnet "$dir/program.dll" >"$dir/without" 2>&1
        $race $options "$dir/program.dll" >"$dir/with" 2>"$dir/reports"
        code=$?
        cmp -s "$dir/without" "$dir/with" && echo "$seed differs only when .NET optimizes it"
    fi
    if [ $code != 0 ] || [ -s "$dir/reports" ] || ! cmp -s "$dir/without" "$dir/with"; then
        echo "FAILED: $seed: exit $code. Without the detector, and with it, in $dir:"
        diff "$dir/without" "$dir/with" | head -20
        head -40 "$dir/reports"
        exit 1
    fi
    rm "$dir/program.dll"
}
export -f check

processors=$(getconf _NPROCESSORS_ONLN 2>/dev/null || nproc)
seq "$first" $((first + programs - 1)) | xargs -P "$processors" -I{} bash -c 'check {}' || exit 1
echo "$programs programs of random IL, $methods methods each, do the same under the detector${FRAMEWORK:+, on $FRAMEWORK}"
