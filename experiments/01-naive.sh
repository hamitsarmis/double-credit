#!/usr/bin/env bash
# Experiment 1 (Docker Compose): the bug.
# Naive handler, 3 ledger replicas, every payment sent exactly once.
# Queue lock = 10 s, first delivery takes 15 s, lock renewal off: the lock expires while the
# first replica is still "working", the broker redelivers, and a second replica credits too.
# Expected: /verify reports consistent=false.
set -euo pipefail
cd "$(dirname "$0")/.."
source experiments/compose-lib.sh

run_experiment Naive normal 10 false
