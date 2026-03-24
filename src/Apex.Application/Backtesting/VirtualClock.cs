namespace Apex.Application.Backtesting;

public sealed class VirtualClock : IVirtualClock
{
    private Task[] _barrierTasks = [];

    public VirtualClock(SimulatorClockMode mode)
    {
        Mode = mode;
        CurrentUtc = DateTime.UnixEpoch;
    }

    public DateTime CurrentUtc { get; private set; }
    public long TickIndex { get; private set; }
    public SimulatorClockMode Mode { get; }

    public async ValueTask AdvanceAsync(
        DateTime tickTimestampUtc,
        IReadOnlyCollection<ValueTask> subscriberAcks,
        CancellationToken cancellationToken)
    {
        if (Mode == SimulatorClockMode.Deterministic)
        {
            foreach (var ack in subscriberAcks)
            {
                await ack.ConfigureAwait(false);
            }
        }
        else
        {
            EnsureBarrierCapacity(subscriberAcks.Count);
            var i = 0;
            foreach (var ack in subscriberAcks)
            {
                _barrierTasks[i++] = ack.AsTask();
            }

            await Task.WhenAll(_barrierTasks.AsSpan(0, i)).WaitAsync(cancellationToken).ConfigureAwait(false);
        }

        CurrentUtc = DateTime.SpecifyKind(tickTimestampUtc, DateTimeKind.Utc);
        TickIndex++;
    }

    private void EnsureBarrierCapacity(int required)
    {
        if (_barrierTasks.Length < required)
        {
            _barrierTasks = new Task[required];
        }
    }
}
