using Apex.Application.Risk;
using Apex.Domain.Risk;

namespace Apex.Application.Tests;

public sealed class RiskGaugeHelperTests
{
    private static RiskStateSnapshot Snapshot(
        decimal dailyLoss,
        decimal startingDailyBalance,
        decimal monthlyProfit,
        decimal startingMonthlyBalance)
        => new(
            ScopeKey: "test",
            SystemState: RiskSystemState.Active,
            DailyLoss: dailyLoss,
            StartingDailyBalance: startingDailyBalance,
            MonthlyProfit: monthlyProfit,
            StartingMonthlyBalance: startingMonthlyBalance,
            EffectiveMaxRiskPct: 0.03m,
            Version: 1,
            UpdatedAtUtc: DateTime.UtcNow,
            LockReason: null);

    [Theory]
    [InlineData(0, 10000, 0)]
    [InlineData(250, 10000, 50)]
    [InlineData(500, 10000, 100)]
    [InlineData(300, 10000, 60)]
    [InlineData(450, 10000, 90)]
    public void GetDailyUtilizationPercent_ReturnsExpected(double dailyLoss, double startBalance, double expectedUtilization)
    {
        var s = Snapshot((decimal)dailyLoss, (decimal)startBalance, 0, 10000);
        var actual = RiskGaugeHelper.GetDailyUtilizationPercent(s);
        Assert.Equal(expectedUtilization, actual, 1);
    }

    [Theory]
    [InlineData(0, "Success")]
    [InlineData(59, "Success")]
    [InlineData(60, "Warning")]
    [InlineData(89, "Warning")]
    [InlineData(90, "Error")]
    [InlineData(100, "Error")]
    public void GetGaugeSeverity_ReturnsCorrectAtBoundaries(double utilization, string expected)
    {
        var actual = RiskGaugeHelper.GetGaugeSeverity(utilization);
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(0, 10000, 0)]
    [InlineData(350, 10000, 50)]
    [InlineData(700, 10000, 100)]
    public void GetMonthlyUtilizationPercent_WhenMonthlyProfitNegative_ReturnsExpected(double monthlyLoss, double startBalance, double expectedUtilization)
    {
        var s = Snapshot(0, 10000, -(decimal)monthlyLoss, (decimal)startBalance);
        var actual = RiskGaugeHelper.GetMonthlyUtilizationPercent(s);
        Assert.Equal(expectedUtilization, actual, 1);
    }

    [Fact]
    public void GetMonthlyUtilizationPercent_WhenMonthlyProfitPositive_ReturnsZero()
    {
        var s = Snapshot(0, 10000, 500, 10000);
        var actual = RiskGaugeHelper.GetMonthlyUtilizationPercent(s);
        Assert.Equal(0, actual);
    }

    [Fact]
    public void GetDailyUtilizationPercent_WhenStartingBalanceZero_ReturnsZero()
    {
        var s = Snapshot(500, 0, 0, 10000);
        var actual = RiskGaugeHelper.GetDailyUtilizationPercent(s);
        Assert.Equal(0, actual);
    }

    [Theory]
    [InlineData(10000, 0.0000, 10000, 0)]
    [InlineData(10000, 0.018, 10000, 60)]
    [InlineData(10000, 0.027, 10000, 90)]
    [InlineData(10000, 0.03, 10000, 100)]
    public void GetSingleTradeUtilizationPercent_ReturnsExpected(double equity, double stopDistance, double volume, double expectedUtilization)
    {
        var actual = RiskGaugeHelper.GetSingleTradeUtilizationPercent((decimal)equity, (decimal)stopDistance, (decimal)volume);
        Assert.Equal(expectedUtilization, actual, 1);
    }

    [Theory]
    [InlineData(0, 0.03, 10000)]
    [InlineData(10000, 0, 10000)]
    [InlineData(10000, 0.03, 0)]
    public void GetSingleTradeRiskPercent_WhenInputsInvalid_ReturnsZero(double equity, double stopDistance, double volume)
    {
        var actual = RiskGaugeHelper.GetSingleTradeRiskPercent((decimal)equity, (decimal)stopDistance, (decimal)volume);
        Assert.Equal(0, actual);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1.8, 60)]
    [InlineData(2.7, 90)]
    [InlineData(3.0, 100)]
    public void GetSingleTradeUtilizationPercentFromRiskPercent_ReturnsExpected(double riskPct, double expectedUtilization)
    {
        var actual = RiskGaugeHelper.GetSingleTradeUtilizationPercentFromRiskPercent((decimal)riskPct);
        Assert.Equal(expectedUtilization, actual, 1);
    }
}
