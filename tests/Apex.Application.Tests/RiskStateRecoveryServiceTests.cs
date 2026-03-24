using Apex.Application.Risk;
using Apex.Domain.Risk;

namespace Apex.Application.Tests;

public sealed class RiskStateRecoveryServiceTests
{
    [Fact]
    public async Task RecoverAsync_LoadsPersistedLockedState()
    {
        var snapshot = new RiskStateSnapshot(
            ScopeKey: "acct:paper",
            SystemState: RiskSystemState.Locked,
            DailyLoss: 500m,
            StartingDailyBalance: 10_000m,
            MonthlyProfit: 200m,
            StartingMonthlyBalance: 10_000m,
            EffectiveMaxRiskPct: 0.03m,
            Version: 2,
            UpdatedAtUtc: DateTime.UtcNow,
            LockReason: RiskReasonCode.DailyLossLimitReached);
        var repository = new FakeRiskStateRepository(snapshot);
        var runtime = new InMemoryRiskRuntimeState();
        var service = new RiskStateRecoveryService(repository, runtime);

        await service.RecoverAsync("acct:paper", CancellationToken.None);

        Assert.True(runtime.IsTradingLocked);
        Assert.Equal(RiskSystemState.Locked, runtime.CurrentSnapshot.SystemState);
        Assert.Equal("RecoveredLocked", runtime.StartupRecoveryStatus);
    }

    [Fact]
    public async Task RecoverAsync_UsesDefaultSnapshot_WhenStateMissing()
    {
        var repository = new FakeRiskStateRepository(null);
        var runtime = new InMemoryRiskRuntimeState();
        var service = new RiskStateRecoveryService(repository, runtime);

        await service.RecoverAsync("acct:new", CancellationToken.None);

        Assert.False(runtime.IsTradingLocked);
        Assert.Equal("acct:new", runtime.CurrentSnapshot.ScopeKey);
        Assert.Equal("RecoveredReady", runtime.StartupRecoveryStatus);
    }

    private sealed class FakeRiskStateRepository : IRiskStateRepository
    {
        private readonly RiskStateSnapshot? _snapshot;

        public FakeRiskStateRepository(RiskStateSnapshot? snapshot)
        {
            _snapshot = snapshot;
        }

        public ValueTask<RiskStateSnapshot?> GetAsync(string scopeKey, CancellationToken cancellationToken)
            => ValueTask.FromResult(_snapshot);

        public ValueTask<IReadOnlyList<RiskStateTransitionEvent>> GetTransitionHistoryAsync(
            string scopeKey,
            int count,
            CancellationToken cancellationToken)
            => ValueTask.FromResult<IReadOnlyList<RiskStateTransitionEvent>>([]);

        public ValueTask<bool> TryTransitionAsync(
            string scopeKey,
            long expectedVersion,
            RiskStateTransitionCommand transitionCommand,
            CancellationToken cancellationToken)
            => ValueTask.FromResult(true);

        public ValueTask ForceLockAsync(string scopeKey, RiskReasonCode reasonCode, CancellationToken cancellationToken)
            => ValueTask.CompletedTask;
    }
}
