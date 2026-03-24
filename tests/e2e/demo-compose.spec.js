// @ts-check
// DemoCompose E2E sandbox tests.
// Run with: BASE_URL=http://localhost:5057 ADMIN_E2E_API_KEY=demo-key npx playwright test tests/e2e/demo-compose.spec.js
// Or via: make demo (in background) then make test-demo

const { test, expect } = require("@playwright/test");
const { evaluateRisk, runSimulator } = require("./helpers/risk-fixtures");

test.describe("DemoCompose", () => {
  test("DemoCompose_DashboardAccessible", async ({ request }) => {
    const response = await request.get("/");
    expect(response.ok()).toBeTruthy();
  });

  test("DemoCompose_RiskEndpointsRespond", async ({ request }) => {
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
    expect(result).toBeDefined();
    expect(typeof result.isAccepted).toBe("boolean");
  });

  test("DemoCompose_SimulatorEndpointRespond", async ({ request }) => {
    const result = await runSimulator(request, {
      tickCount: 10,
      atr: 0.0012,
      highVolatilityAtrThreshold: 0.0010,
      highVolatilityMultiplier: 1.5
    });
    expect(result).toBeDefined();
  });
});
