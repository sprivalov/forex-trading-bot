using System.Threading.Channels;
using Apex.Application.MarketData;
using Apex.Application.Orchestration;
using Apex.Domain.ValueObjects;

namespace Apex.Application.Tests;

public sealed class StrategyOrchestratorTests
{
    [Fact]
    public async Task RunAsync_PublishesTicksFromChannel()
    {
        var channel = Channel.CreateUnbounded<TickData>();
        var sink = new FakeLivePriceSink();
        var orchestrator = new StrategyOrchestrator(channel.Reader, sink);

        var tick = new TickData(new Symbol("EURUSD"), 1.10000m, 1.10010m, DateTime.UtcNow);
        var runTask = orchestrator.RunAsync(CancellationToken.None);

        await channel.Writer.WriteAsync(tick);
        channel.Writer.Complete();
        await runTask;

        Assert.Single(sink.Published);
        Assert.Equal("EURUSD", sink.Published[0].Symbol.Value);
        Assert.Equal(1.10000m, sink.Published[0].Bid);
        Assert.Equal(1.10010m, sink.Published[0].Ask);
    }

    private sealed class FakeLivePriceSink : ILivePriceSink
    {
        public List<TickData> Published { get; } = [];

        public ValueTask PublishAsync(TickData tickData, CancellationToken cancellationToken)
        {
            Published.Add(tickData);
            return ValueTask.CompletedTask;
        }
    }
}
