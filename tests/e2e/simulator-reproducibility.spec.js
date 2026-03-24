const { test, expect } = require("@playwright/test");
const { runSimulator } = require("./helpers/risk-fixtures");

test("simulator run is reproducible for same input", async ({ request }) => {
  const payload = {
    tickCount: 5000,
    atr: 0.0012,
    highVolatilityAtrThreshold: 0.0010,
    highVolatilityMultiplier: 1.5
  };

  const firstRun = await runSimulator(request, payload);
  const secondRun = await runSimulator(request, payload);

  expect(firstRun.processedTicks).toBe(5000);
  expect(secondRun.processedTicks).toBe(5000);
  expect(firstRun.outputHash).toBe(secondRun.outputHash);
  expect(firstRun.equityCurve).toBe(secondRun.equityCurve);
  expect(firstRun.ticksPerSecond).toBeGreaterThan(0);
});
