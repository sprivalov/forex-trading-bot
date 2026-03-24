namespace Apex.Application.Shutdown;

public sealed class ShutdownCoordinator
{
    private readonly IIngestionChannelController _ingestionChannelController;
    private readonly IRiskStateFlusher _riskStateFlusher;
    private readonly IFixSessionManager _fixSessionManager;

    public ShutdownCoordinator(
        IIngestionChannelController ingestionChannelController,
        IRiskStateFlusher riskStateFlusher,
        IFixSessionManager fixSessionManager)
    {
        _ingestionChannelController = ingestionChannelController;
        _riskStateFlusher = riskStateFlusher;
        _fixSessionManager = fixSessionManager;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        _ingestionChannelController.StopWriter();
        await _riskStateFlusher.FlushAsync(cancellationToken);
        await _fixSessionManager.LogoutAsync(cancellationToken);
    }
}
