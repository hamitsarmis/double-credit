# Shared by the Kubernetes experiment scripts. Source it, then call run_experiment.
# Requires: kubectl, curl, a running cluster with the images loaded (see `make kind-up`).
#
# Every kubectl call names its context explicitly, so a script can never act on whichever
# cluster happens to be "current" (it matters once an AKS context exists next to kind).

CONTEXT=${KUBE_CONTEXT:-kind-double-credit}
OVERLAY=${OVERLAY:-k8s/overlays/local}
API=${API_URL:-http://127.0.0.1:28080}
NS=double-credit

k() { kubectl --context "$CONTEXT" --namespace "$NS" "$@"; }

credit_rows() { curl -fsS "$API/verify" | sed -E 's/.*"creditRows":([0-9]+).*/\1/'; }

# Called by experiment 5 while messages are in flight.
delete_one_ledger_pod() {
  sleep 5
  local pod; pod=$(k get pods -l app=ledger -o jsonpath='{.items[0].metadata.name}')
  echo "== Deleting $pod while it is holding messages"
  k delete pod "$pod" --wait=false
}

# run_experiment <handler> <producer-mode> <payments> <expected "consistent"> [function to run mid-flight]
run_experiment() {
  local handler=$1 mode=$2 count=$3 expected=$4 midflight=${5:-}
  local delay=15

  echo "== Experiment: handler=$handler producer=$mode payments=$count ledger-replicas=3 (context $CONTEXT)"

  # Clean start: delete everything, including the database volume and the queue contents.
  echo "== Clean start"
  k delete -k "$OVERLAY" --ignore-not-found --wait=true >/dev/null
  k apply -k "$OVERLAY" >/dev/null

  # Choose the handler: change the ConfigMap, then restart the pods so they read it.
  k patch configmap ledger-config --type merge -p "{\"data\":{\"Ledger__Handler\":\"$handler\"}}" >/dev/null
  k patch configmap producer-config --type merge \
    -p "{\"data\":{\"Producer__Mode\":\"$mode\",\"Producer__Count\":\"$count\"}}" >/dev/null
  k rollout restart deployment/ledger >/dev/null

  echo "== Waiting for the workloads"
  k rollout status statefulset/sql --timeout=300s >/dev/null && echo "  ready: sql"
  k rollout status deployment/servicebus-emulator --timeout=300s >/dev/null && echo "  ready: servicebus-emulator"
  k rollout status deployment/api --timeout=300s >/dev/null && echo "  ready: api (schema migrated)"
  k rollout status deployment/ledger --timeout=300s >/dev/null && echo "  ready: ledger x3"

  echo "== Sending (Job producer)"
  k apply -k "$OVERLAY/producer-job" >/dev/null
  k wait --for=condition=complete job/producer --timeout=180s >/dev/null
  k logs job/producer | grep -E "Sent [0-9]+ payments" || true

  if [[ -n $midflight ]]; then "$midflight"; fi

  # Done = every payment has at least one credit AND nothing new has been written for two
  # processing delays.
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
