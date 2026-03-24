using System.Threading.Channels;
using Apex.Application.Backtesting;
using Apex.Application.MarketData;

namespace Apex.Infrastructure.Backtesting;

// ACL-facing live provider adapter. FIX transport maps into TickData upstream.
public sealed class LiveFixProvider(ChannelReader<TickData> reader) : IPriceProvider
{
    public IAsyncEnumerable<TickData> ReadTicksAsync(CancellationToken cancellationToken)
        => reader.ReadAllAsync(cancellationToken);
}
