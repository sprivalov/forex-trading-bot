using System.Threading.Channels;
using Apex.Application.MarketData;
using Apex.Application.Shutdown;

namespace Apex.Engine.Infrastructure;

internal sealed class ChannelIngestionController(Channel<TickData> channel) : IIngestionChannelController
{
    public void StopWriter() => channel.Writer.TryComplete();
}
