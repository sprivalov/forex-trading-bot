using Apex.Domain.Risk;

namespace Apex.Application.Tests;

public sealed class RiskValidatorTests
{
    [Fact]
    public void Evaluate_AllowsTrade_WhenWithinThreePercentRisk()
    {
        var trade = new ProposedTrade(1.1000m, 1.0970m, 10_000m);
        var account = new AccountRiskSnapshot(
            Equity: 10_000m,
            CumulativeDailyLoss: 100m,
            StartingDailyBalance: 10_000m,
            MonthlyProfit: 100m,
            StartingMonthlyBalance: 10_000m,
            SystemState: RiskSystemState.Active);

        var decision = RiskValidator.Evaluate(trade, account);

        Assert.True(decision.IsAccepted);
        Assert.Equal(RiskSystemState.Active, decision.NextState);
        Assert.Equal(0.03m, decision.EffectiveMaxRiskPct);
        Assert.Equal(RiskReasonCode.Accepted, decision.ReasonCode);
    }

    [Fact]
    public void Evaluate_RejectsAndLocks_WhenDailyLossReachedFivePercent()
    {
        var trade = new ProposedTrade(1.1000m, 1.0970m, 10_000m);
        var account = new AccountRiskSnapshot(
            Equity: 10_000m,
            CumulativeDailyLoss: 500m,
            StartingDailyBalance: 10_000m,
            MonthlyProfit: 100m,
            StartingMonthlyBalance: 10_000m,
            SystemState: RiskSystemState.Active);

        var decision = RiskValidator.Evaluate(trade, account);

        Assert.False(decision.IsAccepted);
        Assert.Equal(RiskSystemState.Locked, decision.NextState);
        Assert.Equal(RiskReasonCode.DailyLossLimitReached, decision.ReasonCode);
    }

    [Fact]
    public void Evaluate_UsesOnePercentRisk_WhenMonthlyProfitReachedSevenPercent()
    {
        var trade = new ProposedTrade(1.1000m, 1.0890m, 10_000m);
        var account = new AccountRiskSnapshot(
            Equity: 10_000m,
            CumulativeDailyLoss: 100m,
            StartingDailyBalance: 10_000m,
            MonthlyProfit: 700m,
            StartingMonthlyBalance: 10_000m,
            SystemState: RiskSystemState.Active);

        var decision = RiskValidator.Evaluate(trade, account);

        Assert.False(decision.IsAccepted);
        Assert.Equal(RiskSystemState.CapitalPreservation, decision.NextState);
        Assert.Equal(0.01m, decision.EffectiveMaxRiskPct);
    }

    [Fact]
    public void Evaluate_IsDeterministic_ForSameInput()
    {
        var trade = new ProposedTrade(1.1000m, 1.0990m, 10_000m);
        var account = new AccountRiskSnapshot(
            Equity: 10_000m,
            CumulativeDailyLoss: 100m,
            StartingDailyBalance: 10_000m,
            MonthlyProfit: 650m,
            StartingMonthlyBalance: 10_000m,
            SystemState: RiskSystemState.Active);

        var first = RiskValidator.Evaluate(trade, account);
        var second = RiskValidator.Evaluate(trade, account);

        Assert.Equal(first, second);
    }
}
