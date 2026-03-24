using Apex.Application.MarketData;
using Apex.Domain.MarketData;
using Apex.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace Apex.Infrastructure.MarketData;

public sealed class DukascopyDataAdapter : IMarketDataProvider
{
    private readonly IDukascopyHistoricalClient _historicalClient;
    private readonly DukascopyPayloadDecoder _decoder;
    private readonly ILogger<DukascopyDataAdapter> _logger;

    public DukascopyDataAdapter(
        IDukascopyHistoricalClient historicalClient,
        DukascopyPayloadDecoder decoder,
        ILogger<DukascopyDataAdapter> logger)
    {
        _historicalClient = historicalClient;
        _decoder = decoder;
        _logger = logger;
    }

    public MarketDataSource Source => MarketDataSource.Primary;

    public async IAsyncEnumerable<DomainTick> ReadTicksAsync(
        MarketDataWindow window,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var payload = await _historicalClient.DownloadTickPayloadAsync(
            window.Symbol,
            window.StartUtc,
            window.EndUtc,
            cancellationToken).ConfigureAwait(false);
        var ticks = _decoder.DecodeTicks(window.Symbol, payload.Content, cancellationToken);
        foreach (var tick in ticks)
        {
            var timestamp = DateTime.SpecifyKind(tick.TimestampUtc, DateTimeKind.Utc);
            if (timestamp < window.StartUtc || timestamp > window.EndUtc)
            {
                continue;
            }

            yield return new DomainTick(
                window.Symbol,
                tick.Bid,
                tick.Ask,
                timestamp);
        }

        _logger.LogInformation(
            "Dukascopy adapter produced {Count} ticks for {Symbol} from {StartUtc:o} to {EndUtc:o} ({RequestUri}, attempts={Attempts}).",
            ticks.Count,
            window.Symbol.Value,
            window.StartUtc,
            window.EndUtc,
            payload.RequestUri,
            payload.Attempts);
    }

    public IAsyncEnumerable<DomainOhlcv> ReadDailyBarsAsync(MarketDataWindow window, CancellationToken cancellationToken)
        => AggregateDailyBarsAsync(window, cancellationToken);

    private async IAsyncEnumerable<DomainOhlcv> AggregateDailyBarsAsync(
        MarketDataWindow window,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        DomainTick? first = null;
        DomainTick? last = null;
        decimal high = 0m;
        decimal low = 0m;
        decimal volume = 0m;
        DateOnly? currentDate = null;
        await foreach (var tick in ReadTicksAsync(window, cancellationToken).ConfigureAwait(false))
        {
            var tickDate = DateOnly.FromDateTime(tick.TimestampUtc);
            if (currentDate is not null && tickDate != currentDate)
            {
                yield return BuildBar(window.Symbol, currentDate.Value, first!.Value, last!.Value, high, low, volume);
                first = null;
                last = null;
                volume = 0m;
            }

            currentDate = tickDate;
            if (first is null)
            {
                first = tick;
                high = tick.Ask;
                low = tick.Bid;
            }

            high = decimal.Max(high, tick.Ask);
            low = decimal.Min(low, tick.Bid);
            last = tick;
            volume += 1m;
        }

        if (currentDate is not null && first is not null && last is not null)
        {
            yield return BuildBar(window.Symbol, currentDate.Value, first.Value, last.Value, high, low, volume);
        }
    }

    private static DomainOhlcv BuildBar(
        Symbol symbol,
        DateOnly date,
        DomainTick first,
        DomainTick last,
        decimal high,
        decimal low,
        decimal volume)
    {
        var timestampUtc = DateTime.SpecifyKind(date.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);
        return new DomainOhlcv(
            symbol,
            first.Bid,
            high,
            low,
            last.Bid,
            volume,
            timestampUtc,
            IsAdjusted: false);
    }
}
