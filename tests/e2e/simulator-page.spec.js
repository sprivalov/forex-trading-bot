// @ts-check
// Spec 5.3: Backtesting Simulator Page E2E

const { test, expect } = require("@playwright/test");

async function setNumber(page, index, value) {
  const input = page.locator("input[type='number']").nth(index);
  await input.click({ clickCount: 3 });
  await input.fill(String(value));
}

test.describe("Simulator Page", () => {
  async function readStableHash(page) {
    const hashCard = page.getByTestId("sim-result-hash");
    await expect(hashCard).not.toContainText("-");
    const text = await hashCard.innerText();
    return text.split("\n")[1]?.trim() ?? "";
  }

  test("T-5.3.4: 100-tick run populates summary cards", async ({ page }) => {
    await page.goto("/simulator");
    await expect(page.getByTestId("simulator-page-heading")).toBeVisible({ timeout: 5000 });

    await setNumber(page, 0, 100);
    await page.getByTestId("simulator-run-button").click();

    await expect(page.getByTestId("sim-result-processed")).toContainText("100");
    await expect(page.getByTestId("sim-result-throughput")).toContainText("ticks/s");
    await expect(page.getByTestId("sim-result-hash")).not.toContainText("-");
  });

  test("T-5.3.5: two identical runs produce matching hash", async ({ page }) => {
    await page.goto("/simulator");
    await expect(page.getByTestId("simulator-page-heading")).toBeVisible({ timeout: 5000 });

    await setNumber(page, 0, 100);
    await page.getByTestId("simulator-run-button").click();
    const hash1 = await readStableHash(page);

    await page.getByTestId("simulator-run-button").click();
    const hash2 = await readStableHash(page);

    expect(hash1).toBe(hash2);
  });

  test("T-5.3.6: equity curve chart renders non-empty canvas", async ({ page }) => {
    await page.goto("/simulator");
    await expect(page.getByTestId("simulator-page-heading")).toBeVisible({ timeout: 5000 });

    await setNumber(page, 0, 100);
    await page.getByTestId("simulator-run-button").click();
    await expect(page.getByTestId("sim-equity-chart-container")).toBeVisible();

    const dataUrl = await page.evaluate(() => {
      const canvas = document.getElementById("equity-chart");
      return canvas ? canvas.toDataURL() : "";
    });
    expect(dataUrl).toMatch(/^data:image\//);
    expect(dataUrl.length).toBeGreaterThan(500);
  });

  test("T-5.3.7: headless run hides equity chart", async ({ page }) => {
    await page.goto("/simulator");
    await expect(page.getByTestId("simulator-page-heading")).toBeVisible({ timeout: 5000 });

    await page.getByText("Headless (skip equity curve)").click();
    await expect(page.getByTestId("sim-equity-chart-container")).toHaveCount(0, { timeout: 3000 });

    await page.getByTestId("simulator-run-button").click();

    await expect(page.getByTestId("sim-result-throughput")).toContainText("ticks/s");
    await expect(page.getByTestId("sim-equity-chart-container")).toHaveCount(0);
  });

  test("T-5.3.6b: run history accumulates entries", async ({ page }) => {
    await page.goto("/simulator");
    await expect(page.getByTestId("simulator-page-heading")).toBeVisible({ timeout: 5000 });

    const rows = page.getByTestId("sim-history-card").locator("tbody tr");
    const initialCount = await rows.count();

    await setNumber(page, 0, 100);
    await page.getByTestId("simulator-run-button").click();
    await expect(page.getByTestId("sim-result-processed")).toContainText("100");

    await setNumber(page, 0, 200);
    await page.getByTestId("simulator-run-button").click();
    await expect(page.getByTestId("sim-result-processed")).toContainText("200");

    const expectedCount = Math.min(initialCount + 2, 10);
    await expect(rows).toHaveCount(expectedCount);
  });
});
