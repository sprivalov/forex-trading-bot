namespace Apex.Application.Shutdown;

public interface IFixSessionManager
{
    Task StartAsync(CancellationToken cancellationToken);
    bool IsConnected { get; }
    FixSessionHealthSnapshot GetHealthSnapshot();
    Task LogoutAsync(CancellationToken cancellationToken);
}

public sealed record FixSessionHealthSnapshot(
    bool TradeConnected,
    bool TradeCircuitOpen,
    int ReconnectAttempts,
    int DroppedExecutionEvents);
