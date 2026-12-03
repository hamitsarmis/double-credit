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
.PHONY: up down logs exp-01

up: ## Start the local system (SQL Server, Service Bus emulator, dashboard, api, 3 ledgers)
	docker compose up --detach --build
	@echo "Api:       http://localhost:18080/verify"
	@echo "Dashboard: http://localhost:18888"

down: ## Stop the local system and delete its data
	docker compose --profile tools down --volumes --remove-orphans

logs: ## Follow the ledger replicas' logs
	docker compose logs --follow ledger

exp-01: ## Experiment 1: naive handler, expect consistent=false
	./experiments/01-naive.sh
