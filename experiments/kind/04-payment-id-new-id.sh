#!/usr/bin/env bash
# Experiment 4: IdempotentByPaymentId, same producer mode as experiment 3.
# Keyed on the business identity of the work, so the number of messages no longer matters.
# Expected: consistent.
set -euo pipefail
cd "$(dirname "$0")/../.."
source experiments/kind/lib.sh

run_experiment IdempotentByPaymentId duplicate-new-message-id 10 true
