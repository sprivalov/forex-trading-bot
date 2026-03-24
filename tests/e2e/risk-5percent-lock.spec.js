const { test, expect } = require("@playwright/test");
const { evaluateRisk } = require("./helpers/risk-fixtures");

test("5% daily loss rule rejects and locks system", async ({ request }) => {
  const result = await evaluateRisk(request, {
    entryPrice: 1.1000,
    stopLoss: 1.0990,
    volume: 10000,
    equity: 10000,
    cumulativeDailyLoss: 500,
    startingDailyBalance: 10000,
    monthlyProfit: 100,
    startingMonthlyBalance: 10000,
    systemState: 0
  });

  expect(result.isAccepted).toBeFalsy();
  expect(result.nextState).toBe(1);
  expect(result.reasonCode).toBe(1);
});
