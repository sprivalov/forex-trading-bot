# Apex Sentinel Forex Trading Bot

Apex Sentinel is a .NET-based autonomous FX trading platform focused on safety-first execution, clean architecture boundaries, and operator visibility.  
It combines live strategy orchestration, risk controls (Sentinel 3-5-7), FIX connectivity, historical data ingestion, backtesting/simulation, and an admin cockpit.

## Project Description

The solution is organized into layered projects with explicit ports/adapters and separate composition roots:

- `Apex.Domain`: core business rules and value models.
- `Apex.Application`: use cases, orchestration, ports, and facades.
- `Apex.Infrastructure`: integration adapters (FIX, Redis, Postgres/EF, market data providers).
- `Apex.Engine`: worker/runtime composition root for trading flow execution.
- `Apex.Admin`: web/admin composition root (Blazor + SignalR + operator APIs/pages).
- `Apex.Contracts`: shared configuration contracts used by both composition roots.

Test projects are also split per layer under `tests/`.

## Core Features

- **Sentinel risk model (3-5-7)** with lock-state persistence and recovery.
- **Live strategy pipeline** (`strategy -> confidence -> risk`) over channel-based tick processing.
- **FIX integration (QuickFIX/n)** with hardened session handling and reject/circuit behavior.
- **Admin Cockpit** with dedicated operator pages: dashboard (`/`), risk (`/risk`), strategy (`/strategy`), market data (`/data`), FIX (`/fix`), and simulator (`/simulator`).
- **Real-time SignalR operator workflows** across risk, FIX status, telemetry, kill-switch events, simulator runs, and strategy evaluation.
- **Kill switch governance** with durable audit trail and reconciliation checks.
- **Historical market data ingestion** from Dukascopy (primary) and Tiingo (secondary), with checkpointed replay-safe orchestration.
- **Market-data persistence modes** (`InMemory`, `File`, `Postgres/EF`) with migration-backed relational path for production durability.
- **Deterministic dataset assembly** for IS/OOS workflows with provenance and stable hash outputs.
- **Backtesting/simulator runtime** with virtual clock and run history for reproducibility.
- **FIX session observability** including connection state, reconnect attempts, circuit-open visibility, and dropped event counters.
- **Risk operations depth**: live 3-5-7 gauges, transition history, recovery actions, and force-lock controls.
- **Demo stand realism mode** with mock providers, seeded state, simulated FIX heartbeat, multi-pair ticks, and Playwright verification.
- **Security controls**: API-key authentication, authorized hub access, localhost-only middleware option, and test-endpoint gating.
- **Observability baseline**: OpenTelemetry `ActivitySource`/`Meter` in composition roots and health endpoint exposure.

## High-Level Architecture

```mermaid
flowchart LR
    subgraph UI["Admin Operator Surface"]
        Browser["Browser (Blazor UI)"]
        Hub["Apex.Admin LivePriceHub (SignalR)"]
        Browser <--> Hub
    end

    subgraph Roots["Composition Roots"]
        Admin["Apex.Admin"]
        Engine["Apex.Engine"]
    end

    subgraph AppCore["Application + Domain Core"]
        App["Apex.Application (Use Cases, Ports, Facades)"]
        Domain["Apex.Domain (Rules, Models, Risk)"]
        App --> Domain
    end

    subgraph Infra["Infrastructure Adapters"]
        Fix["QuickFIX/n Adapter"]
        Redis["Redis Risk Repository"]
        Pg["Postgres/EF Market Data Repos"]
        Dukascopy["Dukascopy Adapter/Client"]
        Tiingo["Tiingo Adapter/Client"]
    end

    Browser --> Admin
    Admin --> App
    Engine --> App
    App --> Fix
    App --> Redis
    App --> Pg
    App --> Dukascopy
    App --> Tiingo
```

## Main Runtime Flows

- **Live trading path:** ticks -> strategy evaluation -> confidence gate -> risk gate -> trading gateway/FIX.
- **Admin realtime path:** services publish telemetry/events -> SignalR hub -> live dashboard pages.
- **Market data path:** ingestion adapters -> validation/anomaly checks -> persistence + checkpoints -> dataset assembly.
- **Simulation path:** simulator orchestration -> backtest run service -> deterministic run summary/history.

## Local Run and Verification

### Prerequisites

- .NET SDK (net10 target in current solution)
- Docker + Docker Compose
- Node.js (for Playwright tooling)

### Useful Commands

- Start demo topology: `make demo`
- Stop demo topology: `make demo-down`
- Run demo E2E suite: `make test-demo`
- Run sandbox E2E suite: `make test-e2e`

## Repository Structure

```text
src/
  Apex.Domain/
  Apex.Application/
  Apex.Infrastructure/
  Apex.Contracts/
  Apex.Engine/
  Apex.Admin/
tests/
  Apex.Domain.Tests/
  Apex.Application.Tests/
  Apex.Infrastructure.Tests/
  Apex.Engine.Tests/
  Apex.Admin.Tests/
docs/
  operations/
memory-bank/
```

