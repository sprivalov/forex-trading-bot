using Apex.Application.Ports;
using Microsoft.Extensions.Logging;

namespace Apex.Infrastructure.Fix;

public sealed partial class QuickFixTradeSessionHost
{
    private static TaskCompletionSource<bool> NewLogonSignal()
        => new(TaskCreationOptions.RunContinuationsAsynchronously);

    private static TradingOrderStatus MapExecutionStatus(QuickFix.Message message)
    {
        if (!message.IsSetField(QuickFix.Fields.Tags.OrdStatus))
        {
            return TradingOrderStatus.New;
        }

        return message.GetChar(QuickFix.Fields.Tags.OrdStatus) switch
        {
            QuickFix.Fields.OrdStatus.NEW => TradingOrderStatus.New,
            QuickFix.Fields.OrdStatus.PARTIALLY_FILLED => TradingOrderStatus.PartiallyFilled,
            QuickFix.Fields.OrdStatus.FILLED => TradingOrderStatus.Filled,
            QuickFix.Fields.OrdStatus.CANCELED => TradingOrderStatus.Cancelled,
            QuickFix.Fields.OrdStatus.REJECTED => TradingOrderStatus.Rejected,
            _ => TradingOrderStatus.New
        };
    }

    private void PublishExecutionEventSafely(TradingExecutionEvent executionEvent)
    {
        if (!_executionChannel.Writer.TryWrite(executionEvent))
        {
            Interlocked.Increment(ref _droppedExecutionEvents);
            _logger.LogWarning(
                "Dropping execution event due to backpressure for {ClientOrderId}.",
                executionEvent.ClientOrderId);
        }
    }

    private void EvictInflightIfNeeded()
    {
        var cutoff = DateTime.UtcNow - InflightStaleThreshold;
        var toRemove = _inflightOrders
            .Where(kv => kv.Value < cutoff)
            .Select(kv => kv.Key)
            .ToList();
        foreach (var key in toRemove)
        {
            _inflightOrders.TryRemove(key, out _);
        }

        if (_inflightOrders.Count >= MaxInflightOrders)
        {
            var evictKey = _inflightOrders.Keys.FirstOrDefault();
            if (evictKey is not null && _inflightOrders.TryRemove(evictKey, out _))
            {
                _logger.LogWarning("FIX inflight orders at cap; evicted {ClientOrderId}.", evictKey);
            }
        }
    }

    private void RegisterReconnectFailure()
    {
        var attempts = Interlocked.Increment(ref _reconnectAttempts);
        var delayMs = (int)Math.Min(_initialReconnectBackoffMs * Math.Pow(2, attempts - 1), 30_000);
        _logger.LogWarning("FIX reconnect attempt {Attempt}/{MaxAttempts}, suggested backoff {DelayMs}ms.", attempts, _maxReconnectAttempts, delayMs);
        if (attempts >= _maxReconnectAttempts)
        {
            _isCircuitOpen = true;
            _logger.LogError("FIX reconnect attempts exceeded limit. Circuit opened.");
        }
    }

    private async Task PublishLoopAsync()
    {
        try
        {
            await foreach (var executionEvent in _executionChannel.Reader.ReadAllAsync(_publishCancellation.Token))
            {
                try
                {
                    await _executionSink.PublishAsync(executionEvent, _publishCancellation.Token);
                }
                catch (OperationCanceledException) when (_publishCancellation.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to publish trading execution event for {ClientOrderId}.", executionEvent.ClientOrderId);
                }
            }
        }
        catch (OperationCanceledException) when (_publishCancellation.IsCancellationRequested)
        {
        }
    }
}
