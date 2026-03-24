const { test, expect } = require("@playwright/test");
const { scoreAi } = require("./helpers/risk-fixtures");

test("AI tiny model mode returns bounded probability", async ({ request }) => {
  const result = await scoreAi(request, {
    mode: 2,
    mockProbability: 0.5,
    volatility: 0.0012,
    session: "NewYork",
    rsi: 58,
    spread: 0.00012
  });

  expect(result.mode).toBe(2);
  expect(result.probability).toBeGreaterThanOrEqual(0);
  expect(result.probability).toBeLessThanOrEqual(1);
});
