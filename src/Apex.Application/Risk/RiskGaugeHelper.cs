using Apex.Domain.Risk;

namespace Apex.Application.Risk;

public static class RiskGaugeHelper
{
    public const double SingleTradeLimitPct = 3.0;
    public const double DailyLimitPct = 5.0;
    public const double MonthlyLimitPct = 7.0;

    public static double GetSingleTradeRiskPercent(decimal equity, decimal stopDistance, decimal volume)
    {
        if (equity <= 0 || stopDistance <= 0 || volume <= 0)
            return 0;
        return (double)((stopDistance * volume) / equity * 100m);
    }

    public static double GetSingleTradeUtilizationPercent(decimal equity, decimal stopDistance, decimal volume)
        => GetLimitUtilizationPercent(GetSingleTradeRiskPercent(equity, stopDistance, volume), SingleTradeLimitPct);

    public static double GetSingleTradeUtilizationPercentFromRiskPercent(decimal riskPct)
        => GetLimitUtilizationPercent((double)riskPct, SingleTradeLimitPct);

    /// <summary>
    /// Computes daily drawdown utilization as percentage of 5% limit (0-100).
    /// </summary>
    public static double GetDailyUtilizationPercent(RiskStateSnapshot snapshot)
    {
        if (snapshot.StartingDailyBalance <= 0)
        {
            return 0;
        }

        var pct = (double)(snapshot.DailyLoss / snapshot.StartingDailyBalance * 100);
        return GetLimitUtilizationPercent(pct, DailyLimitPct);
    }

    /// <summary>
    /// Computes monthly drawdown utilization as percentage of 7% limit (0-100).
    /// Uses |MonthlyProfit| when negative as loss.
    /// </summary>
    public static double GetMonthlyUtilizationPercent(RiskStateSnapshot snapshot)
    {
        if (snapshot.StartingMonthlyBalance <= 0)
        {
            return 0;
        }

        var monthlyLoss = snapshot.MonthlyProfit < 0 ? -snapshot.MonthlyProfit : 0;
        var pct = (double)(monthlyLoss / snapshot.StartingMonthlyBalance * 100);
        return GetLimitUtilizationPercent(pct, MonthlyLimitPct);
    }

    /// <summary>
    /// Returns Success (&lt;60%), Warning (60-90%), or Error (&gt;90%).
    /// </summary>
    public static string GetGaugeSeverity(double utilizationPercent)
    {
        if (utilizationPercent < 60)
        {
            return "Success";
        }

        if (utilizationPercent < 90)
        {
            return "Warning";
        }

        return "Error";
    }

    private static double GetLimitUtilizationPercent(double pct, double limitPct)
    {
        var utilization = (pct / limitPct) * 100;
        return Math.Min(100, Math.Max(0, utilization));
    }
}
