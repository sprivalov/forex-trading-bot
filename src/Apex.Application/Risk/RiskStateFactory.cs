using Apex.Domain.Risk;

namespace Apex.Application.Risk;

public static class RiskStateFactory
{
    public static RiskStateSnapshot CreateDefault(string scopeKey)
        => new(
            ScopeKey: scopeKey,
            SystemState: RiskSystemState.Active,
            DailyLoss: 0m,
            StartingDailyBalance: 0m,
            MonthlyProfit: 0m,
            StartingMonthlyBalance: 0m,
            EffectiveMaxRiskPct: RiskDefaults.NormalMaxRiskPct,
            Version: 0,
            UpdatedAtUtc: DateTime.UtcNow,
            LockReason: null);
}
