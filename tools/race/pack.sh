#!/usr/bin/env bash
# Builds the tool package for this machine, with the program as native code,
# and the small package that picks one for each platform. Both go to
# tools/race/bin/packages. Build on the oldest system it should run on.
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")"
./build.sh
rid=$(dotnet --info | tr -d '\r' | sed -n 's/^ *RID: *//p' | head -1)
mkdir -p bin/packages
dotnet pack cli -c Release -r "$rid" -o bin/packages --nologo -v q
dotnet pack cli -c Release -o bin/packages --nologo -v q
ls bin/packages
