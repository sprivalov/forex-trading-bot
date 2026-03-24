using Apex.Application.MarketData;

namespace Apex.Application.Orchestration;

public interface ILivePriceSink
{
    ValueTask PublishAsync(TickData tickData, CancellationToken cancellationToken);
}
