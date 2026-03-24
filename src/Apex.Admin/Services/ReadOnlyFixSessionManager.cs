using Apex.Application.Shutdown;

namespace Apex.Admin.Services;

public sealed class ReadOnlyFixSessionManager : IFixSessionManager
{
    public bool IsConnected => false;

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task LogoutAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public FixSessionHealthSnapshot GetHealthSnapshot()
        => new(
            TradeConnected: false,
            TradeCircuitOpen: false,
            ReconnectAttempts: 0,
            DroppedExecutionEvents: 0);
}
