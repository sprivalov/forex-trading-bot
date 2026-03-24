const { test, expect } = require("@playwright/test");
const { evaluateRisk } = require("./helpers/risk-fixtures");

test("3% rule accepts trade within threshold", async ({ request }) => {
  const result = await evaluateRisk(request, {
    entryPrice: 1.1000,
    stopLoss: 1.0999,
    volume: 10000,
    equity: 10000,
    cumulativeDailyLoss: 100,
    startingDailyBalance: 10000,
    monthlyProfit: 100,
    startingMonthlyBalance: 10000,
    systemState: 0
  });

  expect(result.isAccepted).toBeTruthy();
  expect(result.nextState).toBe(0);
  expect(result.effectiveMaxRiskPct).toBe(0.03);
  expect(result.reasonCode).toBe(0);
});
