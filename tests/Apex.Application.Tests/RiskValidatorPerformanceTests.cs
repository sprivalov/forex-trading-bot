using System.Diagnostics;
using Apex.Domain.Risk;

namespace Apex.Application.Tests;

public sealed class RiskValidatorPerformanceTests
{
    [Fact]
    public void Evaluate_AverageLatency_IsUnderFiveHundredMicroseconds()
    {
        var trade = new ProposedTrade(1.1000m, 1.0990m, 10_000m);
        var account = new AccountRiskSnapshot(
            Equity: 10_000m,
            CumulativeDailyLoss: 100m,
            StartingDailyBalance: 10_000m,
            MonthlyProfit: 200m,
            StartingMonthlyBalance: 10_000m,
            SystemState: RiskSystemState.Active);

        for (var i = 0; i < 200; i++)
        {
            _ = RiskValidator.Evaluate(trade, account);
        }

        var iterations = 5_000;
        var sw = Stopwatch.StartNew();
        for (var i = 0; i < iterations; i++)
        {
            _ = RiskValidator.Evaluate(trade, account);
        }
        sw.Stop();

        var averageMicroseconds = sw.Elapsed.TotalMilliseconds * 1000d / iterations;
        Assert.True(
            averageMicroseconds < 500d,
            $"Average latency {averageMicroseconds:F2}us exceeded 500us budget.");
    }
}
