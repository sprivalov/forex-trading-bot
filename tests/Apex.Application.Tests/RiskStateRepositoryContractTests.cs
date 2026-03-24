using Apex.Application.Risk;
using Apex.Domain.Risk;

namespace Apex.Application.Tests;

public sealed class RiskStateRepositoryContractTests
{
    [Fact]
    public async Task TryTransitionAsync_FailsDeterministically_WhenExpectedVersionIsStale()
    {
        var repository = new InMemoryCasRepository();
        var initial = RiskStateFactory.CreateDefault("acct:paper");
        await repository.TryTransitionAsync(
            "acct:paper",
            0,
            BuildCommand(initial with { Version = 1 }, initial.SystemState, RiskSystemState.Active, RiskReasonCode.Accepted),
            CancellationToken.None);

        var staleAttempt = await repository.TryTransitionAsync(
            "acct:paper",
            0,
            BuildCommand(initial with { Version = 2 }, initial.SystemState, RiskSystemState.Active, RiskReasonCode.Accepted),
            CancellationToken.None);

        Assert.False(staleAttempt);
    }

    [Fact]
    public async Task GetTransitionHistoryAsync_ReturnsEventsOrderedByTimestampDesc()
    {
        var repository = new InMemoryCasRepository();
        var initial = RiskStateFactory.CreateDefault("acct:test");
        await repository.TryTransitionAsync(
            "acct:test",
            0,
            BuildCommand(initial with { Version = 1 }, initial.SystemState, RiskSystemState.Active, RiskReasonCode.Accepted),
            CancellationToken.None);
        await repository.TryTransitionAsync(
            "acct:test",
            1,
            BuildCommand(initial with { Version = 2, SystemState = RiskSystemState.Active }, RiskSystemState.Active, RiskSystemState.Active, RiskReasonCode.Accepted),
            CancellationToken.None);
        await repository.ForceLockAsync("acct:test", RiskReasonCode.EmergencyLock, CancellationToken.None);

        var history = await repository.GetTransitionHistoryAsync("acct:test", 50, CancellationToken.None);

        Assert.True(history.Count >= 2);
        for (var i = 0; i < history.Count - 1; i++)
        {
            Assert.True(history[i].CreatedAtUtc >= history[i + 1].CreatedAtUtc, "Events should be ordered by CreatedAtUtc descending.");
        }
    }

    [Fact]
    public async Task ForceLockAsync_PersistsLockedState()
    {
        var repository = new InMemoryCasRepository();

        await repository.ForceLockAsync("acct:paper", RiskReasonCode.EmergencyLock, CancellationToken.None);
        var snapshot = await repository.GetAsync("acct:paper", CancellationToken.None);

        Assert.NotNull(snapshot);
        Assert.Equal(RiskSystemState.Locked, snapshot.Value.SystemState);
        Assert.Equal(RiskReasonCode.EmergencyLock, snapshot.Value.LockReason);
    }

    [Fact]
    public async Task GetTransitionHistoryAsync_RespectsRequestedCount()
    {
        var repository = new InMemoryCasRepository();
        var initial = RiskStateFactory.CreateDefault("acct:cap");
        await repository.TryTransitionAsync(
            "acct:cap",
            0,
            BuildCommand(initial with { Version = 1 }, initial.SystemState, RiskSystemState.Active, RiskReasonCode.Accepted),
            CancellationToken.None);
        await repository.TryTransitionAsync(
            "acct:cap",
            1,
            BuildCommand(initial with { Version = 2 }, RiskSystemState.Active, RiskSystemState.Active, RiskReasonCode.Accepted),
            CancellationToken.None);
        await repository.ForceLockAsync("acct:cap", RiskReasonCode.EmergencyLock, CancellationToken.None);

        var history = await repository.GetTransitionHistoryAsync("acct:cap", 2, CancellationToken.None);

        Assert.Equal(2, history.Count);
        Assert.True(history[0].CreatedAtUtc >= history[1].CreatedAtUtc);
    }

    private static RiskStateTransitionCommand BuildCommand(
        RiskStateSnapshot snapshot,
        RiskSystemState from,
        RiskSystemState to,
        RiskReasonCode reasonCode)
        => new(
            snapshot,
            new RiskStateTransitionEvent(
                EventId: Guid.NewGuid().ToString("N"),
                ScopeKey: snapshot.ScopeKey,
                FromState: from,
                ToState: to,
                ReasonCode: reasonCode,
                InputHash: "test-hash",
                CreatedAtUtc: DateTime.UtcNow));

    private sealed class InMemoryCasRepository : IRiskStateRepository
    {
        private readonly Dictionary<string, RiskStateSnapshot> _state = [];
        private readonly Dictionary<string, List<RiskStateTransitionEvent>> _events = [];

        public ValueTask<RiskStateSnapshot?> GetAsync(string scopeKey, CancellationToken cancellationToken)
            => ValueTask.FromResult(_state.TryGetValue(scopeKey, out var snapshot) ? snapshot : (RiskStateSnapshot?)null);

        public ValueTask<IReadOnlyList<RiskStateTransitionEvent>> GetTransitionHistoryAsync(
            string scopeKey,
            int count,
            CancellationToken cancellationToken)
        {
            if (!_events.TryGetValue(scopeKey, out var list))
            {
                return ValueTask.FromResult<IReadOnlyList<RiskStateTransitionEvent>>([]);
            }

            var taken = list.TakeLast(count).Reverse().ToList();
            return ValueTask.FromResult<IReadOnlyList<RiskStateTransitionEvent>>(taken);
        }

        public ValueTask<bool> TryTransitionAsync(
            string scopeKey,
            long expectedVersion,
            RiskStateTransitionCommand transitionCommand,
            CancellationToken cancellationToken)
        {
            if (_state.TryGetValue(scopeKey, out var current) && current.Version != expectedVersion)
            {
                return ValueTask.FromResult(false);
            }

            if (!_state.ContainsKey(scopeKey) && expectedVersion != 0)
            {
                return ValueTask.FromResult(false);
            }

            _state[scopeKey] = transitionCommand.Snapshot;
            if (!_events.TryGetValue(scopeKey, out var events))
            {
                events = [];
                _events[scopeKey] = events;
            }
            events.Add(transitionCommand.TransitionEvent);
            return ValueTask.FromResult(true);
        }

        public async ValueTask ForceLockAsync(string scopeKey, RiskReasonCode reasonCode, CancellationToken cancellationToken)
        {
            var current = await GetAsync(scopeKey, cancellationToken)
                ?? RiskStateFactory.CreateDefault(scopeKey);
            var next = current with
            {
                SystemState = RiskSystemState.Locked,
                LockReason = reasonCode,
                Version = current.Version + 1,
                UpdatedAtUtc = DateTime.UtcNow
            };
            _state[scopeKey] = next;
            var evt = new RiskStateTransitionEvent(
                Guid.NewGuid().ToString("N"),
                scopeKey,
                current.SystemState,
                RiskSystemState.Locked,
                reasonCode,
                "force-lock-hash",
                DateTime.UtcNow);
            if (!_events.TryGetValue(scopeKey, out var events))
            {
                events = [];
                _events[scopeKey] = events;
            }
            events.Add(evt);
        }
    }
}
