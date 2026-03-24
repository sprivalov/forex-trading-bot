const { test, expect } = require("@playwright/test");
const { evaluateStrategy } = require("./helpers/risk-fixtures");

test("risk gate blocks strategy even when confidence passes", async ({ request }) => {
  const result = await evaluateStrategy(request, {
    bid: 1.1,
    ask: 1.1001,
    ema20: 1.2,
    ema50: 1.1,
    ema200: 1.0,
    bollingerUpper: 1.1003,
    bollingerLower: 1.0997,
    support: 1.0995,
    resistance: 1.1005,
    fibonacciLevel: 0.61,
    volatility: 0.002,
    session: "London",
    rsi: 52,
    riskLocked: true,
    forcedProbability: 0.9
  });

  expect(result.resolvedDirection).toBe(1);
  expect(result.finalStatus).toBe("killed_by_risk");
  expect(result.passedConfidence).toBeTruthy();
  expect(result.passedRisk).toBeFalsy();
});
