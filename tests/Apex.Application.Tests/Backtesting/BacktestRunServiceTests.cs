using Apex.Application.Backtesting;
using Apex.Application.MarketData;
using Apex.Domain.Market;
using Apex.Domain.ValueObjects;

namespace Apex.Application.Tests.Backtesting;

public sealed class BacktestRunServiceTests
{
    [Fact]
    public async Task RunAsync_AdvancesClockOnlyAfterAllSubscribersProcessTick_InBarrierMode()
    {
        var ticks = new[]
        {
            new TickData(new Symbol("EURUSD"), 1.1000m, 1.1002m, DateTime.UtcNow)
        };
        var provider = new InlinePriceProvider(ticks);
        var clock = new VirtualClock(SimulatorClockMode.Barrier);
        var first = new RecordingSubscriber();
        var second = new RecordingSubscriber();
        var service = new BacktestRunService(provider, clock, new SpreadPolicy(0.0100m, 1.5m), [first, second]);

        await service.RunAsync(atr: 0.0001m, CancellationToken.None);

        Assert.Single(first.Processed);
        Assert.Single(second.Processed);
        Assert.Equal(1, clock.TickIndex);
    }

    [Fact]
    public async Task RunAsync_IsDeterministicForSameInput()
    {
        var timestamp = DateTime.UtcNow;
        var ticks = new[]
        {
            new TickData(new Symbol("EURUSD"), 1.1000m, 1.1002m, timestamp),
            new TickData(new Symbol("EURUSD"), 1.1001m, 1.1003m, timestamp.AddMilliseconds(1))
        };

        var run1 = await ExecuteRunAsync(ticks);
        var run2 = await ExecuteRunAsync(ticks);

        Assert.Equal(run1.EquityCurve, run2.EquityCurve);
        Assert.Equal(run1.OutputHash, run2.OutputHash);
    }

    [Fact]
    public async Task RunAsync_WithOneHundredTicks_ReturnsMatchingProcessedCount()
    {
        var ticks = Enumerable.Range(0, 100)
            .Select(i => new TickData(
                new Symbol("EURUSD"),
                1.1000m + (i * 0.00001m),
                1.1002m + (i * 0.00001m),
                DateTime.UtcNow.AddMilliseconds(i)))
            .ToArray();

        var result = await ExecuteRunAsync(ticks);

        Assert.Equal(100, result.TickCount);
    }

    private static async Task<BacktestRunResult> ExecuteRunAsync(IReadOnlyList<TickData> ticks)
    {
        var provider = new InlinePriceProvider(ticks);
        var clock = new VirtualClock(SimulatorClockMode.Deterministic);
        var subscriber = new EquityCurveSubscriber();
        var service = new BacktestRunService(provider, clock, new SpreadPolicy(0.0010m, 1.5m), [subscriber]);
        return await service.RunAsync(atr: 0.0011m, CancellationToken.None);
    }

    private sealed class InlinePriceProvider(IReadOnlyList<TickData> ticks) : IPriceProvider
    {
        public async IAsyncEnumerable<TickData> ReadTicksAsync([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
        {
            foreach (var tick in ticks)
            {
                cancellationToken.ThrowIfCancellationRequested();
                yield return tick;
                await Task.Yield();
            }
        }
    }

    private sealed class RecordingSubscriber : ITickSubscriber
    {
        public List<TickData> Processed { get; } = [];

        public ValueTask OnTickAsync(TickData tick, CancellationToken cancellationToken)
        {
            Processed.Add(tick);
            return ValueTask.CompletedTask;
        }
    }

    private sealed class EquityCurveSubscriber : ITickSubscriber
    {
        public decimal Equity { get; private set; } = 10000m;
        public List<decimal> Curve { get; } = [];

        public ValueTask OnTickAsync(TickData tick, CancellationToken cancellationToken)
        {
            var spread = tick.Ask - tick.Bid;
            Equity -= spread * 1000m;
            Curve.Add(decimal.Round(Equity, 5, MidpointRounding.ToZero));
            return ValueTask.CompletedTask;
        }
    }
}
