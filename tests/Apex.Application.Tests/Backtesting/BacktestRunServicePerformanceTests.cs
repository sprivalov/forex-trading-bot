using System.Diagnostics;
using Apex.Application.Backtesting;
using Apex.Application.MarketData;
using Apex.Domain.Market;
using Apex.Domain.ValueObjects;
using Xunit.Abstractions;

namespace Apex.Application.Tests.Backtesting;

public sealed class BacktestRunServicePerformanceTests
{
    private readonly ITestOutputHelper _output;

    public BacktestRunServicePerformanceTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public async Task RunAsync_HeadlessMode_DoesNotEmitArtifacts()
    {
        var ticks = BuildTicks(1_000);
        var provider = new ArrayPriceProvider(ticks);
        var clock = new VirtualClock(SimulatorClockMode.Deterministic);
        var subscriber = new NoopSubscriber();
        var service = new BacktestRunService(provider, clock, new SpreadPolicy(0.0010m, 1.5m), [subscriber]);

        var result = await service.RunAsync(
            atr: 0.0001m,
            cancellationToken: CancellationToken.None,
            options: BacktestRunOptions.Headless);

        Assert.Equal(1_000, result.TickCount);
        Assert.Equal(string.Empty, result.EquityCurve);
        Assert.Equal(string.Empty, result.OutputHash);
    }

    [Fact]
    public async Task RunAsync_HeadlessThroughput_ReportsMetric_AndUsesNonCiBudget()
    {
        if (IsCiEnvironment())
        {
            _output.WriteLine("Skipping strict throughput assertion in CI environment.");
            return;
        }

        var ticks = BuildTicks(250_000);
        var provider = new ArrayPriceProvider(ticks);
        var clock = new VirtualClock(SimulatorClockMode.Deterministic);
        var subscriber = new NoopSubscriber();
        var service = new BacktestRunService(provider, clock, new SpreadPolicy(0.0010m, 1.5m), [subscriber]);

        var sw = Stopwatch.StartNew();
        var result = await service.RunAsync(
            atr: 0.0001m,
            cancellationToken: CancellationToken.None,
            options: BacktestRunOptions.Headless);
        sw.Stop();

        var ticksPerSecond = result.TickCount / Math.Max(0.000001d, sw.Elapsed.TotalSeconds);
        _output.WriteLine($"Measured headless throughput: {ticksPerSecond:F0} ticks/s");
        Assert.True(
            ticksPerSecond >= 250_000d,
            $"Headless throughput {ticksPerSecond:F0} ticks/s did not meet 250,000 ticks/s non-CI budget.");
    }

    private static bool IsCiEnvironment()
    {
        var ci = Environment.GetEnvironmentVariable("CI");
        return string.Equals(ci, "1", StringComparison.OrdinalIgnoreCase)
            || string.Equals(ci, "true", StringComparison.OrdinalIgnoreCase);
    }

    private static TickData[] BuildTicks(int count)
    {
        var ticks = new TickData[count];
        var ts = DateTime.UtcNow;
        var symbol = new Symbol("EURUSD");
        for (var i = 0; i < count; i++)
        {
            ticks[i] = new TickData(symbol, 1.1000m, 1.1002m, ts.AddTicks(i));
        }

        return ticks;
    }

    private sealed class ArrayPriceProvider(TickData[] ticks) : IPriceProvider
    {
        public async IAsyncEnumerable<TickData> ReadTicksAsync(
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
        {
            foreach (var tick in ticks)
            {
                cancellationToken.ThrowIfCancellationRequested();
                yield return tick;
            }

            await Task.CompletedTask;
        }
    }

    private sealed class NoopSubscriber : ITickSubscriber
    {
        public ValueTask OnTickAsync(TickData tick, CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }
}
