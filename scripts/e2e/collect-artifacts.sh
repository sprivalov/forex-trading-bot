#!/usr/bin/env bash
set -euo pipefail

mkdir -p test-results playwright-report

echo "Collecting E2E artifacts from sandbox directories:"
echo "- test-results/"
echo "- playwright-report/"

if [[ -d "test-results" ]]; then
  ls test-results >/dev/null
fi

if [[ -d "playwright-report" ]]; then
  ls playwright-report >/dev/null
fi

echo "Artifact collection complete."
