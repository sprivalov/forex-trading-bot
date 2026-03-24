using Apex.Application.MarketData;
using Apex.Application.Risk;
using Apex.Domain.MarketData;
using Apex.Domain.Risk;
using Apex.Domain.ValueObjects;

namespace Apex.Admin.Testing;

/// <summary>
/// Builds realistic seed data for the demo stand so all pages have
/// meaningful initial content on first load.
/// </summary>
public static class DemoSeedDataBuilder
{
    public static RiskStateSnapshot BuildActiveRiskSnapshot(string scopeKey, DateTime now)
        => new(
            scopeKey,
            RiskSystemState.Active,
            DailyLoss: 180m,
            StartingDailyBalance: 10000m,
            MonthlyProfit: 250m,
            StartingMonthlyBalance: 10000m,
            EffectiveMaxRiskPct: 0.021m,
            Version: 1,
            UpdatedAtUtc: now.AddMinutes(-30),
            LockReason: null);

    public static List<(RiskSystemState From, RiskSystemState To, RiskReasonCode Reason, TimeSpan Offset)>
        BuildTransitionPlan() =>
    [
        (RiskSystemState.Active, RiskSystemState.Active, RiskReasonCode.RiskPerTradeExceeded, TimeSpan.FromHours(-6)),
        (RiskSystemState.Active, RiskSystemState.Active, RiskReasonCode.DailyLossLimitReached, TimeSpan.FromHours(-4)),
        (RiskSystemState.Active, RiskSystemState.Locked, RiskReasonCode.EmergencyLock, TimeSpan.FromHours(-3)),
        (RiskSystemState.Locked, RiskSystemState.Active, RiskReasonCode.Accepted, TimeSpan.FromHours(-2)),
        (RiskSystemState.Active, RiskSystemState.Active, RiskReasonCode.RiskPerTradeExceeded, TimeSpan.FromHours(-1)),
        (RiskSystemState.Active, RiskSystemState.Active, RiskReasonCode.DailyLossLimitReached, TimeSpan.FromMinutes(-30)),
    ];

    public static List<DomainOhlcv> BuildPrimaryBars(Symbol symbol, int count)
    {
        var bars = new List<DomainOhlcv>(count);
        for (var i = 0; i < count; i++)
        {
            var ts = DateTime.UtcNow.Date.AddDays(-count + i);
            var basePrice = 1.0780m + (i * 0.0003m);
            bars.Add(new DomainOhlcv(symbol, basePrice, basePrice + 0.0012m,
                basePrice - 0.0008m, basePrice + 0.0001m,
                900m + i * 10, DateTime.SpecifyKind(ts, DateTimeKind.Utc), false));
        }
        return bars;
    }

    public static List<DomainOhlcv> BuildSecondaryBars(Symbol symbol, int count)
    {
        var bars = new List<DomainOhlcv>(count);
        for (var i = 0; i < count; i++)
        {
            var ts = DateTime.UtcNow.Date.AddDays(-count + i);
            var basePrice = 1.0800m + (i * 0.0003m);
            var anomalyShift = (i % 20 == 7 || i % 20 == 14) ? 0.015m : 0m;
            bars.Add(new DomainOhlcv(symbol, basePrice, basePrice + 0.0010m,
                basePrice - 0.0010m, basePrice + 0.0002m + anomalyShift,
                1000m + i, DateTime.SpecifyKind(ts, DateTimeKind.Utc), true));
        }
        return bars;
    }
}
