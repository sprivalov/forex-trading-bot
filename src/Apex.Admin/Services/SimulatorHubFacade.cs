using Apex.Application.Admin;
using Apex.Admin.Testing;
using System.Collections.Generic;

namespace Apex.Admin.Services;

public sealed class SimulatorHubFacade : ISimulatorHubFacade
{
    private readonly ISimulatorRunOrchestrator _simulatorRunOrchestrator;
    private readonly SimulatorRunHistoryStore _historyStore;

    public SimulatorHubFacade(ISimulatorRunOrchestrator simulatorRunOrchestrator, SimulatorRunHistoryStore historyStore)
    {
        _simulatorRunOrchestrator = simulatorRunOrchestrator;
        _historyStore = historyStore;
    }

    public async Task<SimulatorHubRunResult> RunAsync(SimulatorHubRunInput input, CancellationToken cancellationToken)
    {
        var result = await _simulatorRunOrchestrator.RunAsync(new SimulatorRunRequest(
            input.TickCount,
            input.Atr,
            input.HighVolatilityAtrThreshold,
            input.HighVolatilityMultiplier,
            input.Headless), cancellationToken);

        _historyStore.Record(result.TickCount, result.TicksPerSecond, result.OutputHash, result.ClockMode);

        return new SimulatorHubRunResult(
            result.TickCount,
            (int)result.ProcessedTicks,
            result.EquityCurve,
            result.OutputHash,
            result.TicksPerSecond,
            result.ClockMode);
    }

    public IReadOnlyList<SimulatorRunHistoryDto> GetRunHistory(int count = 10)
        => _historyStore.GetRecent(count)
            .Select(e => new SimulatorRunHistoryDto(
                e.RunNumber, e.TickCount, e.TicksPerSecond,
                e.OutputHash, e.ClockMode, e.TimestampUtc))
            .ToList();
}
