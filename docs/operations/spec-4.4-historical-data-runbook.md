# Spec 4.4 Historical Data Runbook

## Purpose
Operate Dukascopy (primary) and Tiingo (secondary) ingestion safely with replay-safe checkpoints, anomaly triage, and deterministic dataset exports.

## Backfill Procedure
1. Set secure runtime config for Tiingo token (`AdminSecurity`/secret manager path) and source windows.
2. Start ingestion for a bounded `symbol + [startUtc, endUtc]` window.
3. Monitor ingestion metrics:
   - `TickRecords`
   - `DailyRecords`
   - `RecordsPerSecond`
4. Validate checkpoint watermark updates after each persisted batch.

## Persistence Mode Selection
- `MarketData:Persistence:Mode=InMemory` for local/dev smoke runs.
- `MarketData:Persistence:Mode=File` for lightweight deterministic demo runs.
- `MarketData:Persistence:Mode=Postgres` for production-grade durability and indexed range reads.
- When using `Postgres`, `MarketData:Persistence:ConnectionString` is mandatory.

## Resume Procedure
1. Read saved checkpoint from `IIngestionCheckpointRepository` by `(symbol, source, timeframe)`.
2. Restart ingestion with original target `endUtc`; orchestrator resumes from watermark.
3. Verify idempotency by confirming no duplicate `(symbol, timeframe, timestamp, source)` records.

## Anomaly Triage
1. Run `IMarketDataValidator` on Dukascopy-vs-Tiingo daily closes.
2. For each `DataAnomalyEvent`, inspect:
   - `Symbol`
   - `DateUtc`
   - `DukascopyClose`
   - `TiingoClose`
   - `Delta` and `Threshold`
   - `CorrelationId`
3. If anomaly count is non-zero, set OOS validation state to failed and open incident review.

## Dataset Export
1. Use explicit IS/OOS windows and a pinned `AdjustmentPolicyVersion`.
2. Build dataset through `DatasetAssemblyService` to enforce:
   - Tiingo adjusted OHLC precedence for long-horizon training.
   - Dukascopy tick authority for FX backtesting.
3. Publish OOS manifest with:
   - `AdjustmentPolicyVersion`
   - `SourceProvenance`
   - `TiingoValidationPassed`
   - `DatasetHash`
4. Persist/export only when hash is stable across repeated runs with identical inputs.

## Manual Live Dukascopy Gate
1. Use production-like config with real `MarketData:Dukascopy` endpoint and a bounded low-risk window (`<= 60` minutes).
2. Trigger a single ingestion run and verify:
   - download attempts and payload bytes are logged
   - checkpoint watermark is written for `Dukascopy + Tick`
   - tick rows are persisted with UTC timestamps only
3. Re-run the same window and confirm idempotency (no duplicate timestamp keys).
4. If checksum mismatch or malformed payload occurs, verify retries are attempted and terminal failure includes explicit diagnostics.
5. Keep Tiingo daily/OOS path enabled and verify daily validation still runs for the same symbol window.

## Docker Deployment
When Apex.Admin runs in Docker with `--urls http://0.0.0.0:5057`, Blazor's `NavigationManager` resolves hub URIs to `http://0.0.0.0:5057`, which is non-routable and causes SignalR `HubConnection.StartAsync()` to fail. Set `SignalR__InternalBaseUrl` so hub connections use a routable base URL:

```yaml
environment:
  - SignalR__InternalBaseUrl=http://localhost:5057
```

In `docker-compose` this is typically under the `apex-admin` service. Without this, the dashboard will show "Live stream unavailable" and no live price updates, PnL, latency, or candle chart.

## Migration Dry-Run Matrix (Postgres)
1. Apply `InitialMarketDataSchema` in a disposable database.
2. Execute idempotency check:
   - run same ingestion window twice
   - verify unique `(symbol, source, timestamp_utc)` rows remain unique
3. Execute replay parity check against current file-backed fixture data.
4. Restart process mid-window and verify checkpoint-resume from saved watermark.
5. Run anomaly validation flow and confirm `DataAnomalyEvent` semantics are unchanged.
6. Execute rollback (`Down`) and verify all migration-owned tables are removed.

## HITL Gate
Migration execution in shared/prod environments requires explicit human approval. Use:
- `docs/operations/spec-4.4-migration-hitl-request.md`
- `src/Apex.Infrastructure/MarketData/Migrations/20260324133000_InitialMarketDataSchema.cs`
