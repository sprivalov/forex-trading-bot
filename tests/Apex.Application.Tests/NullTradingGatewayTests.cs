using Apex.Application.Ports;
using Apex.Infrastructure.Fix;
using Microsoft.Extensions.Logging.Abstractions;

namespace Apex.Application.Tests;

public sealed class NullTradingGatewayTests
{
    [Fact]
    public async Task NullTradingGateway_PublishesSyntheticFill()
    {
        var sink = new CollectingExecutionSink();
        var sut = new NullTradingGateway(sink, NullLogger<NullTradingGateway>.Instance);
        var intent = new TradingOrderIntent("cl-1", "EURUSD", 2m, null);

        await sut.SubmitOrderAsync(intent, CancellationToken.None);

        var evt = Assert.Single(sink.Events);
        Assert.Equal("cl-1", evt.ClientOrderId);
        Assert.Equal("EURUSD", evt.Symbol);
        Assert.Equal(TradingOrderStatus.Filled, evt.Status);
        Assert.Equal(1.10005m, evt.LastFillPrice);
        Assert.Equal(2m, evt.LastFillQuantity);
        Assert.NotNull(evt.ExecutionId);
        Assert.Equal(32, evt.ExecutionId!.Length);
        Assert.True(evt.ExecutionId.All(c => "0123456789abcdef".Contains(c)));
        Assert.Equal(DateTime.UtcNow, evt.EventTimeUtc, TimeSpan.FromSeconds(1));
        Assert.Null(evt.RejectionReason);
        Assert.Null(evt.RejectionCode);
    }

    [Fact]
    public async Task NullTradingGateway_UsesLimitPriceWhenProvided()
    {
        var sink = new CollectingExecutionSink();
        var sut = new NullTradingGateway(sink, NullLogger<NullTradingGateway>.Instance);
        var intent = new TradingOrderIntent("cl-2", "GBPUSD", 1m, 1.25000m);

        await sut.SubmitOrderAsync(intent, CancellationToken.None);

        var evt = Assert.Single(sink.Events);
        Assert.Equal(1.25000m, evt.LastFillPrice);
        Assert.Equal(1m, evt.LastFillQuantity);
    }

    [Fact]
    public async Task NullTradingGateway_UsesMidPriceWhenNoLimit()
    {
        var sink = new CollectingExecutionSink();
        var sut = new NullTradingGateway(sink, NullLogger<NullTradingGateway>.Instance);
        var intent = new TradingOrderIntent("cl-3", "EURUSD", -0.5m, null);

        await sut.SubmitOrderAsync(intent, CancellationToken.None);

        var evt = Assert.Single(sink.Events);
        Assert.Equal(1.10005m, evt.LastFillPrice);
        Assert.Equal(0.5m, evt.LastFillQuantity);
    }

    private sealed class CollectingExecutionSink : ITradingExecutionSink
    {
        public List<TradingExecutionEvent> Events { get; } = [];

        public ValueTask PublishAsync(TradingExecutionEvent executionEvent, CancellationToken cancellationToken)
        {
            Events.Add(executionEvent);
            return ValueTask.CompletedTask;
        }
    }
}
