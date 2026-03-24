using Apex.Application.Ports;
using Microsoft.Extensions.Logging;

namespace Apex.Infrastructure.Fix;

public sealed class NullTradingGateway : ITradingGateway
{
    private const decimal DefaultMidPrice = 1.10005m;

    private readonly ITradingExecutionSink _sink;
    private readonly ILogger<NullTradingGateway> _logger;

    public NullTradingGateway(ITradingExecutionSink sink, ILogger<NullTradingGateway> logger)
    {
        _sink = sink;
        _logger = logger;
    }

    public Task SubmitOrderAsync(TradingOrderIntent intent, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        _logger.LogInformation(
            "Demo order: symbol={Symbol}, clientOrderId={ClientOrderId}, quantity={Quantity}, limitPrice={LimitPrice}",
            intent.Symbol,
            intent.ClientOrderId,
            intent.Quantity,
            intent.LimitPrice);

        var syntheticPrice = intent.LimitPrice ?? DefaultMidPrice;
        var fillQuantity = Math.Abs(intent.Quantity);

        var evt = new TradingExecutionEvent(
            intent.ClientOrderId,
            intent.Symbol,
            TradingOrderStatus.Filled,
            LastFillPrice: syntheticPrice,
            LastFillQuantity: fillQuantity,
            ExecutionId: Guid.NewGuid().ToString("N"),
            EventTimeUtc: DateTime.UtcNow,
            RejectionReason: null,
            RejectionCode: null);

        try
        {
            return _sink.PublishAsync(evt, cancellationToken).AsTask();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Failed to publish demo execution event for {ClientOrderId}. Order was synthetically filled.",
                intent.ClientOrderId);
            throw;
        }
    }
}
