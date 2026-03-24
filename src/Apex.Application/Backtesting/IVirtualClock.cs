namespace Apex.Application.Backtesting;

public interface IVirtualClock
{
    DateTime CurrentUtc { get; }
    long TickIndex { get; }
    SimulatorClockMode Mode { get; }
    ValueTask AdvanceAsync(DateTime tickTimestampUtc, IReadOnlyCollection<ValueTask> subscriberAcks, CancellationToken cancellationToken);
}
