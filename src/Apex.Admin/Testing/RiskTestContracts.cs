using Apex.Domain.Risk;

namespace Apex.Admin.Testing;

public sealed record RiskEvaluateRequest(
    decimal EntryPrice,
    decimal StopLoss,
    decimal Volume,
    decimal Equity,
    decimal CumulativeDailyLoss,
    decimal StartingDailyBalance,
    decimal MonthlyProfit,
    decimal StartingMonthlyBalance,
    RiskSystemState SystemState);

public sealed record RiskEvaluateResponse(
    bool IsAccepted,
    RiskSystemState NextState,
    decimal EffectiveMaxRiskPct,
    RiskReasonCode ReasonCode);

public sealed record RiskSnapshotUpsertRequest(
    string? ScopeKey, // Ignored: server uses DefaultScopeKey (H1 remediation)
    RiskSystemState SystemState,
    decimal DailyLoss,
    decimal StartingDailyBalance,
    decimal MonthlyProfit,
    decimal StartingMonthlyBalance,
    decimal EffectiveMaxRiskPct,
    RiskReasonCode? LockReason);
