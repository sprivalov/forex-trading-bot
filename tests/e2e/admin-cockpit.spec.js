const { test, expect } = require("@playwright/test");
const { publishTradeEvent } = require("./helpers/risk-fixtures");

test.describe("Admin cockpit integration", () => {
  test("shows telemetry updates under latency budget and kill switch", async ({ page, request }) => {
    test.setTimeout(60000);
    await page.goto("/");
    await expect(page.getByTestId("dashboard-heading")).toBeVisible({ timeout: 15000 });

    const canvas = page.locator("#candles-chart");
    await expect(canvas).toBeVisible({ timeout: 10000 });
    await expect(canvas).toHaveAttribute("width", "900");
    await expect(canvas).toHaveAttribute("height", "300");

    const tradeEventUtc = new Date(Date.now() - 80).toISOString();
    const publishResult = await publishTradeEvent(request, {
      pnlDelta: 100,
      open: 1.1,
      high: 1.101,
      low: 1.099,
      close: 1.1005,
      aiTriggered: true,
      technicalTriggered: true,
      tradeEventUtc
    });

    expect(publishResult.latencyMs).toBeLessThanOrEqual(200);
    // PnL is cumulative; LivePriceBroadcastService ticks may have set a baseline.
    // Inject 100 so displayed PnL reliably exceeds 50 even with prior negative cumulative.
    await expect
      .poll(
        async () => {
          const byTestId = page.getByTestId("metric-pnl");
          if ((await byTestId.count()) > 0) {
            const pnlText = await byTestId.first().innerText();
            const parsed = Number.parseFloat(pnlText.replace(/PnL:\s*/i, "").trim());
            return Number.isNaN(parsed) ? -999 : parsed;
          }
          const byText = page.locator("p, div, span").filter({ hasText: /PnL:[\s\d.-]+/ });
          if ((await byText.count()) > 0) {
            const pnlText = await byText.first().innerText();
            const parsed = Number.parseFloat(pnlText.replace(/PnL:\s*/i, "").trim());
            return Number.isNaN(parsed) ? -999 : parsed;
          }
          return -999;
        },
        { timeout: 5000 }
      )
      .toBeGreaterThanOrEqual(50);

    await expect(page.locator("body")).not.toContainText("Chart unavailable");
    await expect(page.locator("body")).not.toContainText("Chart render failed");

    await page.getByRole("button", { name: "Cancel All & Shutdown" }).click();
    await expect(page.getByText("Activated")).toBeVisible({ timeout: 5000 });
  });
});
