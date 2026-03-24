namespace Apex.Application.Ports;

public enum TradingOrderStatus
{
    New = 0,
    PartiallyFilled = 1,
    Filled = 2,
    Rejected = 3,
    Cancelled = 4
}

public sealed record TradingExecutionEvent(
    string ClientOrderId,
    string Symbol,
    TradingOrderStatus Status,
    decimal? LastFillPrice,
    decimal? LastFillQuantity,
    string? ExecutionId,
    DateTime EventTimeUtc,
    string? RejectionReason,
    string? RejectionCode = null);

public sealed class TradingGatewayUnavailableException : InvalidOperationException
{
    public TradingGatewayUnavailableException(string reasonCode, string message)
        : base(message)
    {
        ReasonCode = reasonCode;
    }

    public string ReasonCode { get; }
}

public interface ITradingExecutionSink
{
    ValueTask PublishAsync(TradingExecutionEvent executionEvent, CancellationToken cancellationToken);
}

public sealed class NullTradingExecutionSink : ITradingExecutionSink
{
    public ValueTask PublishAsync(TradingExecutionEvent executionEvent, CancellationToken cancellationToken)
        => ValueTask.CompletedTask;
}
