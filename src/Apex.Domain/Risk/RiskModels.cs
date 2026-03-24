namespace Apex.Domain.Risk;

public enum RiskReasonCode
{
    Accepted = 0,
    DailyLossLimitReached = 1,
    RiskPerTradeExceeded = 2,
    SystemLocked = 3,
    EmergencyLock = 4,
    MonthlyProfitThresholdReached = 5
}

public enum RiskSystemState
{
    Active = 0,
    Locked = 1,
    CapitalPreservation = 2
}

public readonly record struct ProposedTrade(decimal EntryPrice, decimal StopLoss, decimal Volume);

public readonly record struct AccountRiskSnapshot(
    decimal Equity,
    decimal CumulativeDailyLoss,
    decimal StartingDailyBalance,
    decimal MonthlyProfit,
    decimal StartingMonthlyBalance,
    RiskSystemState SystemState);

public readonly record struct RiskDecision(
    bool IsAccepted,
    RiskSystemState NextState,
    decimal EffectiveMaxRiskPct,
    RiskReasonCode ReasonCode);

public readonly record struct RiskStateSnapshot(
    string ScopeKey,
    RiskSystemState SystemState,
    decimal DailyLoss,
    decimal StartingDailyBalance,
    decimal MonthlyProfit,
    decimal StartingMonthlyBalance,
    decimal EffectiveMaxRiskPct,
    long Version,
    DateTime UpdatedAtUtc,
    RiskReasonCode? LockReason);

public readonly record struct RiskStateTransitionEvent(
    string EventId,
    string ScopeKey,
    RiskSystemState FromState,
    RiskSystemState ToState,
    RiskReasonCode ReasonCode,
    string InputHash,
    DateTime CreatedAtUtc);

public readonly record struct RiskStateTransitionCommand(
    RiskStateSnapshot Snapshot,
    RiskStateTransitionEvent TransitionEvent);

public static class RiskDefaults
{
    public const decimal NormalMaxRiskPct = 0.03m;
    public const decimal CapitalPreservationMaxRiskPct = 0.01m;
    public const decimal DailyLossLockPct = 0.05m;
    public const decimal MonthlyProfitPreservationPct = 0.07m;
}
