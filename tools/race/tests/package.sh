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
cat >"$folder/nuget.config" <<END
<configuration>
  <packageSources>
    <clear />
    <add key="local" value="$packages" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="local"><package pattern="dotnet-race*" /></packageSource>
    <packageSource key="nuget.org"><package pattern="*" /></packageSource>
  </packageSourceMapping>
</configuration>
END
# A cache of its own, or an older package of the same version could be used.
NUGET_PACKAGES=$folder/cache dotnet tool install dotnet-race --prerelease --tool-path "$folder/tool" --configfile "$folder/nuget.config"
export PATH=$folder/tool:$PATH RACE=dotnet-race
[ -f "$folder/tool/dotnet-race.cmd" ] && RACE=dotnet-race.cmd # Windows, where Bash needs the whole name
tests/run.sh "$times"
tests/fuzz.sh 60 20
tests/rewrite.sh 12
tests/damage.sh 40
dotnet race obj/cases/Cases.dll clean-lock # as a command of dotnet
cd "$start"
[ $# = 0 ] || dotnet race "$@"
