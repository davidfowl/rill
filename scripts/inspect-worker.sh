#!/usr/bin/env bash
# Linux JIT diagnostic. The fixture uses two real TCP sessions and no
# artificial work in the transport. Attach only to the child started here.
set -euo pipefail
cd "$(dirname "$0")/.."
[[ $(uname -s) == Linux ]]
command -v dotnet-stack >/dev/null
command -v ss >/dev/null
app=tests/Rill.Tests/bin/Release/net11.0/Rill.Tests.dll
[[ -f $app ]] || { echo 'Build tests/Rill.Tests in Release first.' >&2; exit 1; }
mkdir -p artifacts
out=$(mktemp -d artifacts/worker-stall.XXXXXXXX)
coproc FIXTURE { exec dotnet "$app" --inspect-worker; }
pid=$FIXTURE_PID
exec {input}>&"${FIXTURE[1]}" {output}<&"${FIXTURE[0]}"
resume() { printf '\n' >&"$input"; }
trap resume EXIT
until [[ ${line:-} == "paused pid=$pid port="* ]]; do
  read -r -t 10 line <&"$output"
  echo "$line"
done
port=${line##*=}
[[ $port =~ ^[0-9]+$ ]]
ss -tnH state established "( sport = :$port )" > "$out/sockets.txt"
awk '{print "recv_queue=" $1 " send_queue=" $2; queued+=$1}
     END {if (NR!=2 || queued!=22) exit 1}' "$out/sockets.txt"
for file in /proc/"$pid"/task/*/comm; do
  if read -r name < "$file" && [[ $name == 'Rill 0' ]]; then
    tid=${file%/*}
    tid=${tid##*/}
    break
  fi
done
printf 'Rill 0 tid=%d hex=0x%X\n' "$tid" "$tid"
timeout 20 dotnet-stack report --process-id "$pid" > "$out/stacks.txt"
trap - EXIT
resume
cat <&"$output"
wait "$pid"
echo "Saved stacks in $out/stacks.txt"
awk -v id="$(printf '0x%X' "$tid")" '
  /^Thread / {worker=toupper($2)=="(" toupper(id) "):"}
  worker && /BlockTimer/ {print; found=1}
  END {if (!found) exit 1}' "$out/stacks.txt"
