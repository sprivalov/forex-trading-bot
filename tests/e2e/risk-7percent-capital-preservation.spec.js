const { test, expect } = require("@playwright/test");
const { evaluateRisk } = require("./helpers/risk-fixtures");

test("7% monthly profit enables 1% capital preservation risk cap", async ({ request }) => {
  const result = await evaluateRisk(request, {
    entryPrice: 1.1000,
    stopLoss: 1.0800,
    volume: 10000,
    equity: 10000,
    cumulativeDailyLoss: 100,
    startingDailyBalance: 10000,
    monthlyProfit: 700,
    startingMonthlyBalance: 10000,
    systemState: 0
  });

  expect(result.isAccepted).toBeFalsy();
  expect(result.nextState).toBe(2);
  expect(result.effectiveMaxRiskPct).toBe(0.01);
  expect(result.reasonCode).toBe(2);
});
