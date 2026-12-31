#!/usr/bin/env bash
# Installs the packages from pack.sh as a user would, and runs the cases with
# what was installed. Then runs the rest of the arguments under it, if any.
set -euo pipefail
times=$1
shift
start=$PWD
cd "$(dirname "${BASH_SOURCE[0]}")/.."
folder=$(mktemp -d)
packages=$PWD/bin/packages
command -v cygpath >/dev/null && packages=$(cygpath -w "$packages")
printf '<configuration><packageSources><clear /><add key="local" value="%s" /></packageSources></configuration>' "$packages" >"$folder/nuget.config"
# A cache of its own, or an older package of the same version could be used.
NUGET_PACKAGES=$folder/cache dotnet tool install dotnet-race --prerelease --tool-path "$folder/tool" --configfile "$folder/nuget.config"
export PATH=$folder/tool:$PATH RACE=dotnet-race
tests/run.sh "$times"
dotnet race obj/cases/Cases.dll clean-lock # as a command of dotnet
cd "$start"
[ $# = 0 ] || dotnet race "$@"
