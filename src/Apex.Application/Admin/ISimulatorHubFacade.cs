namespace Apex.Application.Admin;

public interface ISimulatorHubFacade
{
    Task<SimulatorHubRunResult> RunAsync(SimulatorHubRunInput input, CancellationToken cancellationToken);
    IReadOnlyList<SimulatorRunHistoryDto> GetRunHistory(int count = 10);
}

public sealed record SimulatorRunHistoryDto(
    int RunNumber, int TickCount, double TicksPerSecond,
    string OutputHash, string ClockMode, DateTime TimestampUtc);

public sealed record SimulatorHubRunInput(
    int TickCount,
    decimal Atr,
    decimal HighVolatilityAtrThreshold,
    decimal HighVolatilityMultiplier,
    bool Headless);

public sealed record SimulatorHubRunResult(
    int RequestedTicks,
    int ProcessedTicks,
    string ArtifactPath,
    string OutputHash,
    double TicksPerSecond,
    string Mode);
