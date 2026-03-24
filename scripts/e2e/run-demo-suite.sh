#!/usr/bin/env bash
# Demo compose E2E suite: boot demo stack, run DemoCompose_* tests, tear down.
# Run from project root: ./scripts/e2e/run-demo-suite.sh
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT_ROOT="$(cd "${SCRIPT_DIR}/../.." && pwd)"
COMPOSE_FILE="${PROJECT_ROOT}/docker-compose.demo.yml"
BASE_URL="${BASE_URL:-http://localhost:5057}"
ADMIN_KEY="${ADMIN_E2E_API_KEY:-demo-key}"
RESULTS_DIR="${PROJECT_ROOT}/test-results"
REPORT_DIR="${PROJECT_ROOT}/playwright-report"

cd "${PROJECT_ROOT}"
mkdir -p "${RESULTS_DIR}" "${REPORT_DIR}"

cleanup() {
  echo "Tearing down demo compose..."
  docker compose -f "${COMPOSE_FILE}" down -v
}
trap cleanup EXIT

echo "Starting demo compose..."
docker compose -f "${COMPOSE_FILE}" up -d --build

echo "Waiting for apex-admin at ${BASE_URL}..."
max_attempts=60
attempt=0
while [[ $attempt -lt $max_attempts ]]; do
  code=$(curl -s -o /dev/null -w "%{http_code}" "${BASE_URL}" 2>/dev/null || echo "000")
  if [[ "$code" =~ ^(200|401|403)$ ]]; then
    echo "Admin ready (HTTP ${code})."
    break
  fi
  attempt=$((attempt + 1))
  sleep 2
done
if [[ $attempt -eq $max_attempts ]]; then
  echo "Timed out waiting for admin at ${BASE_URL}"
  exit 1
fi

echo "DemoCompose_AllServicesHealthy: checking docker compose ps..."
running=$(docker compose -f "${COMPOSE_FILE}" ps -q 2>/dev/null | wc -l | tr -d ' ')
if [[ "${running:-0}" -lt 3 ]]; then
  docker compose -f "${COMPOSE_FILE}" ps -a
  echo "Expected at least 3 running services (redis, apex-engine, apex-admin), got ${running:-0}"
  exit 1
fi
echo "All services healthy."

echo "Seeding deterministic demo data..."
seed_code=$(curl -s -o /dev/null -w "%{http_code}" -X POST "${BASE_URL}/test/admin/seed-demo" \
  -H "Content-Type: application/json" \
  -H "X-Admin-Key: ${ADMIN_KEY}" \
  -d '{}')
if [[ "${seed_code}" != "200" ]]; then
  echo "Demo seed failed (HTTP ${seed_code})."
  exit 1
fi

echo "Running DemoCompose Playwright spec..."
export BASE_URL
export ADMIN_E2E_API_KEY="${ADMIN_KEY}"
export RISK_STATE_SCOPE=acct:demo
if [[ -f "package.json" ]] && [[ -f "playwright.config.js" ]]; then
  [[ ! -d "node_modules" ]] && npm ci
  npx playwright install chromium
  npx playwright test --project=demo --reporter=html
else
  echo "No Playwright project; skipping Playwright tests. Run curl checks instead."
  curl -sf -o /dev/null "${BASE_URL}" || exit 1
  curl -sf -X POST "${BASE_URL}/test/risk/evaluate" \
    -H "Content-Type: application/json" \
    -H "X-Admin-Key: ${ADMIN_KEY}" \
    -d '{"entryPrice":1.1,"stopLoss":1.0999,"volume":10000,"equity":10000,"cumulativeDailyLoss":100,"startingDailyBalance":10000,"monthlyProfit":100,"startingMonthlyBalance":10000,"systemState":0}' \
    || exit 1
  curl -sf -X POST "${BASE_URL}/test/simulator/run" \
    -H "Content-Type: application/json" \
    -H "X-Admin-Key: ${ADMIN_KEY}" \
    -d '{"tickCount":10,"atr":0.0012,"highVolatilityAtrThreshold":0.001,"highVolatilityMultiplier":1.5}' \
    || exit 1
fi

echo "Demo suite passed."
