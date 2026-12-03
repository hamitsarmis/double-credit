#!/usr/bin/env bash
# Tags the locally built images with the registry name and git commit, and pushes them.
# Expects `az acr login` to have been done (the Makefile does it) and azure.env to exist.
set -euo pipefail
cd "$(dirname "$0")/.."

source k8s/overlays/aks/azure.env

docker tag double-credit-api:local "$API_IMAGE"
docker tag double-credit-ledger:local "$LEDGER_IMAGE"
docker tag double-credit-producer:local "$PRODUCER_IMAGE"

docker push "$API_IMAGE"
docker push "$LEDGER_IMAGE"
docker push "$PRODUCER_IMAGE"
