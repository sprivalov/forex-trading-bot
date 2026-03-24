using Apex.Application.Shutdown;

namespace Apex.Application.Tests;

public sealed class ShutdownCoordinatorTests
{
    [Fact]
    public async Task StopAsync_ExecutesGracefulShutdownInRequiredOrder()
    {
        var steps = new List<string>();
        var coordinator = new ShutdownCoordinator(
            new FakeIngestion(steps),
            new FakeRiskFlusher(steps),
            new FakeFixSessionManager(steps));

        await coordinator.StopAsync(CancellationToken.None);

        Assert.Equal(["channel-stopped", "risk-flushed", "fix-logged-out"], steps);
    }

    private sealed class FakeIngestion(List<string> steps) : IIngestionChannelController
    {
        public void StopWriter() => steps.Add("channel-stopped");
    }

    private sealed class FakeRiskFlusher(List<string> steps) : IRiskStateFlusher
    {
        public Task FlushAsync(CancellationToken cancellationToken)
        {
            steps.Add("risk-flushed");
            return Task.CompletedTask;
        }
    }

    private sealed class FakeFixSessionManager(List<string> steps) : IFixSessionManager
    {
        public bool IsConnected => true;
        public FixSessionHealthSnapshot GetHealthSnapshot() => new(true, false, 0, 0);

        public Task StartAsync(CancellationToken cancellationToken)
            => Task.CompletedTask;

        public Task LogoutAsync(CancellationToken cancellationToken)
        {
            steps.Add("fix-logged-out");
            return Task.CompletedTask;
        }
    }
}
