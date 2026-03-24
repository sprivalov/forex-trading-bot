namespace Apex.Admin.Services;

/// <summary>
/// In-memory store for the last N simulator runs, persisted across page
/// reloads within the same process lifetime.
/// </summary>
public sealed class SimulatorRunHistoryStore
{
    private readonly object _lock = new();
    private readonly LinkedList<SimulatorRunHistoryEntry> _entries = new();
    private int _nextRunNumber = 1;

    public const int MaxEntries = 20;

    public void Record(int tickCount, double ticksPerSecond, string outputHash, string clockMode)
    {
        lock (_lock)
        {
            _entries.AddFirst(new SimulatorRunHistoryEntry(
                _nextRunNumber++, tickCount, ticksPerSecond, outputHash, clockMode, DateTime.UtcNow));
            while (_entries.Count > MaxEntries)
                _entries.RemoveLast();
        }
    }

    public IReadOnlyList<SimulatorRunHistoryEntry> GetRecent(int count = 10)
    {
        lock (_lock)
        {
            return _entries.Take(Math.Clamp(count, 1, MaxEntries)).ToList();
        }
    }
}

public sealed record SimulatorRunHistoryEntry(
    int RunNumber, int TickCount, double TicksPerSecond,
    string OutputHash, string ClockMode, DateTime TimestampUtc);
