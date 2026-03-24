using Apex.Domain.ValueObjects;

namespace Apex.Infrastructure.MarketData;

public interface IDukascopyHistoricalClient
{
    Task<DukascopyDownloadPayload> DownloadTickPayloadAsync(
        Symbol symbol,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken cancellationToken);
}

public sealed record DukascopyDownloadPayload(
    byte[] Content,
    string? Sha256Hex,
    int Attempts,
    Uri RequestUri);
