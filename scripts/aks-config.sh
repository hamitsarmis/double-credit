#!/usr/bin/env bash
# Reads the Terraform outputs and writes the git-ignored files that k8s/overlays/aks needs.
# Run after `terraform apply`, and again whenever the image tag (= git commit) changes.
set -euo pipefail
cd "$(dirname "$0")/.."

out() { terraform -chdir=infra output -raw "$1"; }

tag=${IMAGE_TAG:-$(git rev-parse --short HEAD)}
acr=$(out acr_login_server)

umask 077

{
  echo "AZURE_CLIENT_ID=$(out workload_identity_client_id)"
  echo "SERVICEBUS_FQDN=$(out servicebus_fqdn)"
  echo "API_IMAGE=$acr/double-credit-api:$tag"
  echo "LEDGER_IMAGE=$acr/double-credit-ledger:$tag"
  echo "PRODUCER_IMAGE=$acr/double-credit-producer:$tag"
} > k8s/overlays/aks/azure.env
cp k8s/overlays/aks/azure.env k8s/overlays/aks/producer-job/azure.env

{
  echo "ConnectionStrings__Ledger=$(out sql_connection_string)"
  echo "APPLICATIONINSIGHTS_CONNECTION_STRING=$(out application_insights_connection_string)"
} > k8s/overlays/aks/secrets.env

echo "Wrote k8s/overlays/aks/azure.env and secrets.env for image tag $tag"
