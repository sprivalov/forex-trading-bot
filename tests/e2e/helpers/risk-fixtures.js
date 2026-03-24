const { expect } = require("@playwright/test");
const adminApiKey = process.env.ADMIN_E2E_API_KEY || "local-e2e-key";

function withAdminHeaders(payload) {
  return {
    data: payload,
    headers: {
      "X-Admin-Key": adminApiKey
    }
  };
}

async function evaluateRisk(request, payload) {
  const response = await request.post("/test/risk/evaluate", withAdminHeaders(payload));
  expect(response.ok()).toBeTruthy();
  return response.json();
}

async function upsertRiskState(request, payload) {
  const { scopeKey: _ignored, ...rest } = payload ?? {};
  const response = await request.post("/test/risk/state", withAdminHeaders(rest));
  expect(response.ok()).toBeTruthy();
  return response.json();
}

async function recoverRiskState(request) {
  const response = await request.post("/test/risk/recover", withAdminHeaders({}));
  expect(response.ok()).toBeTruthy();
  return response.json();
}

async function runSimulator(request, payload) {
  const response = await request.post("/test/simulator/run", withAdminHeaders(payload));
  expect(response.ok()).toBeTruthy();
  return response.json();
}

async function evaluateStrategy(request, payload) {
  const response = await request.post("/test/strategy/evaluate", withAdminHeaders(payload));
  expect(response.ok()).toBeTruthy();
  return response.json();
}

async function scoreAi(request, payload) {
  const response = await request.post("/test/ai/score", withAdminHeaders(payload));
  expect(response.ok()).toBeTruthy();
  return response.json();
}

async function publishTradeEvent(request, payload) {
  const response = await request.post("/test/admin/trade-event", withAdminHeaders(payload));
  expect(response.ok()).toBeTruthy();
  return response.json();
}

async function runMarketDataDatasetBuild(request, payload) {
  const response = await request.post("/test/market-data/dataset-build", withAdminHeaders(payload));
  expect(response.ok()).toBeTruthy();
  return response.json();
}

async function ingestDukascopy(request, payload) {
  const response = await request.post("/test/market-data/ingest-dukascopy", withAdminHeaders(payload));
  expect(response.ok()).toBeTruthy();
  return response.json();
}

async function triggerKillSwitch(request, payload = {}) {
  const response = await request.post("/test/admin/kill-switch", withAdminHeaders(payload));
  expect(response.ok()).toBeTruthy();
  return response.json();
}

async function seedDemoData(request) {
  const response = await request.post("/test/admin/seed-demo", withAdminHeaders({}));
  expect(response.ok()).toBeTruthy();
  return response.json();
}

async function getRiskState(request) {
  const response = await request.get("/test/risk/state", {
    headers: { "X-Admin-Key": adminApiKey }
  });
  expect(response.ok()).toBeTruthy();
  return response.json();
}

module.exports = {
  evaluateRisk,
  upsertRiskState,
  recoverRiskState,
  runSimulator,
  evaluateStrategy,
  scoreAi,
  publishTradeEvent,
  runMarketDataDatasetBuild,
  ingestDukascopy,
  triggerKillSwitch,
  getRiskState,
  seedDemoData
};
