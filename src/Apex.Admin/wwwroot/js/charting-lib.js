/**
 * Candlestick chart module for Admin Cockpit telemetry.
 * Expects candles: { timestampUtc, open, high, low, close, aiTriggered, technicalTriggered }[]
 */
export function renderCandles(canvasId, candles) {
  const canvas = document.getElementById(canvasId);
  if (!canvas) return;

  const ctx = canvas.getContext("2d");
  if (!ctx) return;

  const w = canvas.width;
  const h = canvas.height;

  ctx.clearRect(0, 0, w, h);

  const isValidCandle = (c) => {
    const o = Number(c.open);
    const h = Number(c.high);
    const l = Number(c.low);
    const cl = Number(c.close);
    return (
      Number.isFinite(o) &&
      Number.isFinite(h) &&
      Number.isFinite(l) &&
      Number.isFinite(cl)
    );
  };
  const validCandles = Array.isArray(candles) ? candles.filter(isValidCandle) : [];

  if (!validCandles.length) {
    ctx.fillStyle = "#666";
    ctx.font = "14px sans-serif";
    ctx.textAlign = "center";
    ctx.fillText("No candle data", w / 2, h / 2);
    return;
  }

  const padding = { top: 20, right: 20, bottom: 30, left: 50 };
  const chartW = w - padding.left - padding.right;
  const chartH = h - padding.top - padding.bottom;

  const lows = validCandles.map((c) => Number(c.low));
  const highs = validCandles.map((c) => Number(c.high));
  const priceMin = Math.min(...lows);
  const priceMax = Math.max(...highs);
  const priceRange = priceMax - priceMin || 1;
  const pricePadding = priceRange * 0.05;
  const yMin = priceMin - pricePadding;
  const yMax = priceMax + pricePadding;
  const yRange = yMax - yMin;

  const candleCount = validCandles.length;
  const gutter = 2;
  const barWidth = Math.max(2, (chartW - gutter * (candleCount - 1)) / candleCount - gutter);
  const step = barWidth + gutter;

  validCandles.forEach((candle, i) => {
    const open = Number(candle.open);
    const high = Number(candle.high);
    const low = Number(candle.low);
    const close = Number(candle.close);

    const x = padding.left + i * step + step / 2 - barWidth / 2;
    const yHigh = padding.top + chartH - ((Math.max(open, close) - yMin) / yRange) * chartH;
    const yLow = padding.top + chartH - ((Math.min(open, close) - yMin) / yRange) * chartH;
    const bodyHeight = Math.max(1, yLow - yHigh);
    const wickTop = padding.top + chartH - ((high - yMin) / yRange) * chartH;
    const wickBottom = padding.top + chartH - ((low - yMin) / yRange) * chartH;

    const isGreen = close >= open;

    ctx.strokeStyle = isGreen ? "#22c55e" : "#ef4444";
    ctx.fillStyle = isGreen ? "#22c55e" : "#ef4444";
    ctx.lineWidth = 1;

    ctx.beginPath();
    ctx.moveTo(x + barWidth / 2, wickTop);
    ctx.lineTo(x + barWidth / 2, wickBottom);
    ctx.stroke();

    ctx.fillRect(x, yHigh, barWidth, bodyHeight);
    ctx.strokeRect(x, yHigh, barWidth, bodyHeight);

    if (candle.aiTriggered || candle.technicalTriggered) {
      ctx.fillStyle = "#1e40af";
      ctx.beginPath();
      ctx.arc(x + barWidth / 2, yHigh - 6, 3, 0, Math.PI * 2);
      ctx.fill();
    }
  });
}

/**
 * Equity curve renderer.
 * points: [{ index, value }]
 */
export function renderEquityCurve(canvasId, points) {
  const canvas = document.getElementById(canvasId);
  if (!canvas) return;

  const ctx = canvas.getContext("2d");
  if (!ctx) return;

  const w = canvas.width;
  const h = canvas.height;
  ctx.clearRect(0, 0, w, h);

  const valid = Array.isArray(points)
    ? points
      .map((p) => ({ index: Number(p.index), value: Number(p.value) }))
      .filter((p) => Number.isFinite(p.index) && Number.isFinite(p.value))
    : [];

  if (!valid.length) {
    ctx.fillStyle = "#666";
    ctx.font = "14px sans-serif";
    ctx.textAlign = "center";
    ctx.fillText("No equity data", w / 2, h / 2);
    return;
  }

  const padding = { top: 20, right: 20, bottom: 30, left: 50 };
  const chartW = w - padding.left - padding.right;
  const chartH = h - padding.top - padding.bottom;

  let minY = Number.POSITIVE_INFINITY;
  let maxY = Number.NEGATIVE_INFINITY;
  let minX = Number.POSITIVE_INFINITY;
  let maxX = Number.NEGATIVE_INFINITY;
  for (let i = 0; i < valid.length; i++) {
    const { index, value } = valid[i];
    if (value < minY) minY = value;
    if (value > maxY) maxY = value;
    if (index < minX) minX = index;
    if (index > maxX) maxX = index;
  }

  const yRange = Math.max(1, maxY - minY);
  const xRange = Math.max(1, maxX - minX);

  const toX = (x) => padding.left + ((x - minX) / xRange) * chartW;
  const toY = (y) => padding.top + chartH - ((y - minY) / yRange) * chartH;

  ctx.strokeStyle = "#1d4ed8";
  ctx.lineWidth = 2;
  ctx.beginPath();
  for (let i = 0; i < valid.length; i++) {
    const x = toX(valid[i].index);
    const y = toY(valid[i].value);
    if (i === 0) ctx.moveTo(x, y);
    else ctx.lineTo(x, y);
  }
  ctx.stroke();

  const first = valid[0];
  const last = valid[valid.length - 1];
  ctx.fillStyle = "#111";
  ctx.font = "12px sans-serif";
  ctx.textAlign = "left";
  ctx.fillText(`Start: ${first.value.toFixed(2)}`, padding.left, 14);
  ctx.textAlign = "right";
  ctx.fillText(`Final: ${last.value.toFixed(2)}`, w - padding.right, 14);
}
