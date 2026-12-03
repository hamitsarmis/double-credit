# Commands for this repo. Each phase adds its own targets here.
# Run `make` or `make help` to list them.

.DEFAULT_GOAL := help
.PHONY: help build test test-concurrency clean

help: ## List the available targets
	@grep -E "^[a-z-]+:.*## " $(MAKEFILE_LIST) | awk -F ":.*## " '{printf "  %-18s %s\n", $$1, $$2}'

build: ## Build the whole solution
	dotnet build

test: ## Run all tests (needs Docker: starts a SQL Server container)
	dotnet test

test-concurrency: ## Run only the tests where two deliveries overlap
	dotnet test --filter "DisplayName~overlap" --logger "console;verbosity=normal"

clean: ## Remove build output
	dotnet clean
