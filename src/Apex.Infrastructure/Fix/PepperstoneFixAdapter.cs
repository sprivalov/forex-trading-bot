using Apex.Application.Ports;

namespace Apex.Infrastructure.Fix;

// ACL boundary: this adapter owns all FIX specifics.
public sealed class PepperstoneFixAdapter : ITradingGateway
{
    private readonly IFixTradeSessionClient _sessionClient;

    public PepperstoneFixAdapter(IFixTradeSessionClient sessionClient)
    {
        _sessionClient = sessionClient;
    }

    public Task SubmitOrderAsync(TradingOrderIntent intent, CancellationToken cancellationToken)
    {
        return _sessionClient.SendNewOrderSingleAsync(intent, cancellationToken);
    }
}
