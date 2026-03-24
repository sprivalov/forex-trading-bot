using Apex.Admin.Services;

namespace Apex.Admin.Tests.Services;

public sealed class DemoRiskMathTests
{
    [Fact]
    public void ComputeEffectiveRiskPct_WhenStartingDailyBalanceIsZero_ReturnsConservativeMinimum()
    {
        var effectiveRisk = DemoRiskMath.ComputeEffectiveRiskPct(
            baseRiskPct: 0.03m,
            dailyLoss: 100m,
            startingDailyBalance: 0m);

        Assert.Equal(0.005m, effectiveRisk);
    }

    [Fact]
    public void ComputeEffectiveRiskPct_WhenStartingDailyBalanceIsPositive_UsesExistingFormula()
    {
        var effectiveRisk = DemoRiskMath.ComputeEffectiveRiskPct(
            baseRiskPct: 0.03m,
            dailyLoss: 100m,
            startingDailyBalance: 10_000m);

        Assert.Equal(0.029m, effectiveRisk);
    }
}
