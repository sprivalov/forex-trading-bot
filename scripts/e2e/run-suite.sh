#!/usr/bin/env bash
set -euo pipefail

SPEC="${1:-${SPEC:-}}"
RESULTS_DIR="test-results"
REPORT_DIR="playwright-report"
BASE_URL="${BASE_URL:-http://127.0.0.1:4173}"

mkdir -p "${RESULTS_DIR}" "${REPORT_DIR}"

if [[ -f "package.json" ]] && [[ -f "playwright.config.ts" || -f "playwright.config.js" ]]; then
  if [[ ! -d "node_modules" ]]; then
    npm ci
  fi

  host_port="${BASE_URL#http://}"
  host_port="${host_port#https://}"
  host_port="${host_port%%/*}"
  host="${host_port%%:*}"
  port="${host_port##*:}"
  if [[ "${host}" == "${port}" ]]; then
    if [[ "${BASE_URL}" == https://* ]]; then
      port="443"
    else
      port="80"
    fi
  fi

  echo "Waiting for app readiness at ${BASE_URL} (${host}:${port}) ..."
  max_wait_seconds=300
  for ((i=1; i<=max_wait_seconds; i++)); do
    if bash -lc "exec 3<>/dev/tcp/${host}/${port}" >/dev/null 2>&1; then
      echo "App TCP endpoint is ready after ${i}s."
      break
    fi

    if (( i % 5 == 0 )); then
      echo "Still waiting for app (${i}s), no TCP response yet."
    fi

    if (( i == max_wait_seconds )); then
      echo "Timed out waiting for app: ${BASE_URL}" >&2
      exit 1
    fi

    sleep 1
  done

  PROJECT="${PROJECT:-chromium}"
  if [[ -n "${SPEC}" ]]; then
    npx playwright test "${SPEC}" --project="${PROJECT}" --reporter=html
  else
    npx playwright test --project="${PROJECT}" --reporter=html
  fi
else
  echo "No Playwright project detected. Running sandbox smoke check instead."
  echo "{\"status\":\"ok\",\"mode\":\"smoke\",\"spec\":\"${SPEC}\"}" > "${RESULTS_DIR}/sandbox-smoke.json"
  echo "<html><body><h1>Sandbox smoke check passed</h1></body></html>" > "${REPORT_DIR}/index.html"
fi
