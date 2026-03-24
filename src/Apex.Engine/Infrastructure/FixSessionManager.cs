using Apex.Application.Shutdown;
using Apex.Infrastructure.Fix;

namespace Apex.Engine.Infrastructure;

internal sealed class FixSessionManager : IFixSessionManager
{
    private readonly IFixTradeSessionClient _sessionClient;

    public FixSessionManager(IFixTradeSessionClient sessionClient)
    {
        _sessionClient = sessionClient;
    }

    public bool IsConnected => _sessionClient.IsConnected;
    public FixSessionHealthSnapshot GetHealthSnapshot()
        => new(
            TradeConnected: _sessionClient.IsConnected,
            TradeCircuitOpen: _sessionClient.IsCircuitOpen,
            ReconnectAttempts: _sessionClient.ReconnectAttempts,
            DroppedExecutionEvents: _sessionClient.DroppedExecutionEvents);

    public Task StartAsync(CancellationToken cancellationToken)
        => _sessionClient.StartAsync(cancellationToken);

    public Task LogoutAsync(CancellationToken cancellationToken)
        => _sessionClient.LogoutAsync(cancellationToken);
}
