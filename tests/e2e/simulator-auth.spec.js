const { test, expect, request: playwrightRequest } = require("@playwright/test");

test("simulator endpoint rejects unauthenticated caller", async ({ baseURL }) => {
  const unauthRequest = await playwrightRequest.newContext({
    baseURL,
    extraHTTPHeaders: {
      "X-Admin-Key": "invalid-key"
    }
  });
  const response = await unauthRequest.post("/test/simulator/run", {
    data: {
      tickCount: 10,
      atr: 0.0012,
      highVolatilityAtrThreshold: 0.0010,
      highVolatilityMultiplier: 1.5
    }
  });
  await unauthRequest.dispose();

  expect([401, 403]).toContain(response.status());
});
