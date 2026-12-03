#!/usr/bin/env bash
# Experiment 5: as experiment 4, and one ledger pod is deleted while it holds messages.
# Its messages are abandoned on shutdown (or their locks expire) and another pod takes them.
# Expected: consistent, and nothing lost (creditRows == paymentsSent).
set -euo pipefail
cd "$(dirname "$0")/../.."
source experiments/kind/lib.sh

run_experiment IdempotentByPaymentId duplicate-new-message-id 10 true delete_one_ledger_pod
