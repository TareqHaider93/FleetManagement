# The checker runs `make install` and `make test` on a fresh clone.
# Every target works through Docker, so the only prerequisite is Docker.

COMPOSE := docker compose

.PHONY: help install build up down reset migrate seed test test-unit test-api coverage lint openapi clean

help: ## Show this help
	@grep -E '^[a-zA-Z_-]+:.*?## .*$$' $(MAKEFILE_LIST) | awk 'BEGIN {FS = ":.*?## "}; {printf "  \033[36m%-14s\033[0m %s\n", $$1, $$2}'

install: ## Install dependencies (restore NuGet packages)
	$(COMPOSE) build --no-cache api test
	$(COMPOSE) run --rm api dotnet restore
	$(COMPOSE) run --rm test dotnet restore FleetManagement.slnx

build: ## Build the API image
	$(COMPOSE) build api

up: ## Start the API and the database, and wait until the API answers
	$(COMPOSE) up -d --wait
	@echo "API on http://localhost:8080 - Swagger on http://localhost:8080/swagger"

down: ## Stop the containers, keeping the database volume
	$(COMPOSE) down

reset: ## Stop the containers and delete the database volume
	$(COMPOSE) down -v

migrate: ## Apply database migrations
	$(COMPOSE) run --rm api dotnet ef database update --project src/api/FleetManagement

seed: ## Load the seed data
	$(COMPOSE) run --rm api dotnet run --project src/api/FleetManagement -- seed

test: ## Run every test - the one command the checker runs
	$(COMPOSE) run --rm test

test-unit: ## Run the unit tests only
	$(COMPOSE) run --rm test dotnet test src/tests/FleetManagement.Tests

test-api: ## Run the API tests only
	$(COMPOSE) run --rm test dotnet test src/tests/FleetManagement.Api.Tests

coverage: ## Run the tests and write a coverage report
	$(COMPOSE) run --rm test dotnet test FleetManagement.slnx --collect:"XPlat Code Coverage" --settings coverlet.runsettings --results-directory coverage

lint: ## Run the linter
	$(COMPOSE) run --rm test dotnet build FleetManagement.slnx --warnaserror

openapi: ## Regenerate the committed OpenAPI document
	$(COMPOSE) run --rm api dotnet run --project src/api/FleetManagement -- openapi

clean: ## Remove build output and containers
	$(COMPOSE) down -v --remove-orphans
	find . -type d \( -name bin -o -name obj -o -name TestResults \) -prune -exec rm -rf {} +
