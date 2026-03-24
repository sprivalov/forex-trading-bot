namespace Apex.Admin.Services;

/// <summary>
/// Simulates FIX heartbeat ticks every 2 seconds in demo mode so the
/// /fix page shows rolling heartbeat timestamps, incrementing sequences,
/// and calculated uptime instead of static N/A fields.
/// </summary>
internal sealed class DemoFixHeartbeatService : BackgroundService
{
    private readonly DemoFixHealthState _state;

    public DemoFixHeartbeatService(DemoFixHealthState state)
    {
        _state = state;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            _state.Tick();
        }
    }
}
