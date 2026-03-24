const { test, expect } = require("@playwright/test");

test.describe("Apex.Admin E2E", () => {
  test("renders live price panel in real Apex.Admin host", async ({ page }) => {
    const response = await page.goto("/");
    expect(response && response.ok()).toBeTruthy();
    await expect(page.getByTestId("dashboard-heading")).toBeVisible();
    const label = page.locator("[data-testid=metric-live-price]").or(page.locator("p").filter({ hasText: "Live Price:" }));
    await expect(label).toBeVisible();
    await expect(label).toContainText(/EURUSD|GBPUSD|USDJPY|AUDUSD/, { timeout: 15000 });
  });
});
