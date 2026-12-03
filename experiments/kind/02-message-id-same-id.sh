#!/usr/bin/env bash
# Experiment 2: IdempotentByMessageId, each payment sent twice with the SAME MessageId.
# Both copies and every redelivery carry the same key, so the database lets one through.
# Expected: consistent.
set -euo pipefail
cd "$(dirname "$0")/../.."
source experiments/kind/lib.sh

run_experiment IdempotentByMessageId duplicate-same-message-id 10 true
