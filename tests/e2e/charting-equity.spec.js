// @ts-check
// T-5.3.3: JS chart unit-style validation for renderEquityCurve

const { test, expect } = require("@playwright/test");

test("renderEquityCurve draws line for 10 points with bounded y-range", async ({ page }) => {
  await page.goto("/");

  const result = await page.evaluate(async () => {
    const canvas = document.createElement("canvas");
    canvas.id = "equity-unit-chart";
    canvas.width = 500;
    canvas.height = 220;
    document.body.appendChild(canvas);

    const module = await import("/js/charting-lib.js");
    const points = Array.from({ length: 10 }, (_, i) => ({ index: i + 1, value: 10000 + i * 5 }));
    module.renderEquityCurve("equity-unit-chart", points);

    const ctx = canvas.getContext("2d");
    const pixels = ctx?.getImageData(0, 0, canvas.width, canvas.height).data ?? new Uint8ClampedArray();
    let nonTransparent = 0;
    for (let i = 3; i < pixels.length; i += 4) {
      if (pixels[i] > 0) {
        nonTransparent++;
      }
    }

    return {
      nonTransparent,
      min: Math.min(...points.map((p) => p.value)),
      max: Math.max(...points.map((p) => p.value))
    };
  });

  expect(result.max).toBeGreaterThan(result.min);
  expect(result.nonTransparent).toBeGreaterThan(100);
});

test("renderEquityCurve handles large point sets without stack overflow", async ({ page }) => {
  await page.goto("/");

  const result = await page.evaluate(async () => {
    const canvas = document.createElement("canvas");
    canvas.id = "equity-large-chart";
    canvas.width = 900;
    canvas.height = 300;
    document.body.appendChild(canvas);

    const module = await import("/js/charting-lib.js");
    const points = Array.from({ length: 200000 }, (_, i) => ({
      index: i + 1,
      value: 10000 + Math.sin(i / 250) * 20 + i * 0.0001
    }));

    try {
      module.renderEquityCurve("equity-large-chart", points);
      return { ok: true };
    } catch (error) {
      return { ok: false, message: String(error) };
    }
  });

  expect(result.ok).toBeTruthy();
});
