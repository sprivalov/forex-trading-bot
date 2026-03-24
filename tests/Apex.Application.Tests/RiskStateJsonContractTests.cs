using Apex.Domain.Risk;
using Apex.Infrastructure.Risk;

namespace Apex.Application.Tests;

public sealed class RiskStateJsonContractTests
{
    [Fact]
    public void SerializeSnapshot_UsesPinnedCamelCaseContract()
    {
        var snapshot = new RiskStateSnapshot(
            ScopeKey: "acct:paper",
            SystemState: RiskSystemState.Active,
            DailyLoss: 10m,
            StartingDailyBalance: 10_000m,
            MonthlyProfit: 50m,
            StartingMonthlyBalance: 10_000m,
            EffectiveMaxRiskPct: 0.03m,
            Version: 2,
            UpdatedAtUtc: new DateTime(2026, 3, 23, 0, 0, 0, DateTimeKind.Utc),
            LockReason: null);

        var json = RiskStateJsonContract.SerializeSnapshot(snapshot);

        Assert.Contains("\"version\":", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"Version\":", json, StringComparison.Ordinal);
    }
}
