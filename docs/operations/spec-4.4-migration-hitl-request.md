# Spec 4.4 Migration HITL Request Package

## Scope
- Migration name: `InitialMarketDataSchema`
- Target backend: PostgreSQL (EF Core provider path)
- Affected concerns:
  - Historical ticks (`market_data_ticks`)
  - Daily bars (`market_data_daily_bars`)
  - Ingestion checkpoints (`ingestion_checkpoints`)

## Why this migration
- File-backed persistence does full-file deserialize/serialize per operation and cannot safely support multi-GB historical archives.
- Production durability requires indexed range reads, transactional batch+checkpoint commits, and deterministic replay/resume behavior.

## Blast radius
- Affects only market-data persistence mode when `MarketData:Persistence:Mode=Postgres`.
- No schema or storage changes to:
  - Redis risk state
  - kill-switch audit JSONL
  - in-memory/file demo modes

## Risk assessment
- **Operational risk:** new PostgreSQL dependency in production topology.
- **Data risk:** initial migration creates empty tables only; no live data rewrite.
- **Rollback risk:** low; `Down()` path drops only new tables/indexes.

## Rollback checklist
1. Stop ingestion workers.
2. Apply EF migration rollback (`database update` to prior migration) or execute SQL drops in reverse order.
3. Set `MarketData:Persistence:Mode` back to `File` or `InMemory`.
4. Restart services and run smoke checks (`/data` ingestion + checkpoint read).

## Verification matrix (dry-run)
- Idempotency: repeated batch upsert keeps one row per `(symbol, source, timestamp_utc)`.
- Replay parity: output rows for identical fixture windows match current repository semantics.
- Restart recovery: checkpoint watermark survives restart and resumes from last watermark.
- Anomaly semantics: validator/anomaly generation unchanged because ACL contracts remain in Application/Domain.
- Rollback: migration `Down()` removes all created objects.

## Migration Readiness Checklist (no-apply gate)
Use this checklist before requesting migration execution approval in shared/prod environments.

### A) Architecture and boundary integrity
- [ ] Clean Architecture boundary preserved (`Domain`/`Application` remain vendor-neutral; Postgres implementation isolated to Infrastructure).
- [ ] No composition-root peer coupling introduced (`Apex.Engine` and `Apex.Admin` do not reference each other).
- [ ] No raw SQL path introduced in runtime write/read flow (ORM/repository path only).

### B) Schema and migration artifact integrity
- [ ] Migration artifact exists and is versioned (`InitialMarketDataSchema`).
- [ ] Table set includes only market-data durability scope:
  - `market_data_ticks`
  - `market_data_daily_bars`
  - `ingestion_checkpoints`
- [ ] Index strategy aligns with replay/idempotency and range-read patterns.
- [ ] `Down()` path is present and constrained to migration-owned objects.

### C) Configuration and rollout safety
- [ ] Persistence mode switch remains explicit via `MarketData:Persistence:Mode`.
- [ ] `MarketData:Persistence:ConnectionString` is required when mode is `Postgres`.
- [ ] Non-Postgres modes (`File`/`InMemory`) remain functional fallback paths.
- [ ] Rollout plan is environment-staged (dev -> staging -> prod) with hold points.

### D) Dry-run evidence package
- [ ] Idempotency evidence captured (duplicate ingestion window produces no duplicate keys).
- [ ] Replay parity evidence captured (fixture-backed comparison against current semantics).
- [ ] Restart recovery evidence captured (checkpoint watermark resume path).
- [ ] Anomaly semantics evidence captured (`DataAnomalyEvent` contract unchanged).
- [ ] Rollback evidence captured (migration revert removes all created objects).

### E) Operational readiness
- [ ] Throughput baseline measured for representative backfill window (records/sec and persistence latency).
- [ ] Retry/corruption metrics observed and within expected bounds.
- [ ] Postgres ops checklist attached (autovacuum/index maintenance/retention).
- [ ] Alerting thresholds for ingestion SLOs are configured and documented.

### F) Approval package completeness
- [ ] Blast radius statement reviewed and accepted.
- [ ] Rollback checklist reviewed with owner assignments.
- [ ] Explicit HITL request prepared with environment target and maintenance window.
- [ ] "No apply without HITL" gate acknowledged by requester.

## Sign-off template
Fill this section when readiness is reviewed.

- Requested by:
- Reviewed by:
- Target environment:
- Planned execution window (UTC):
- Checklist status: PASS / BLOCKED
- Open blockers (if any):

## Approval gate
No migration should be applied to shared or production environments without explicit HITL approval.
