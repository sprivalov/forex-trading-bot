using System.Threading.Channels;
using Apex.Application.MarketData;
using Apex.Application.Orchestration;

namespace Apex.Admin.Services;

internal sealed class LivePriceChannelSink(Channel<TickData> channel) : ILivePriceSink
{
    public ValueTask PublishAsync(TickData tickData, CancellationToken cancellationToken)
        => channel.Writer.WriteAsync(tickData, cancellationToken);
}
