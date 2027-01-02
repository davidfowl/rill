#!/usr/bin/env bash
# Builds the detector for this machine into tools/race/bin. Needs clang, git
# and the .NET SDK, and on Windows also Visual Studio's C++ tools and Git Bash.
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")"
. native/flags.sh

mkdir -p obj bin
pids=()
objects=()
for file in native/*.cpp; do
    object=obj/$(basename "$file" .cpp).o
    objects+=("$object")
    # shellcheck disable=SC2086
    ${CXX:-clang++} $flags -c "$file" -o "$object" & pids+=($!)
done
for pid in "${pids[@]}"; do wait "$pid"; done
# shellcheck disable=SC2086
MSYS2_ARG_CONV_EXCL='*' ${CXX:-clang++} $target -shared -o bin/$library "${objects[@]}" $link
dotnet build cli -c Release -o bin --nologo -v q
