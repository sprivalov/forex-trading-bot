const { test, expect } = require("@playwright/test");
const { upsertRiskState, recoverRiskState } = require("./helpers/risk-fixtures");

const DEFAULT_SCOPE = process.env.RISK_STATE_SCOPE || "acct:e2e";

test("startup recovery returns locked mode when locked snapshot exists", async ({ request }) => {
  await upsertRiskState(request, {
    systemState: 1,
    dailyLoss: 550,
    startingDailyBalance: 10000,
    monthlyProfit: 200,
    startingMonthlyBalance: 10000,
    effectiveMaxRiskPct: 0.03,
    lockReason: 1
  });

  const recovery = await recoverRiskState(request);

  expect(recovery.startupRecoveryStatus).toMatch(/^Recovered/);
  expect(recovery.systemState).toBe(1);
  expect(recovery.isTradingLocked).toBeTruthy();
  expect(recovery.scopeKey).toBe(DEFAULT_SCOPE);
});
