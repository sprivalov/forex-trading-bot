#!/usr/bin/env bash
set -euo pipefail

REPO_ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
VIOLATIONS=0

echo "=== Apex Structural Fitness Checks ==="
echo ""

# 1. Solution file exists
echo "--- CHECK: Solution file exists ---"
if ! ls "$REPO_ROOT"/*.sln >/dev/null 2>&1; then
  echo "FAIL: No .sln file found at repo root."
  VIOLATIONS=$((VIOLATIONS + 1))
else
  echo "PASS"
fi

# 2. Composition root isolation (Admin must not reference Engine)
echo ""
echo "--- CHECK: Composition root isolation ---"
if grep -q "Apex\.Engine" "$REPO_ROOT/src/Apex.Admin/Apex.Admin.csproj" 2>/dev/null; then
  echo "FAIL: Apex.Admin references Apex.Engine (horizontal peer dependency)."
  VIOLATIONS=$((VIOLATIONS + 1))
else
  echo "PASS"
fi
if grep -q "Apex\.Admin" "$REPO_ROOT/src/Apex.Engine/Apex.Engine.csproj" 2>/dev/null; then
  echo "FAIL: Apex.Engine references Apex.Admin (horizontal peer dependency)."
  VIOLATIONS=$((VIOLATIONS + 1))
else
  echo "PASS"
fi

# 3. Constructor parameter count (max 8)
echo ""
echo "--- CHECK: Constructor parameter count (max 8) ---"
for cs_file in $(find "$REPO_ROOT/src" -name "*.cs" -not -path "*/bin/*" \
    -not -path "*/obj/*"); do
  # Portable constructor scan (BSD/GNU): capture one-line public ctor signatures
  # and count comma-separated params.
  ctor_params=$(awk -v file="$cs_file" '
    /public[[:space:]]+[A-Za-z_][A-Za-z0-9_]*[[:space:]]*\([^)]*\)/ {
      signature = $0
      sub(/^[^(]*\(/, "", signature)
      sub(/\).*/, "", signature)
      if (signature ~ /^[[:space:]]*$/) {
        count = 0
      } else {
        tmp = signature
        gsub(/[^,]/, "", tmp)
        count = length(tmp) + 1
      }
      if (count > 8) {
        print file ": " count " params"
      }
    }
  ' "$cs_file")
  if [ -n "$ctor_params" ]; then
    echo "FAIL: $ctor_params"
    VIOLATIONS=$((VIOLATIONS + 1))
  fi
done
echo "Done (failures shown above, if any)."

# 4. File length (max 300 lines for non-generated .cs files)
echo ""
echo "--- CHECK: File length (max 300 lines) ---"
for cs_file in $(find "$REPO_ROOT/src" -name "*.cs" -not -path "*/bin/*" \
    -not -path "*/obj/*" -not -path "*/Migrations/*"); do
  lines=$(wc -l < "$cs_file")
  if [ "$lines" -gt 300 ]; then
    echo "FAIL: $cs_file ($lines lines, max 300)"
    VIOLATIONS=$((VIOLATIONS + 1))
  fi
done
echo "Done."

# 5. Program.cs length (max 150 lines)
echo ""
echo "--- CHECK: Program.cs length (max 150 lines) ---"
for prog in "$REPO_ROOT"/src/*/Program.cs; do
  if [ -f "$prog" ]; then
    lines=$(wc -l < "$prog")
    if [ "$lines" -gt 150 ]; then
      echo "FAIL: $prog ($lines lines, max 150)"
      VIOLATIONS=$((VIOLATIONS + 1))
    fi
  fi
done
echo "Done."

# 6. Duplicate tick types
echo ""
echo "--- CHECK: Duplicate tick record structs ---"
tick_count=$(grep -r "readonly record struct.*Tick\b" "$REPO_ROOT/src" \
    --include="*.cs" -l 2>/dev/null \
  | grep -v "/bin/" | grep -v "/obj/" | wc -l)
if [ "$tick_count" -gt 1 ]; then
  echo "FAIL: $tick_count files define tick record structs (expected 1)."
  grep -r "readonly record struct.*Tick\b" "$REPO_ROOT/src" \
      --include="*.cs" -l | grep -v "/bin/" | grep -v "/obj/"
  VIOLATIONS=$((VIOLATIONS + 1))
else
  echo "PASS"
fi

# 7. Raw TCP in production Redis path
echo ""
echo "--- CHECK: No raw TCP in Redis production code ---"
if grep -rq "TcpClient\|new NetworkStream\|new SslStream" \
    "$REPO_ROOT/src/Apex.Infrastructure/Risk/" 2>/dev/null; then
  echo "FAIL: Raw TCP/TLS found in Risk infrastructure (use StackExchange.Redis)."
  VIOLATIONS=$((VIOLATIONS + 1))
else
  echo "PASS"
fi

# 8. Test project scoping
echo ""
echo "--- CHECK: Test project scoping ---"
if [ -f "$REPO_ROOT/tests/Apex.Domain.Tests/Apex.Domain.Tests.csproj" ]; then
  if grep -q "Apex\.Engine\|Apex\.Admin\|Apex\.Infrastructure" \
      "$REPO_ROOT/tests/Apex.Domain.Tests/Apex.Domain.Tests.csproj" 2>/dev/null; then
    echo "FAIL: Apex.Domain.Tests references non-domain projects."
    VIOLATIONS=$((VIOLATIONS + 1))
  else
    echo "PASS"
  fi
else
  echo "SKIP: Apex.Domain.Tests not yet created."
fi

# 9. Health endpoint in Admin
echo ""
echo "--- CHECK: Admin exposes /health endpoint ---"
if ! grep -rq "MapHealthChecks" "$REPO_ROOT/src/Apex.Admin/" 2>/dev/null; then
  echo "FAIL: Admin does not expose MapHealthChecks endpoint."
  VIOLATIONS=$((VIOLATIONS + 1))
else
  echo "PASS"
fi

# Summary
echo ""
echo "==============================="
if [ "$VIOLATIONS" -eq 0 ]; then
  echo "ALL CHECKS PASSED"
else
  echo "VIOLATIONS FOUND: $VIOLATIONS"
fi
echo "==============================="
exit "$VIOLATIONS"