using System.Reflection;
using System.Threading.Channels;
using Apex.Application.MarketData;
using Apex.Application.Orchestration;
using Apex.Application.Risk;
using Apex.Application.Shutdown;
using Apex.Contracts.Configuration;
using Apex.Domain.Risk;
using Apex.Engine.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;

namespace Apex.Application.Tests;

public sealed class TradingEngineLockModeTests
{
    [Fact]
    public async Task ExecuteAsync_DoesNotThrow_WhenRecoveredStateIsLocked()
    {
        var channel = Channel.CreateUnbounded<TickData>();
        var orchestrator = new StrategyOrchestrator(channel.Reader, new FakeLivePriceSink());
        var shutdown = new ShutdownCoordinator(new FakeIngestion(), new FakeRiskFlusher(), new FakeFixSessionManager());
        var runtime = new InMemoryRiskRuntimeState();
        runtime.SetCurrentSnapshot(new RiskStateSnapshot(
            ScopeKey: "acct:paper",
            SystemState: RiskSystemState.Locked,
            DailyLoss: 500m,
            StartingDailyBalance: 10_000m,
            MonthlyProfit: 100m,
            StartingMonthlyBalance: 10_000m,
            EffectiveMaxRiskPct: 0.03m,
            Version: 2,
            UpdatedAtUtc: DateTime.UtcNow,
            LockReason: RiskReasonCode.DailyLossLimitReached));

        var engineAssembly = typeof(AiModeSecurityGuard).Assembly;
        var engineType = engineAssembly.GetType("Apex.Engine.Services.TradingEngineService", throwOnError: true)!;
        var loggerType = typeof(NullLogger<>).MakeGenericType(engineType);
        var logger = loggerType.GetField("Instance", BindingFlags.Public | BindingFlags.Static)?.GetValue(null)
            ?? loggerType.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
        var service = (BackgroundService)Activator.CreateInstance(
            engineType,
            orchestrator,
            shutdown,
            runtime,
            new FakeFixSessionManager(),
            logger!)!;
        var executeMethod = engineType.GetMethod("ExecuteAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

        var task = (Task)executeMethod.Invoke(service, [CancellationToken.None])!;
        await task;

        Assert.True(task.IsCompletedSuccessfully);
    }

    private sealed class FakeLivePriceSink : ILivePriceSink
    {
        public ValueTask PublishAsync(TickData tickData, CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }

    private sealed class FakeIngestion : IIngestionChannelController
    {
        public void StopWriter()
        {
        }
    }

    private sealed class FakeRiskFlusher : IRiskStateFlusher
    {
        public Task FlushAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class FakeFixSessionManager : IFixSessionManager
    {
        public bool IsConnected => true;
        public FixSessionHealthSnapshot GetHealthSnapshot() => new(true, false, 0, 0);

        public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task LogoutAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
