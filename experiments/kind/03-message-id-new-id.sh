#!/usr/bin/env bash
# Experiment 3: IdempotentByMessageId, each payment sent twice with a NEW MessageId.
# The handler is idempotent per message, but these are two different messages for one payment.
# Expected: inconsistent. The fix was keyed on the wrong thing.
set -euo pipefail
cd "$(dirname "$0")/../.."
source experiments/kind/lib.sh

run_experiment IdempotentByMessageId duplicate-new-message-id 10 false
