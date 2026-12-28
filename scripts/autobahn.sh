#!/usr/bin/env bash
# Run from Linux with Docker host networking. Only the client runs in Docker.
set -euo pipefail
cd "$(dirname "$0")/.."
image=crossbario/autobahn-testsuite@sha256:519915fb568b04c9383f70a1c405ae3ff44ab9e35835b085239c258b6fac3074
mkdir -p artifacts
out=$(mktemp -d artifacts/autobahn.XXXXXXXX)
echo "Reports in $out"
coproc SERVER { dotnet samples/Rill.WebSockets/bin/Release/net10.0/Rill.WebSockets.dll 0 2>"$out/server.log"; }
pid=$SERVER_PID
stop() {
  if [[ -n ${SERVER[1]:-} ]]; then echo >&"${SERVER[1]}"; fi
  wait "$pid"
}
trap stop EXIT
read -r info <&"${SERVER[0]}"
[[ $info =~ 127\.0\.0\.1:([0-9]+)\. ]]
port=${BASH_REMATCH[1]}
cat >"$out/client.json" <<EOF
{
  "outdir": "/tmp/results",
  "servers": [{"agent": "Rill", "url": "ws://127.0.0.1:$port/echo"}],
  "cases": ["*"], "exclude-cases": [], "exclude-agent-cases": {}
}
EOF
docker run --rm -i --network host --cap-drop ALL -e PYTHONUNBUFFERED=1 "$image" \
  sh -ec 'cat >/tmp/client.json; wstest --mode fuzzingclient --spec /tmp/client.json >&2; cat /tmp/results/index.json' \
  <"$out/client.json" >"$out/index.json" 2>"$out/client.log" || { tail -20 "$out/client.log"; exit 1; }
trap - EXIT
stop
node scripts/autobahn-report.mjs "$out"
