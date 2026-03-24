using Apex.Application.Shutdown;

namespace Apex.Infrastructure.Fix;

public sealed class NullFixSessionManager : IFixSessionManager
{
    public bool IsConnected => true;

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task LogoutAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public FixSessionHealthSnapshot GetHealthSnapshot()
        => new(TradeConnected: true, TradeCircuitOpen: false, ReconnectAttempts: 0, DroppedExecutionEvents: 0);
}
