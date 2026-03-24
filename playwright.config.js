const { defineConfig, devices } = require("@playwright/test");
const baseUrl = process.env.BASE_URL || "http://127.0.0.1:4173";
const adminApiKey = process.env.ADMIN_E2E_API_KEY;

module.exports = defineConfig({
  testDir: "./tests/e2e",
  timeout: 30000,
  expect: {
    timeout: 5000
  },
  fullyParallel: false,
  retries: 0,
  reporter: [["html", { outputFolder: "playwright-report", open: "never" }], ["list"]],
  use: {
    baseURL: baseUrl,
    trace: "on-first-retry",
    screenshot: "only-on-failure",
    video: "retain-on-failure",
    headless: true,
    extraHTTPHeaders: adminApiKey
      ? { "X-Admin-Key": adminApiKey }
      : undefined
  },
  projects: [
    {
      name: "chromium",
      testIgnore: ["**/demo-compose.spec.js", "**/demo-stand-smoke.spec.js"],
      use: { ...devices["Desktop Chrome"] }
    },
    {
      name: "demo",
      testMatch: ["**/demo-compose.spec.js", "**/demo-stand-smoke.spec.js"],
      timeout: 10000,
      outputDir: "test-results/demo",
      use: {
        ...devices["Desktop Chrome"],
        screenshot: "on",
        video: "on"
      }
    }
  ]
});
