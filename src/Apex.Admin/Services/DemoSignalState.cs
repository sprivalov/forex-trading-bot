namespace Apex.Admin.Services;

/// <summary>
/// Thread-safe shared state holding the latest strategy signal flags.
/// Written by <see cref="DemoTradeSimulationService"/>, read by
/// <see cref="LivePriceBroadcastService"/> to replace random candle markers
/// with strategy-correlated ones.
/// </summary>
public sealed class DemoSignalState
{
    private volatile bool _aiTriggered;
    private volatile bool _technicalTriggered;

    public (bool AiTriggered, bool TechnicalTriggered) Get() => (_aiTriggered, _technicalTriggered);

    public void Update(bool aiTriggered, bool technicalTriggered)
    {
        _aiTriggered = aiTriggered;
        _technicalTriggered = technicalTriggered;
    }
}
