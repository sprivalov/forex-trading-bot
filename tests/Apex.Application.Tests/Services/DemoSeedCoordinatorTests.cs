using Apex.Admin.Services;
using Apex.Application.Admin;

namespace Apex.Application.Tests.Services;

public sealed class DemoSeedCoordinatorTests
{
    [Fact]
    public async Task ExecuteAsync_ReturnsFailedResultAndPersistsCheckpoint_WhenActionThrows()
    {
        var store = new InMemoryCheckpointStore();
        var coordinator = new DemoSeedCoordinator(store);

        var result = await coordinator.ExecuteAsync(
            "acct:demo",
            async (state, cancellationToken) =>
            {
                state.SimulatorStepDone = true;
                state.LastAttemptedStep = "Bars";
                await coordinator.SaveProgressAsync("acct:demo", state, cancellationToken);
                throw new InvalidOperationException("boom");
            },
            CancellationToken.None);

        Assert.False(result.Completed);
        Assert.Equal("Failed", result.Status);
        Assert.Equal("Bars", result.FailedStep);
        var checkpoint = await store.GetAsync("acct:demo", CancellationToken.None);
        Assert.NotNull(checkpoint);
        Assert.Equal("Failed", checkpoint!.Status);
        Assert.True(checkpoint.SimulatorStepDone);
    }

    [Fact]
    public async Task ExecuteAsync_SkipsAction_WhenCheckpointAlreadyCompleted()
    {
        var store = new InMemoryCheckpointStore();
        await store.SaveAsync(new DemoSeedCheckpoint(
            ScopeKey: "acct:demo",
            SimulatorStepDone: true,
            RiskTransitionsStepDone: true,
            BarsStepDone: true,
            AuditStepDone: true,
            Completed: true,
            Status: "Completed",
            FailedStep: null,
            Message: null,
            UpdatedAtUtc: DateTime.UtcNow), CancellationToken.None);
        var coordinator = new DemoSeedCoordinator(store);
        var called = false;

        var result = await coordinator.ExecuteAsync(
            "acct:demo",
            (state, _) =>
            {
                called = true;
                return Task.FromResult(new DemoSeedResult(true, "acct:demo", 5, true, 60, 1000, "hash"));
            },
            CancellationToken.None);

        Assert.False(called);
        Assert.True(result.Completed);
    }

    private sealed class InMemoryCheckpointStore : IDemoSeedCheckpointStore
    {
        private readonly Dictionary<string, DemoSeedCheckpoint> _checkpoints = [];

        public Task<DemoSeedCheckpoint?> GetAsync(string scopeKey, CancellationToken cancellationToken)
            => Task.FromResult(_checkpoints.TryGetValue(scopeKey, out var value) ? value : null);

        public Task SaveAsync(DemoSeedCheckpoint checkpoint, CancellationToken cancellationToken)
        {
            _checkpoints[checkpoint.ScopeKey] = checkpoint;
            return Task.CompletedTask;
        }
    }
}
