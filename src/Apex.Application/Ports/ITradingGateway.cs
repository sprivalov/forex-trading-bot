namespace Apex.Application.Ports;

public interface ITradingGateway
{
    Task SubmitOrderAsync(TradingOrderIntent intent, CancellationToken cancellationToken);
}

public sealed record TradingOrderIntent(
    string ClientOrderId,
    string Symbol,
    decimal Quantity,
    decimal? LimitPrice);
