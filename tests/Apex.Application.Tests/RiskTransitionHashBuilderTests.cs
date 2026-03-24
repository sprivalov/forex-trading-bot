using Apex.Application.Risk;
using Apex.Domain.Risk;

namespace Apex.Application.Tests;

public sealed class RiskTransitionHashBuilderTests
{
    [Fact]
    public void Compute_IsDeterministic_ForSameInput()
    {
        var snapshot = new RiskStateSnapshot(
            ScopeKey: "acct:paper",
            SystemState: RiskSystemState.Active,
            DailyLoss: 10m,
            StartingDailyBalance: 10_000m,
            MonthlyProfit: 300m,
            StartingMonthlyBalance: 10_000m,
            EffectiveMaxRiskPct: 0.03m,
            Version: 7,
            UpdatedAtUtc: new DateTime(2026, 3, 23, 0, 0, 0, DateTimeKind.Utc),
            LockReason: null);

        var first = RiskTransitionHashBuilder.Compute(snapshot, RiskReasonCode.Accepted);
        var second = RiskTransitionHashBuilder.Compute(snapshot, RiskReasonCode.Accepted);

        Assert.Equal(first, second);
    }

    [Fact]
    public void Compute_Changes_WhenSnapshotChanges()
    {
        var left = new RiskStateSnapshot(
            ScopeKey: "acct:paper",
            SystemState: RiskSystemState.Active,
            DailyLoss: 10m,
            StartingDailyBalance: 10_000m,
            MonthlyProfit: 300m,
            StartingMonthlyBalance: 10_000m,
            EffectiveMaxRiskPct: 0.03m,
            Version: 7,
            UpdatedAtUtc: new DateTime(2026, 3, 23, 0, 0, 0, DateTimeKind.Utc),
            LockReason: null);
        var right = left with { Version = 8 };

        var leftHash = RiskTransitionHashBuilder.Compute(left, RiskReasonCode.Accepted);
        var rightHash = RiskTransitionHashBuilder.Compute(right, RiskReasonCode.Accepted);

        Assert.NotEqual(leftHash, rightHash);
    }
}
