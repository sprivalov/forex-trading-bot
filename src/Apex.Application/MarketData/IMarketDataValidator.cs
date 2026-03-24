using Apex.Domain.MarketData;

namespace Apex.Application.MarketData;

public interface IMarketDataValidator
{
    IAsyncEnumerable<DataAnomalyEvent> ValidateDailyCloseAsync(
        IAsyncEnumerable<DomainOhlcv> primaryDaily,
        IAsyncEnumerable<DomainOhlcv> secondaryDaily,
        decimal threshold,
        string correlationId,
        CancellationToken cancellationToken);
}
