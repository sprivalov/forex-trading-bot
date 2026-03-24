using Apex.Admin.Testing;
using Apex.Application.Backtesting;
using Apex.Domain.Market;
using Apex.Infrastructure.Backtesting;

namespace Apex.Admin.Services;

public sealed class SimulatorRunOrchestrator : ISimulatorRunOrchestrator
{
    public async Task<SimulatorRunResponse> RunAsync(SimulatorRunRequest request, CancellationToken cancellationToken)
    {
        var tickCount = Math.Clamp(request.TickCount, 10, 1_000_000);
        var binary = SimulatorRunHelpers.BuildSyntheticBinaryTicks(tickCount, CustomBinaryTickDecoder.RecordSizeBytes);
        await using var stream = new MemoryStream(binary, writable: false);

        var provider = new HistoricalBinaryProvider(stream, new CustomBinaryTickDecoder(), pipScale: 100000m);
        var clock = new VirtualClock(SimulatorClockMode.Deterministic);
        var subscriber = new SharedEquityCurveSubscriber();
        var spreadPolicy = new SpreadPolicy(request.HighVolatilityAtrThreshold, request.HighVolatilityMultiplier);
        var service = new BacktestRunService(provider, clock, spreadPolicy, [subscriber]);
        var runOptions = request.Headless ? BacktestRunOptions.Headless : BacktestRunOptions.Default;
        var startedAt = DateTime.UtcNow;
        var result = await service.RunAsync(request.Atr, cancellationToken, runOptions);
        var elapsedSeconds = Math.Max(0.000001, (DateTime.UtcNow - startedAt).TotalSeconds);
        var ticksPerSecond = result.TickCount / elapsedSeconds;

        return new SimulatorRunResponse(
            tickCount,
            result.TickCount,
            SimulatorRunHelpers.SerializeEquityCurve(subscriber.Curve),
            result.OutputHash,
            ticksPerSecond,
            clock.Mode.ToString());
    }
}
