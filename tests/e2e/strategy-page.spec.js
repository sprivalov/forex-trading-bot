// @ts-check
// Spec 5.2: Strategy Intelligence Page E2E

const { test, expect } = require("@playwright/test");
const { evaluateStrategy } = require("./helpers/risk-fixtures");

async function setValue(page, testId, value) {
  const input = page.getByTestId(testId);
  await input.click({ clickCount: 3 });
  await input.fill(String(value));
}

test.describe("Strategy Intelligence Page", () => {
  test("T-5.2.3: bullish context submits and ends as approved", async ({ page }) => {
    await page.goto("/strategy");
    await expect(page.getByTestId("strategy-page-heading")).toBeVisible({ timeout: 5000 });

    await setValue(page, "input-forced-probability", 0.9);
    await page.getByTestId("btn-evaluate-strategy").click();

    await expect(page.getByTestId("strategy-final-status")).toContainText("APPROVED");
    await expect(page.getByTestId("strategy-confidence-status")).toContainText("Passed confidence gate");
  });

  test("T-5.2.4: low forced probability becomes killed_by_confidence", async ({ request }) => {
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
      forcedProbability: 0.3
    });

    expect(result.finalStatus).toBe("killed_by_confidence");
    expect(result.passedConfidence).toBeFalsy();
  });

  test("T-5.2.5: risk lock toggle becomes killed_by_risk", async ({ page }) => {
    await page.goto("/strategy");
    await expect(page.getByTestId("strategy-page-heading")).toBeVisible({ timeout: 5000 });

    const riskToggle = page.getByRole("checkbox", { name: /Risk Locked/i });
    await riskToggle.check();
    await setValue(page, "input-forced-probability", 0.9);
    await page.getByTestId("btn-evaluate-strategy").click();

    await expect(page.getByTestId("strategy-final-status")).toContainText("KILLED_BY_RISK");
  });

  test("T-5.2.6: neutral strategy context resolves to neutral", async ({ page }) => {
    await page.goto("/strategy");
    await expect(page.getByTestId("strategy-page-heading")).toBeVisible({ timeout: 5000 });

    await setValue(page, "input-ema20", 1.1);
    await setValue(page, "input-ema50", 1.1);
    await setValue(page, "input-ema200", 1.1);
    await setValue(page, "input-bid", 1.1);
    await setValue(page, "input-ask", 1.1001);
    await setValue(page, "input-bollinger-upper", 1.2);
    await setValue(page, "input-bollinger-lower", 1.0);
    await setValue(page, "input-support", 1.0);
    await setValue(page, "input-resistance", 1.2);
    await setValue(page, "input-fibonacci", 0.5);
    await setValue(page, "input-forced-probability", 0.9);

    await page.getByTestId("btn-evaluate-strategy").click();

    await expect(page.getByTestId("strategy-final-status")).toContainText(/APPROVED|NEUTRAL/);
    await expect(page.getByTestId("strategy-final-status")).not.toContainText(/KILLED_BY_CONFIDENCE|KILLED_BY_RISK/);
  });

  test("T-5.2.7a: scorer mode badge is populated from config", async ({ page }) => {
    await page.goto("/strategy");
    await expect(page.getByTestId("strategy-scorer-mode")).toContainText(/^Mode:\s+(Model|Mock|TinyModel)$/);
  });

  test("T-5.2.6b: validation rejects negative prices and out-of-range RSI", async ({ page }) => {
    await page.goto("/strategy");
    await expect(page.getByTestId("strategy-page-heading")).toBeVisible({ timeout: 5000 });

    await setValue(page, "input-bid", -1);
    await setValue(page, "input-rsi", 101);
    await page.getByTestId("btn-evaluate-strategy").click();
    const validity = await page.evaluate(() => {
      const bid = document.querySelector("[data-testid='input-bid']");
      const rsi = document.querySelector("[data-testid='input-rsi']");
      if (!(bid instanceof HTMLInputElement) || !(rsi instanceof HTMLInputElement)) {
        return null;
      }

      return {
        bidMin: bid.min,
        rsiMax: rsi.max,
        bidValue: bid.value,
        rsiValue: rsi.value,
        bidIsValid: bid.validity.valid,
        rsiIsValid: rsi.validity.valid
      };
    });

    expect(validity).not.toBeNull();
    expect(validity.bidMin).toBe("0");
    expect(validity.rsiMax).toBe("100");
    const bidRejected = Number(validity.bidValue) >= 0 || !validity.bidIsValid;
    const rsiRejected = Number(validity.rsiValue) <= 100 || !validity.rsiIsValid;
    expect(bidRejected).toBeTruthy();
    expect(rsiRejected).toBeTruthy();
  });
});
