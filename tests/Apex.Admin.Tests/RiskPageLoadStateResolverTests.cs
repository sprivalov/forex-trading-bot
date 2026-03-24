using Apex.Admin.Pages;
using Apex.Domain.Risk;

namespace Apex.Admin.Tests;

public sealed class RiskPageLoadStateResolverTests
{
    [Fact]
    public void Resolve_ReturnsLoading_WhenInitialLoadNotCompleted()
    {
        var result = RiskPageLoadStateResolver.Resolve(initialLoadCompleted: false, loadFailed: false, stateSnapshot: null);

        Assert.Equal(RiskPageLoadState.Loading, result);
    }

    [Fact]
    public void Resolve_ReturnsFailed_WhenInitialLoadCompletedAndLoadFailed()
    {
        var result = RiskPageLoadStateResolver.Resolve(initialLoadCompleted: true, loadFailed: true, stateSnapshot: null);

        Assert.Equal(RiskPageLoadState.Failed, result);
    }

    [Fact]
    public void Resolve_ReturnsSnapshot_WhenInitialLoadCompletedAndSnapshotExists()
    {
        var snapshot = new RiskStateSnapshot(
            ScopeKey: "acct:demo",
            SystemState: RiskSystemState.Active,
            DailyLoss: 0m,
            StartingDailyBalance: 10_000m,
            MonthlyProfit: 0m,
            StartingMonthlyBalance: 10_000m,
            EffectiveMaxRiskPct: 3m,
            Version: 1,
            UpdatedAtUtc: DateTime.UtcNow,
            LockReason: null);

        var result = RiskPageLoadStateResolver.Resolve(initialLoadCompleted: true, loadFailed: false, stateSnapshot: snapshot);

        Assert.Equal(RiskPageLoadState.Snapshot, result);
    }

    [Fact]
    public void Resolve_ReturnsEmpty_WhenInitialLoadCompletedAndSnapshotMissing()
    {
        var result = RiskPageLoadStateResolver.Resolve(initialLoadCompleted: true, loadFailed: false, stateSnapshot: null);

        Assert.Equal(RiskPageLoadState.Empty, result);
    }
}
