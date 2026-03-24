namespace Apex.Infrastructure.MarketData;

public sealed class DukascopyHistoricalClientOptions
{
    public bool UseMock { get; init; }

    public string FixtureDirectory { get; init; } = "data/fixtures/dukascopy";

    public string BaseUrl { get; init; } = "https://datafeed.dukascopy.com";
    public string TickPath { get; init; } = "/history/ticks";
    public int RequestTimeoutMs { get; init; } = 5000;
    public int MaxRetries { get; init; } = 3;
    public int InitialBackoffMs { get; init; } = 250;
    public bool VerifyChecksum { get; init; } = true;
}
