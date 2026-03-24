// @ts-check
const { test, expect } = require("@playwright/test");
const { triggerKillSwitch } = require("./helpers/risk-fixtures");

test.describe("Fix Session Management", () => {
  test("T-5.5.4: /fix renders Demo Mode badge", async ({ page }) => {
    const response = await page.goto("/fix");
    expect(response && response.ok()).toBeTruthy();
    await expect(page.getByTestId("fix-page-heading")).toBeVisible({ timeout: 5000 });
    await expect(page.getByTestId("fix-mode-badge")).toContainText(/Demo Mode/i);
    await expect(page.getByTestId("fix-connection-state")).toContainText(/Connected|Disconnected/i);
  });

  test("T-5.5.5: /fix config summary shows FIX settings", async ({ page }) => {
    await page.goto("/fix");
    await expect(page.getByTestId("fix-config-summary-card")).toBeVisible({ timeout: 5000 });
    await expect(page.getByTestId("fix-config-tls")).toContainText(/Disabled/i);
    await expect(page.getByTestId("fix-config-production")).toContainText(/No/i);
    await expect(page.getByTestId("fix-config-path")).toContainText(/fix\.cfg/i);
  });

  test("T-5.5.6: activate kill switch from /fix and verify audit row", async ({ page }) => {
    await page.goto("/fix");
    await page.getByTestId("btn-fix-kill-switch").click();
    await expect(page.getByRole("dialog")).toBeVisible({ timeout: 3000 });
    await page.getByTestId("fix-kill-switch-reason").fill("manual_test_lock");
    await page.getByTestId("fix-kill-switch-confirm").click();
    await expect(page.getByTestId("fix-kill-switch-result")).toBeVisible({ timeout: 5000 });
    await expect(page.getByTestId("fix-audit-table-card")).toContainText(/manual_test_lock/i);
  });

  test("T-5.5.7: external API kill-switch updates /fix audit table live", async ({ page, request }) => {
    await page.goto("/fix");
    await expect(page.getByTestId("fix-audit-table-card")).toBeVisible({ timeout: 5000 });

    const correlationId = `e2e-${Date.now()}`;
    await triggerKillSwitch(request, { reason: "api_live_update", correlationId });

    await expect(page.getByTestId("fix-audit-table-card")).toContainText(correlationId, { timeout: 5000 });
  });
});
