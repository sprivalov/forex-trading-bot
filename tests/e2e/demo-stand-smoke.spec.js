// @ts-check
// DS-5: Demo stand smoke spec. Validates demo-compose topology end-to-end.
// Each test has 10s timeout; exceeding indicates possible real-service leak.
// Run with: BASE_URL=http://localhost:5057 ADMIN_E2E_API_KEY=demo-key npx playwright test tests/e2e/demo-stand-smoke.spec.js --project=demo

const { test, expect } = require("@playwright/test");
const {
  evaluateRisk,
  evaluateStrategy,
  runSimulator,
  runMarketDataDatasetBuild,
  ingestDukascopy,
  triggerKillSwitch,
  getRiskState,
  seedDemoData
} = require("./helpers/risk-fixtures");

test.describe("DemoStandSmoke", () => {
  test.setTimeout(10000);
  test.beforeAll(async ({ request }) => {
    await seedDemoData(request);
  });

  test("1. Dashboard loads", async ({ page }) => {
    const errors = [];
    page.on("pageerror", (e) => errors.push(e.message));
    const response = await page.goto("/");
    expect(response && response.ok()).toBeTruthy();
    await expect(page.getByTestId("dashboard-heading")).toBeVisible();
    expect(errors).toHaveLength(0);
    // T-5.0a.5: No "Live stream unavailable" after stream settles; T-5.0a.8: no pageerror (above)
    await expect
      .poll(async () => page.getByTestId("metric-live-price").innerText(), { timeout: 5000 })
      .not.toContain("Live stream unavailable");
  });

  test("2. Risk page loads", async ({ page }) => {
    const errors = [];
    page.on("pageerror", (e) => errors.push(e.message));
    const response = await page.goto("/risk");
    expect(response && response.ok()).toBeTruthy();
    await expect(page.getByTestId("risk-page-heading")).toBeVisible({ timeout: 5000 });
    expect(errors).toHaveLength(0);
  });

  test("2b. Strategy page loads", async ({ page }) => {
    const errors = [];
    page.on("pageerror", (e) => errors.push(e.message));
    const response = await page.goto("/strategy");
    expect(response && response.ok()).toBeTruthy();
    await expect(page.getByTestId("strategy-page-heading")).toBeVisible({ timeout: 5000 });
    expect(errors).toHaveLength(0);
  });

  test("2c. Simulator page loads", async ({ page }) => {
    const errors = [];
    page.on("pageerror", (e) => errors.push(e.message));
    const response = await page.goto("/simulator");
    expect(response && response.ok()).toBeTruthy();
    await expect(page.getByTestId("simulator-page-heading")).toBeVisible({ timeout: 5000 });
    expect(errors).toHaveLength(0);
  });

  test("2d. FIX page loads", async ({ page }) => {
    const errors = [];
    page.on("pageerror", (e) => errors.push(e.message));
    const response = await page.goto("/fix");
    expect(response && response.ok()).toBeTruthy();
    await expect(page.getByTestId("fix-page-heading")).toBeVisible({ timeout: 5000 });
    expect(errors).toHaveLength(0);
  });

  test("2e. Market Data page loads", async ({ page }) => {
    const errors = [];
    page.on("pageerror", (e) => errors.push(e.message));
    const response = await page.goto("/data");
    expect(response && response.ok()).toBeTruthy();
    await expect(page.getByTestId("data-page-heading")).toBeVisible({ timeout: 5000 });
    expect(errors).toHaveLength(0);
  });

  test("3. Live ticks flowing", async ({ page }) => {
    await page.goto("/");
    const label = page.locator("[data-testid=metric-live-price]").or(page.locator("p").filter({ hasText: "Live Price:" }));
    await expect(label).toBeVisible();

    const samples = [];
    const start = Date.now();
    while (Date.now() - start < 5000) {
      const text = await label.innerText();
      samples.push(text);
      if (new Set(samples).size >= 2) break;
      await new Promise((r) => setTimeout(r, 500));
    }
    // T-5.0a.6: Live price label changes from "Waiting for ticks..." within 5 seconds
    expect(new Set(samples).size).toBeGreaterThanOrEqual(2);

    // T-5.0b.12: PnL label differs from "0.00" within 5 seconds
    const pnlLocator = page.getByTestId("metric-pnl");
    let pnlDiffersFromZero = false;
    const pnlStart = Date.now();
    while (Date.now() - pnlStart < 5000) {
      const text = await pnlLocator.innerText();
      const match = text.match(/(-?\d+\.\d{2})/);
      const pnlValue = match ? match[1] : "";
      if (pnlValue !== "0.00") {
        pnlDiffersFromZero = true;
        break;
      }
      await new Promise((r) => setTimeout(r, 250));
    }
    expect(pnlDiffersFromZero).toBeTruthy();

    // T-5.0b.13: Live price label shows different bid/ask on two polls 2 seconds apart
    const live1 = await label.innerText();
    await expect
      .poll(async () => await label.innerText(), { timeout: 5000 })
      .not.toBe(live1);
    const live2 = await label.innerText();
    const parseBidAsk = (s) => {
      const bid = s.match(/Bid:\s*([\d.]+)/)?.[1] ?? "";
      const ask = s.match(/Ask:\s*([\d.]+)/)?.[1] ?? "";
      return { bid, ask };
    };
    const { bid: bid1, ask: ask1 } = parseBidAsk(live1);
    const { bid: bid2, ask: ask2 } = parseBidAsk(live2);
    expect(bid1 !== bid2 || ask1 !== ask2).toBeTruthy();

    // T-5.0a.7 / T-5.0b.11: Canvas rendered (toDataURL not blank)
    await expect
      .poll(
        async () =>
          await page.evaluate(() => {
            const canvas = document.getElementById("candles-chart");
            return canvas ? canvas.toDataURL() : "";
          }),
        { timeout: 5000 }
      )
      .toMatch(/^data:image\//);
    const dataUrl = await page.evaluate(() => {
      const canvas = document.getElementById("candles-chart");
      return canvas ? canvas.toDataURL() : "";
    });
    expect(dataUrl.length).toBeGreaterThan(500);
  });

  test("4. Risk 3% allowed", async ({ request }) => {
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
  });

  test("5. Kill switch works", async ({ request }) => {
    await triggerKillSwitch(request);
    const state = await getRiskState(request);
    expect(state.systemState).toBe(1); // RiskSystemState.Locked
  });

  test("6. Strategy evaluation works", async ({ request }) => {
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
      riskLocked: false,
      forcedProbability: 0.9
    });
    expect(result).toBeDefined();
    expect(typeof result.resolvedDirection).toBe("number");
    expect(typeof result.finalStatus).toBe("string");
    expect(typeof result.probability).toBe("number");
  });

  test("7. Market data ingestion works", async ({ request }) => {
    const result = await ingestDukascopy(request, {
      symbol: "EURUSD",
      startUtc: "2026-01-01T00:00:00Z",
      endUtc: "2026-01-02T00:00:00Z"
    });
    expect(result.tickCount).toBeGreaterThan(0);
  });

  test("8. Dataset build works", async ({ request }) => {
    const payload = {
      symbol: "AAPL",
      inSampleStartUtc: "2026-03-20T00:00:00Z",
      inSampleEndUtc: "2026-03-21T00:00:00Z",
      outOfSampleStartUtc: "2026-03-21T00:00:00Z",
      outOfSampleEndUtc: "2026-03-22T00:00:00Z",
      adjustmentPolicyVersion: "v1",
      validationThreshold: 1.0
    };
    const result = await runMarketDataDatasetBuild(request, payload);
    expect(result.datasetHash).toBeDefined();
    expect(result.datasetHash.length).toBeGreaterThan(0);
  });

  test("9. Simulator runs", async ({ request }) => {
    const result = await runSimulator(request, {
      tickCount: 10,
      atr: 0.0012,
      highVolatilityAtrThreshold: 0.0010,
      highVolatilityMultiplier: 1.5
    });
    expect(result.processedTicks).toBeGreaterThan(0);
  });

  test("10. Candle chart renders", async ({ page }) => {
    await page.goto("/");
    await expect(page.getByTestId("candles-chart-container")).toBeVisible();
    await expect
      .poll(
        async () =>
          await page.evaluate(() => {
            const canvas = document.getElementById("candles-chart");
            return canvas ? canvas.toDataURL() : "";
          }),
        { timeout: 5000 }
      )
      .toMatch(/^data:image\//);
    const dataUrl = await page.evaluate(() => {
      const canvas = document.getElementById("candles-chart");
      return canvas ? canvas.toDataURL() : "";
    });
    expect(dataUrl.length).toBeGreaterThan(500);
  });

  test("11. Navigation drawer has all 6 links", async ({ page }) => {
    await page.goto("/");
    const links = page.locator("a.mud-nav-link");
    await expect(links).toHaveCount(6);
  });
});
