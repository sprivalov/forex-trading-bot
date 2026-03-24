namespace Apex.Admin.Services;

/// <summary>
/// Thread-safe rolling FIX health state for demo mode. Updated by
/// <see cref="DemoFixHeartbeatService"/> and read by <see cref="FixSessionStatusFactory"/>.
/// </summary>
public sealed class DemoFixHealthState
{
    private readonly DateTime _startedAtUtc = DateTime.UtcNow;
    private readonly object _lock = new();
    private DateTime _lastHeartbeatUtc = DateTime.UtcNow;
    private int _sequenceIn;
    private int _sequenceOut;

    public (DateTime LastHeartbeatUtc, int SequenceIn, int SequenceOut, TimeSpan Uptime) GetSnapshot()
    {
        lock (_lock)
        {
            return (_lastHeartbeatUtc, _sequenceIn, _sequenceOut, DateTime.UtcNow - _startedAtUtc);
        }
    }

    public void Tick()
    {
        lock (_lock)
        {
            _lastHeartbeatUtc = DateTime.UtcNow;
            _sequenceIn++;
            _sequenceOut++;
        }
    }
}
