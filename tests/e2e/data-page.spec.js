const { test, expect } = require("@playwright/test");

async function fillDateByLabel(page, label, value) {
  const input = page.getByLabel(label).first();
  await input.click({ clickCount: 3 });
  await input.fill(value);
}

test.describe("Market Data Page", () => {
  test("T-5.4.4/5/6/8: page loads, ingestion runs, checkpoints + dataset hash visible", async ({ page }) => {
    await page.goto("/data");
    await expect(page.getByTestId("data-page-heading")).toBeVisible({ timeout: 5000 });
    await expect(page.getByTestId("persistence-mode-badge")).toContainText(/InMemory|File|Unknown/);

    await page.getByTestId("ingest-symbol").fill("EURUSD");
    await page.getByTestId("btn-start-ingestion").click();

    const tickCount = page.getByTestId("ingest-tick-count");
    await expect
      .poll(
        async () => {
          const raw = (await tickCount.innerText()).trim();
          if (raw === "—" || raw.length === 0) return 0;
          const parsed = Number(raw);
          return Number.isFinite(parsed) ? parsed : 0;
        },
        { timeout: 15000 }
      )
      .toBeGreaterThan(0);

    const rows = page.locator("[data-testid='data-checkpoints-card'] tbody tr");
    await expect(rows.first()).toBeVisible();

    await page.getByTestId("dataset-symbol").fill("EURUSD");
    await page.getByTestId("dataset-threshold").fill("0.001");
    await page.getByTestId("btn-build-dataset").click();

    const hash = page.getByTestId("dataset-hash");
    await expect(hash).not.toContainText("—");
  });

  test("T-5.4.7: no anomalies chip is rendered when threshold aligns", async ({ page }) => {
    await page.goto("/data");
    await expect(page.getByTestId("data-page-heading")).toBeVisible({ timeout: 5000 });

    await page.getByTestId("dataset-symbol").fill("EURUSD");
    await page.getByTestId("dataset-threshold").fill("1");
    await page.getByTestId("btn-build-dataset").click();

    await expect(page.getByTestId("anomaly-empty")).toContainText("No anomalies detected");
  });

  test("T-5.4.7: ingestion validation rejects end date before start date", async ({ page }) => {
    await page.goto("/data");
    await expect(page.getByTestId("data-page-heading")).toBeVisible({ timeout: 5000 });

    await fillDateByLabel(page, "Start UTC", "01/10/2026");
    await fillDateByLabel(page, "End UTC", "01/01/2026");
    await page.getByTestId("btn-start-ingestion").click();

    await expect(page.locator("text=End date cannot be before start date.")).toBeVisible();
  });
});
