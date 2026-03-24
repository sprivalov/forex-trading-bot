using Apex.Admin.Testing;
using Apex.Domain.Risk;
using Apex.Domain.ValueObjects;

namespace Apex.Application.Tests.Services;

public sealed class DemoSeedDataBuilderTests
{
    [Fact]
    public void BuildActiveRiskSnapshot_ReturnsActiveWithPartialDrawdown()
    {
        var now = DateTime.UtcNow;
        var snap = DemoSeedDataBuilder.BuildActiveRiskSnapshot("acct:demo", now);

        Assert.Equal(RiskSystemState.Active, snap.SystemState);
        Assert.True(snap.DailyLoss > 0, "Should have partial daily drawdown");
        Assert.True(snap.MonthlyProfit > 0, "Should have positive monthly profit");
        Assert.Equal(1, snap.Version);
        Assert.Null(snap.LockReason);
    }

    [Fact]
    public void BuildTransitionPlan_Returns6VariedTransitions()
    {
        var plan = DemoSeedDataBuilder.BuildTransitionPlan();

        Assert.Equal(6, plan.Count);
        Assert.Contains(plan, t => t.To == RiskSystemState.Locked);
        Assert.Contains(plan, t => t.Reason == RiskReasonCode.EmergencyLock);
        Assert.Contains(plan, t => t.Reason == RiskReasonCode.Accepted);
    }

    [Fact]
    public void BuildPrimaryBars_ReturnsBarsWithoutAnomalies()
    {
        var bars = DemoSeedDataBuilder.BuildPrimaryBars(new Symbol("EURUSD"), 60);

        Assert.Equal(60, bars.Count);
        Assert.All(bars, b =>
        {
            Assert.True(b.High >= b.Low);
            Assert.False(b.IsAdjusted);
        });
    }

    [Fact]
    public void BuildSecondaryBars_ContainsDeliberateAnomalies()
    {
        var bars = DemoSeedDataBuilder.BuildSecondaryBars(new Symbol("EURUSD"), 60);

        Assert.Equal(60, bars.Count);
        Assert.All(bars, b => Assert.True(b.IsAdjusted));

        var anomalyBars = bars.Where((b, i) => i % 20 == 7 || i % 20 == 14).ToList();
        var normalBars = bars.Where((b, i) => i % 20 != 7 && i % 20 != 14).ToList();

        Assert.True(anomalyBars.Count >= 4, "Should have at least 4 anomaly bars in 60");
        var avgAnomalyClose = anomalyBars.Average(b => b.Close);
        var avgNormalClose = normalBars.Average(b => b.Close);
        Assert.True(avgAnomalyClose > avgNormalClose, "Anomaly bars should have elevated closes");
    }
}
