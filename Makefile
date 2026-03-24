SHELL := /bin/bash

SPEC ?=

.PHONY: test-e2e test-e2e-artifacts demo demo-down test-demo

demo:
	docker compose -f docker-compose.demo.yml up --build

demo-down:
	docker compose -f docker-compose.demo.yml down -v

test-demo:
	./scripts/e2e/run-demo-suite.sh

test-e2e:
	@docker compose -f docker-compose.e2e.yml down -v --remove-orphans >/dev/null 2>&1 || true; \
		SPEC="$(SPEC)" docker compose -f docker-compose.e2e.yml up --build --abort-on-container-exit --exit-code-from e2e-runner e2e-runner; \
		status=$$?; \
		docker compose -f docker-compose.e2e.yml down -v --remove-orphans >/dev/null 2>&1 || true; \
		exit $$status

test-e2e-artifacts:
	@docker compose -f docker-compose.e2e.yml down -v --remove-orphans >/dev/null 2>&1 || true; \
		SPEC="$(SPEC)" docker compose -f docker-compose.e2e.yml up --build --abort-on-container-exit --exit-code-from e2e-runner e2e-runner; \
		status=$$?; \
		docker compose -f docker-compose.e2e.yml cp e2e-runner:/workspace/test-results ./test-results >/dev/null 2>&1 || true; \
		docker compose -f docker-compose.e2e.yml cp e2e-runner:/workspace/playwright-report ./playwright-report >/dev/null 2>&1 || true; \
		docker compose -f docker-compose.e2e.yml down -v --remove-orphans >/dev/null 2>&1 || true; \
		exit $$status
