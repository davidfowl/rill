#!/usr/bin/env bash
# Tests the detector's C++ without .NET, with the compiler's checks for memory errors
# and undefined behavior. Set SANITIZE= to leave those out. Needs what build.sh does.
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
. native/flags.sh
sanitize=${SANITIZE--fsanitize=address,undefined -fno-sanitize=alignment -fno-sanitize-recover=all}
out=$(mktemp -d)
compile() # <object> <source>
{
    # shellcheck disable=SC2086
    ${CXX:-clang++} $flags $sanitize -O1 -g -c "$2" -o "$1"
}
pids=()
for file in native/*.cpp tests/native/*.cpp; do
    compile "$out/$(basename "$file" .cpp).o" "$file" & pids+=($!)
done
for pid in "${pids[@]}"; do wait "$pid"; done

# What a test needs, and no more.
detector="detector stacks locks lock_order semaphores stuck platform_unix"
link() # <test> <file>...
{
    local name=$1 objects=()
    shift
    for file in "$name" "$@"; do objects+=("$out/$file.o"); done
    # shellcheck disable=SC2086
    ${CXX:-clang++} $sanitize "${objects[@]}" -o "$out/$name" -lpthread
}
# shellcheck disable=SC2086
link hooks $detector
link parsing il signatures metadata emit edges

export out ASAN_OPTIONS=detect_leaks=0 UBSAN_OPTIONS=print_stacktrace=1
check() { "$out/$1" "$2" >"$out/$1.$2.log" 2>&1 || { echo "FAILED: $1 $2: exit $?"; head -40 "$out/$1.$2.log"; exit 1; }; }
export -f check
count=0
for name in hooks parsing; do
    tests=$("$out/$name")
    echo "$tests" | xargs -P "$(getconf _NPROCESSORS_ONLN)" -I{} bash -c "check $name {}" || exit 1
    count=$((count + $(echo "$tests" | wc -l)))
done
echo "$count tests of the C++ passed"
