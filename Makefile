# Commands for this repo. Each phase adds its own targets here.
# Run `make` or `make help` to list them.

.DEFAULT_GOAL := help
.PHONY: help build test test-concurrency clean

help: ## List the available targets
	@grep -E "^[a-z0-9-]+:.*## " $(MAKEFILE_LIST) | awk -F ":.*## " '{printf "  %-18s %s\n", $$1, $$2}'

build: ## Build the whole solution
	dotnet build

test: ## Run all tests (needs Docker: starts a SQL Server container)
	dotnet test

test-concurrency: ## Run only the tests where two deliveries overlap
	dotnet test --filter "DisplayName~overlap" --logger "console;verbosity=normal"

clean: ## Remove build output
	dotnet clean

# ---- Phase 1: Docker Compose (needs a .env file, see .env.example) ----
.PHONY: compose-up compose-down compose-logs exp-01

compose-up: ## Start the local system (SQL Server, Service Bus emulator, dashboard, api, 3 ledgers)
	docker compose up --detach --build
	@echo "Api:       http://localhost:18080/verify"
	@echo "Dashboard: http://localhost:18888"

compose-down: ## Stop the local system and delete its data
	docker compose --profile tools down --volumes --remove-orphans

compose-logs: ## Follow the ledger replicas' logs
	docker compose logs --follow ledger

exp-01: ## Experiment 1 on Docker Compose: naive handler, expect consistent=false
	./experiments/01-naive.sh

# ---- Phase 2: local Kubernetes with kind ----
.PHONY: k8s-secrets kind-up kind-load kind-down exp-k8s

KIND_CLUSTER := double-credit
KCTL := kubectl --context kind-$(KIND_CLUSTER)

k8s-secrets: ## Write k8s/overlays/local/secrets.env from .env (git-ignored)
	@. ./.env && umask 077 && printf '%s\n' \
	  "ACCEPT_EULA=$$ACCEPT_EULA" \
	  "MSSQL_SA_PASSWORD=$$MSSQL_SA_PASSWORD" \
	  "ConnectionStrings__Ledger=Server=sql;Database=ledger;User Id=sa;Password=$$MSSQL_SA_PASSWORD;TrustServerCertificate=True" \
	  "ConnectionStrings__ServiceBus=Endpoint=sb://servicebus-emulator;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;UseDevelopmentEmulator=true;" \
	  > k8s/overlays/local/secrets.env && echo "Wrote k8s/overlays/local/secrets.env"

kind-load: ## Build the three images and copy them into the kind node
	docker compose --profile tools build
	kind load docker-image --name $(KIND_CLUSTER) double-credit-api:local double-credit-ledger:local double-credit-producer:local

kind-up: k8s-secrets ## Create the kind cluster, load images, deploy the local overlay
	kind get clusters | grep -qx $(KIND_CLUSTER) || kind create cluster --config k8s/kind-cluster.yaml
	$(MAKE) kind-load
	$(KCTL) apply -k k8s/overlays/local
	@echo "Api:       http://localhost:28080/verify"
	@echo "Dashboard: http://localhost:28888"

kind-down: ## Delete the kind cluster and everything in it
	kind delete cluster --name $(KIND_CLUSTER)

exp-k8s: ## Run experiments 1-5 on the kind cluster, one after the other
	@for s in experiments/kind/0*.sh; do ./$$s || exit 1; echo; done

# ---- Phase 3: Azure (needs infra/terraform.tfvars, see infra/example.tfvars) ----
.PHONY: up down aks-config aks-credentials aks-push aks-deploy aks-stop aks-start

TF := terraform -chdir=infra
AKS_CONTEXT := aks-doublecredit
tf-out = $(shell $(TF) output -raw $(1))

up: ## Create everything in Azure, push images, deploy. COSTS MONEY until `make down`
	$(TF) init
	$(TF) apply
	$(MAKE) aks-credentials aks-push aks-deploy

down: ## Destroy everything in Azure (terraform destroy)
	$(TF) destroy

aks-config: ## Write the git-ignored env files for the aks overlay from Terraform outputs
	./scripts/aks-config.sh

aks-credentials: ## Add the AKS cluster to ~/.kube/config as context aks-doublecredit
	az aks get-credentials --resource-group $(call tf-out,resource_group) --name $(call tf-out,aks_name) --context $(AKS_CONTEXT) --overwrite-existing

aks-push: aks-config ## Build the images and push them to the registry, tagged with the git commit
	docker compose --profile tools build
	az acr login --name $(call tf-out,acr_name)
	./scripts/aks-push.sh

aks-deploy: aks-config ## Apply the aks overlay
	kubectl --context $(AKS_CONTEXT) apply -k k8s/overlays/aks

aks-stop: ## Stop the cluster: no node charge while stopped (disks and registry still bill)
	az aks stop --resource-group $(call tf-out,resource_group) --name $(call tf-out,aks_name)

aks-start: ## Start a stopped cluster
	az aks start --resource-group $(call tf-out,resource_group) --name $(call tf-out,aks_name)
