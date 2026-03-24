using Apex.Domain.MarketData;

namespace Apex.Application.MarketData;

public sealed class MarketDataValidator : IMarketDataValidator
{
    public async IAsyncEnumerable<DataAnomalyEvent> ValidateDailyCloseAsync(
        IAsyncEnumerable<DomainOhlcv> primaryDaily,
        IAsyncEnumerable<DomainOhlcv> secondaryDaily,
        decimal threshold,
        string correlationId,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var secondaryByDate = new Dictionary<(string Symbol, DateOnly Date), DomainOhlcv>();
        await foreach (var secondaryBar in secondaryDaily.WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            var date = DateOnly.FromDateTime(DateTime.SpecifyKind(secondaryBar.TimestampUtc, DateTimeKind.Utc));
            secondaryByDate[(secondaryBar.Symbol.Value, date)] = secondaryBar;
        }

        await foreach (var primaryBar in primaryDaily.WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            var date = DateOnly.FromDateTime(DateTime.SpecifyKind(primaryBar.TimestampUtc, DateTimeKind.Utc));
            if (!secondaryByDate.TryGetValue((primaryBar.Symbol.Value, date), out var secondaryBar))
            {
                continue;
            }

            var delta = decimal.Abs(primaryBar.Close - secondaryBar.Close);
            if (delta <= threshold)
            {
                continue;
            }

            yield return new DataAnomalyEvent(
                primaryBar.Symbol,
                date,
                primaryBar.Close,
                secondaryBar.Close,
                delta,
                threshold,
                correlationId);
        }
    }
}
