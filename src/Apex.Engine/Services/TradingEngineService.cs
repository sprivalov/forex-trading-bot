using Apex.Application.Orchestration;
using Apex.Application.Risk;
using Apex.Application.Shutdown;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Apex.Engine.Services;

internal sealed class TradingEngineService : BackgroundService
{
    private readonly StrategyOrchestrator _strategyOrchestrator;
    private readonly ShutdownCoordinator _shutdownCoordinator;
    private readonly IRiskRuntimeState _riskRuntimeState;
    private readonly IFixSessionManager _fixSessionManager;
    private readonly ILogger _logger;

    public TradingEngineService(
        StrategyOrchestrator strategyOrchestrator,
        ShutdownCoordinator shutdownCoordinator,
        IRiskRuntimeState riskRuntimeState,
        IFixSessionManager fixSessionManager,
        ILogger<TradingEngineService> logger)
    {
        _strategyOrchestrator = strategyOrchestrator;
        _shutdownCoordinator = shutdownCoordinator;
        _riskRuntimeState = riskRuntimeState;
        _fixSessionManager = fixSessionManager;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await _fixSessionManager.StartAsync(stoppingToken);
        var health = _fixSessionManager.GetHealthSnapshot();
        _logger.LogInformation(
            "FIX session health: connected={Connected}, circuitOpen={CircuitOpen}, reconnectAttempts={ReconnectAttempts}, droppedExecutionEvents={DroppedExecutionEvents}",
            health.TradeConnected,
            health.TradeCircuitOpen,
            health.ReconnectAttempts,
            health.DroppedExecutionEvents);
        if (_riskRuntimeState.IsTradingLocked)
        {
            _logger.LogWarning(
                "Trading engine remains in locked mode after startup recovery. Scope={ScopeKey}, Status={Status}",
                _riskRuntimeState.CurrentSnapshot.ScopeKey,
                _riskRuntimeState.StartupRecoveryStatus);
            return;
        }

        await _strategyOrchestrator.RunAsync(stoppingToken);
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await _shutdownCoordinator.StopAsync(cancellationToken);
        await base.StopAsync(cancellationToken);
    }
}
