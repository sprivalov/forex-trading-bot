const { test, expect } = require("@playwright/test");
const { scoreAi } = require("./helpers/risk-fixtures");

test("AI mock mode returns deterministic configured probability", async ({ request }) => {
  const result = await scoreAi(request, {
    mode: 1,
    mockProbability: 0.83,
    volatility: 0.001,
    session: "London",
    rsi: 55,
    spread: 0.0001
  });

  expect(result.mode).toBe(1);
  expect(result.probability).toBeCloseTo(0.83, 2);
});
