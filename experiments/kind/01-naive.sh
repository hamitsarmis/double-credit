#!/usr/bin/env bash
# Experiment 1: the bug. Naive handler, each payment sent once.
# The lock (10 s) expires during the first delivery's 15 s of "work"; the redelivery credits too.
# Expected: inconsistent.
set -euo pipefail
cd "$(dirname "$0")/../.."
source experiments/kind/lib.sh

run_experiment Naive normal 10 false
