namespace Apex.Admin.Testing;

public sealed record SimulatorRunRequest(
    int TickCount,
    decimal Atr,
    decimal HighVolatilityAtrThreshold,
    decimal HighVolatilityMultiplier,
    bool Headless = false);

public sealed record SimulatorRunResponse(
    int TickCount,
    long ProcessedTicks,
    string EquityCurve,
    string OutputHash,
    double TicksPerSecond,
    string ClockMode);
