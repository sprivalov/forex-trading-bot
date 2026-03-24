# Product Context

## Product Vision

To bridge the gap between retail trading and high-frequency institutional execution by creating a resilient, AI-assisted, .NET-based autonomous trading environment. The project aims to provide a "safety-first" ecosystem where capital preservation is guaranteed by hard-coded mathematical rigor (the 3-5-7 rule) and execution is optimized through institutional-grade FIX 4.4 connectivity.

## Problem Statement

The average retail trader fails due to two primary factors: **emotional inconsistency** (ignoring stop-losses or "revenge trading") and **technical inferiority** (high-latency REST APIs and lack of robust backtesting). Existing retail tools rarely provide a unified "cockpit" that combines real-time AI signal filtering, tick-level historical validation, and low-latency broker execution, leaving the user vulnerable to "slippage" and "market noise."

## Target Users

- **Primary users:** The **Systematic Personal Investor** – An individual trader requiring a 24/5 autonomous "Sentinel" to manage capital according to strict risk protocols without manual intervention.
- **Secondary users:** The **Quantitative Strategy Researcher** – The same individual in "research mode," utilizing the system’s binary-stream backtester to train ML.NET models and optimize strategy parameters.

## Key Outcomes

- **Outcome 1 (Risk Integrity):** 100% adherence to the 3-5-7 rule, with an automated "kill-switch" that flattens all positions within 100ms of hitting a 5% daily drawdown.
- **Outcome 2 (Execution Alpha):** Achievement of sub-20ms internal tick-to-order processing, significantly reducing slippage compared to traditional REST-based trading bots.
- **Outcome 3 (Signal Quality):** A measurable 15-20% reduction in "false-positive" trades by implementing an ML.NET classification filter that prevents entries during unfavorable market regimes.

## Constraints

- **Regulatory & Operational:** Compliance with Pepperstone/cTrader FIFO rules, margin requirements, and specific FIX 4.4 dialect tag requirements.
- **Security:** Requirement for AES-256 encryption for all FIX credentials; the Admin Dashboard must be inaccessible via public internet (restricted to VPN/Tailscale or Localhost).
- **Technical (Non-Functional):** 
  - **Zero-Allocation Hot-Path:** The core trading loop must utilize `Span<T>` and `Memory<T>` to minimize Garbage Collection (GC) pauses during high-volatility market events.
  - **Resilience:** The system must implement a "State Recovery" pattern via Redis to resume the exact state of open trades after a process restart or VPS failure.
  - **Data Volume:** The backtester must handle multi-gigabyte binary tick files from Dukascopy without memory overflow.

## Success Metrics


| Metric                 | Baseline          | Target                | Timeframe           |
| ---------------------- | ----------------- | --------------------- | ------------------- |
| **Internal Latency**   | ~300ms (REST API) | < 20ms (FIX 4.4)      | Phase 1 Deployment  |
| **Max Daily Drawdown** | N/A (Manual)      | < 5.0% (Hard Coded)   | Immediate           |
| **Profit Factor**      | 1.0 (Breakeven)   | > 1.35                | 90 Days Post-Live   |
| **System Uptime**      | N/A               | 99.95% (Market Hours) | Monthly             |
| **Backtest Accuracy**  | 70% (Bar-based)   | > 95% (Tick-level)    | Post-Ingester Build |
| **AI Inference Speed** | N/A               | < 10ms per prediction | Phase 3 Deployment  |


