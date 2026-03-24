# Spec 4.5 FIX Hardening Runbook

## Startup Checklist
- Set FIX secret environment variables:
  - `FIX_SENDER_COMP_ID`
  - `FIX_TARGET_COMP_ID`
  - `FIX_PASSWORD`
- Password (tag 554) is injected from `FIX_PASSWORD` at logon via the FIX host `ToAdmin` callback; it is never read from the config file.
- Confirm `FIX:TradeConfigPath` exists and includes `SSLEnable=Y`.
- If `FIX:EnableMarketDataSession=true`, confirm `FIX:MarketDataConfigPath` exists.
- In production mode (`FIX:ProductionMode=true`), ensure no reset flags:
  - `ResetOnLogon=Y`
  - `ResetOnLogout=Y`
  - `ResetOnDisconnect=Y`

## Session Recovery
- On disconnect, new orders fail fast with `fix_disconnected`.
- If reconnect attempts exceed `FIX:MaxReconnectAttempts`, circuit opens and order submissions fail with `fix_circuit_open`.
- Restart process only after checking broker session health and correcting root cause.

## Sequence Continuity
- Sequence continuity is guarded by config validation in production mode.
- Do not enable reset-on-* flags in production environments.
- Investigate store path consistency and broker-side sequence expectations before restart.

## Security and Logging
- Never expose FIX secrets in UI/browser payloads.
- FIX logon message logging must remain sanitized for sensitive tags (`554`, `96`).
- Keep audit logs protected and scoped to operators only.

## Kill-Switch Governance
- Kill switch scope is server-controlled (`AdminSecurity:DefaultScopeKey`).
- Every activation must include actor, reason, timestamp, and correlation ID.
- Audit trail is persisted to `AdminSecurity:KillSwitchAuditPath`.

## Admin `/fix` Operator Page
- Use `/fix` to review current FIX session state, configuration summary, connection health, and recent kill-switch audit trail.
- Demo mode expectations:
  - Mode badge shows `Demo Mode`.
  - Connection state shows `Disconnected`.
  - Health panel displays `FIX gateway is in demo mode - no live connection`.
- Kill-switch operation from `/fix`:
  1. Click `Activate Kill Switch`.
  2. Confirm/edit `Reason` and `Correlation ID` in the dialog.
  3. Confirm activation and verify returned scope/audit/timestamp details.
  4. Validate new row appears in Audit Trail immediately (SignalR `KillSwitchActivated` realtime update).

## Incident Response
- For repeated disconnects:
  - Check broker endpoint/TLS reachability.
  - Review reconnect attempt metrics and logs.
  - Verify secrets were rotated and reloaded.
- For reject spikes:
  - Inspect domain rejection codes (`fix_session_reject`, `fix_business_reject`).
  - Correlate by client order ID and session ID in logs.
