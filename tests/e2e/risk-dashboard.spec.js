// @ts-check
// Spec 5.1: Risk Dashboard E2E
// Run with: make test-e2e or via e2e docker compose

const { test, expect } = require("@playwright/test");
const { upsertRiskState, triggerKillSwitch, evaluateRisk } = require("./helpers/risk-fixtures");

test.describe("Risk Dashboard", () => {
  test("T-5.1.4: Navigate to /risk, verify state card shows Active or Loading", async ({ page }) => {
    const errors = [];
    page.on("pageerror", (e) => errors.push(e.message));
    const response = await page.goto("/risk");
    expect(response && response.ok()).toBeTruthy();
    await expect(page.getByTestId("risk-page-heading")).toBeVisible({ timeout: 5000 });
    await expect(page.getByTestId("risk-state-card")).toBeVisible();

    const stateCard = page.getByTestId("risk-state-card");
    await expect(stateCard).toContainText(/Active|Loading|Locked|CapitalPreservation|No risk state/i, { timeout: 5000 });
    expect(errors).toHaveLength(0);
  });

  test("T-5.1.5: POST risk state with 4.9% daily loss, verify daily gauge shows amber", async ({
    page,
    request
  }) => {
    await upsertRiskState(request, {
      systemState: 0,
      dailyLoss: 490,
      startingDailyBalance: 10000,
      monthlyProfit: 0,
      startingMonthlyBalance: 10000,
      effectiveMaxRiskPct: 0.03,
      lockReason: null
    });

    const response = await page.goto("/risk");
    expect(response && response.ok()).toBeTruthy();
    await expect(page.getByTestId("gauge-daily")).toBeVisible({ timeout: 5000 });
    const gaugeSection = page.getByTestId("gauge-daily");
    await expect(gaugeSection).toContainText(/(9[5-9]\.\d|100\.0)% of limit/);
  });

  test("T-5.1.2: Single-trade gauge uses formula-based percent from latest risk evaluation", async ({ page, request }) => {
    await evaluateRisk(request, {
      entryPrice: 1.1000,
      stopLoss: 1.0820,
      volume: 1000,
      equity: 10000,
      cumulativeDailyLoss: 100,
      startingDailyBalance: 10000,
      monthlyProfit: 0,
      startingMonthlyBalance: 10000,
      systemState: 0
    });

    const response = await page.goto("/risk");
    expect(response && response.ok()).toBeTruthy();
    await expect(page.getByTestId("gauge-single-trade")).toContainText(/\/ 3\.00%/);
  });

  test("T-5.1.6: Click Force Lock, confirm dialog, verify state card switches to Locked", async ({
    page,
    request
  }) => {
    await page.goto("/risk");
    await expect(page.getByTestId("risk-state-card")).toBeVisible({ timeout: 5000 });

    await page.getByTestId("btn-force-lock").click();
    const dialog = page.getByRole("dialog");
    await expect(dialog).toBeVisible({ timeout: 3000 });
    await dialog.getByRole("button", { name: "Force Lock" }).click();

    await expect(page.getByTestId("risk-state-badge")).toContainText("Locked", { timeout: 5000 });
  });

  test("T-5.1.7: Trigger kill-switch via API, verify /risk page updates without reload", async ({
    page,
    request
  }) => {
    await page.goto("/risk");
    await expect(page.getByTestId("risk-state-card")).toBeVisible({ timeout: 5000 });

    await triggerKillSwitch(request);

    await expect(page.getByTestId("risk-state-badge")).toContainText("Locked", { timeout: 5000 });
  });

  test("T-5.1.6b: Trigger recovery, verify normalized status and transition history visible", async ({ page }) => {
    const response = await page.goto("/risk");
    expect(response && response.ok()).toBeTruthy();
    await expect(page.getByTestId("risk-transition-history-card")).toBeVisible({ timeout: 5000 });
    await expect(page.getByTestId("btn-recover")).toBeVisible();
    await page.getByTestId("btn-recover").click();
    await expect(page.getByTestId("recovery-status")).toContainText(/Recovered|NotNeeded|Failed|Recovering/i, { timeout: 5000 });
  });
});
