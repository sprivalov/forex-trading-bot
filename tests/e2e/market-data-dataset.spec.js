const { test, expect } = require("@playwright/test");
const { runMarketDataDatasetBuild } = require("./helpers/risk-fixtures");

test("market-data dataset build is deterministic with same inputs", async ({ request }) => {
  const payload = {
    symbol: "AAPL",
    inSampleStartUtc: "2026-03-20T00:00:00Z",
    inSampleEndUtc: "2026-03-21T00:00:00Z",
    outOfSampleStartUtc: "2026-03-21T00:00:00Z",
    outOfSampleEndUtc: "2026-03-22T00:00:00Z",
    adjustmentPolicyVersion: "v1",
    validationThreshold: 1.0
  };

  const first = await runMarketDataDatasetBuild(request, payload);
  const second = await runMarketDataDatasetBuild(request, payload);

  expect(first.datasetHash).toBe(second.datasetHash);
  expect(first.sourceProvenance).toContain("Secondary");
  expect(first.adjustmentPolicyVersion).toBe("v1");
});
