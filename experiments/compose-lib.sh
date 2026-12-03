# Shared by the Docker Compose experiment scripts. Source it, then call run_experiment.
# Requires: docker (with compose), curl. Uses jq for pretty output when it is installed.

API=http://127.0.0.1:${API_PORT:-18080}
EMULATOR_HEALTH=http://127.0.0.1:5300/health

wait_for() { # wait_for <description> <url> <seconds>
  local deadline=$((SECONDS + $3))
  until curl -fsS -o /dev/null "$2" 2>/dev/null; do
    if ((SECONDS >= deadline)); then echo "Timed out waiting for $1 ($2)" >&2; return 1; fi
    sleep 2
  done
  echo "  ready: $1"
}

credit_rows() { curl -fsS "$API/verify" | sed -E 's/.*"creditRows":([0-9]+).*/\1/'; }

# run_experiment <handler> <producer-mode> <payments> <expected value of "consistent">
run_experiment() {
  local handler=$1 mode=$2 count=$3 expected=$4
  local delay=${LEDGER_DELAY_SECONDS:-15}

  [[ -f .env ]] || { echo "No .env file. Copy .env.example to .env and fill it in." >&2; return 1; }

  echo "== Experiment: handler=$handler producer=$mode payments=$count ledger-replicas=3"
  echo "== Clean start (this project's containers and database volume are removed)"
  docker compose --profile tools down --volumes --remove-orphans >/dev/null 2>&1 || true

  export LEDGER_HANDLER=$handler PRODUCER_MODE=$mode PRODUCER_COUNT=$count
  docker compose --profile tools build --quiet
  docker compose up --detach --quiet-pull 2>&1 | grep -iE "error|warn" || true

  wait_for "service bus emulator" "$EMULATOR_HEALTH" 180
  wait_for "api (schema migrated)" "$API/healthz/ready" 120

  echo "== Sending"
  docker compose run --rm --no-deps producer 2>&1 | grep -E "Sent [0-9]+ payments|[Ee]rror|[Ee]xception" || true

  # Done = every payment has at least one credit AND nothing new has been written for two
  # processing delays (a late duplicate lands one delay after the lock expired).
  echo "== Waiting for the ledger to go quiet"
  local last=-1 quiet_since=$SECONDS rows deadline=$((SECONDS + 300))
  while :; do
    rows=$(credit_rows)
    if [[ $rows != "$last" ]]; then last=$rows; quiet_since=$SECONDS; echo "  credit rows: $rows"; fi
    if ((rows >= count && SECONDS - quiet_since >= 2 * delay)); then break; fi
    if ((SECONDS >= deadline)); then echo "Gave up waiting after 300s" >&2; break; fi
    sleep 3
  done

  echo "== GET /verify"
  local report; report=$(curl -fsS "$API/verify")
  if command -v jq >/dev/null; then jq . <<<"$report"; else echo "$report"; fi

  if grep -q "\"consistent\":$expected" <<<"$report"; then
    echo "== Result: consistent=$expected, as expected."
  else
    echo "== Result: UNEXPECTED. Wanted consistent=$expected." >&2
    return 1
  fi
}
