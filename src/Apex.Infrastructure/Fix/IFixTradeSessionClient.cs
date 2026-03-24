using Apex.Application.Ports;

namespace Apex.Infrastructure.Fix;

public interface IFixTradeSessionClient
{
    bool IsConnected { get; }
    int ReconnectAttempts { get; }
    bool IsCircuitOpen { get; }
    int DroppedExecutionEvents { get; }
    Task StartAsync(CancellationToken cancellationToken);
    Task SendNewOrderSingleAsync(TradingOrderIntent intent, CancellationToken cancellationToken);
    Task LogoutAsync(CancellationToken cancellationToken);
}
