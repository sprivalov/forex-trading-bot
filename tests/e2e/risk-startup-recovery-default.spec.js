const { test, expect } = require("@playwright/test");
const { recoverRiskState } = require("./helpers/risk-fixtures");

const DEFAULT_SCOPE = process.env.RISK_STATE_SCOPE || "acct:e2e";

test("startup recovery initializes default state when snapshot missing", async ({ request }) => {
  const recovery = await recoverRiskState(request);

  expect(recovery.startupRecoveryStatus).toMatch(/^Recovered/);
  expect(recovery.systemState).toBeDefined();
  expect(typeof recovery.isTradingLocked).toBe("boolean");
  expect(recovery.scopeKey).toBe(DEFAULT_SCOPE);
});
