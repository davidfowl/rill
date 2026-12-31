#!/bin/sh
# Builds, packs and tests inside a container with nothing installed. CI uses an
# old Linux, so that the package runs on that and everything newer, and Alpine,
# which has another C library. What's packed stays in bin/packages.
set -eu
cd "$(dirname "$0")/../../.."
if [ -f /etc/alpine-release ]; then
    apk add -q bash build-base clang curl git icu-libs zlib-dev
else
    dnf install -q -y clang curl diffutils findutils git procps-ng which zlib-devel \
        https://dl.fedoraproject.org/pub/epel/epel-release-latest-8.noarch.rpm
    dnf install -q -y --enablerepo=powertools gcc-toolset-13-gcc-c++ gcc-toolset-13-libstdc++-devel libstdc++-static
fi
git config --global --add safe.directory '*'
export DOTNET_ROOT=/usr/share/dotnet DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1
export PATH=$DOTNET_ROOT:$PATH
if ! command -v dotnet >/dev/null; then
    curl -fsSL https://dot.net/v1/dotnet-install.sh | bash -s -- --channel 11.0 --install-dir "$DOTNET_ROOT"
fi
tools/race/pack.sh
tools/race/tests/package.sh "${1:-3}"
