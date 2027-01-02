#!/usr/bin/env bash
# Runs the cases and random programs on older versions of .NET: versions.sh <version>...
# Each has to be installed next to the SDK. Needs build.sh first.
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
for version in "${@:-net8.0 net9.0 net10.0}"; do
    for FRAMEWORK in $version; do
        export FRAMEWORK
        tests/run.sh 1
        tests/fuzz.sh 30 10
        tests/rewrite.sh 6
        tests/damage.sh 20
    done
done
