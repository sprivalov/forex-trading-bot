using Apex.Admin.Hubs;
using Apex.Contracts.Configuration;
using Apex.Application.Shutdown;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Apex.Admin.Services;

internal sealed class FixSessionChangedBroadcastService : BackgroundService
{
    private readonly IHubContext<LivePriceHub> _hubContext;
    private readonly IFixSessionManager _fixSessionManager;
    private readonly FixGatewayOptions _options;
    private readonly ILogger<FixSessionChangedBroadcastService> _logger;
    private readonly FixSessionStatusFactory _statusFactory;
    private FixSessionStatusDto? _lastPublished;

    public FixSessionChangedBroadcastService(
        IHubContext<LivePriceHub> hubContext,
        IFixSessionManager fixSessionManager,
        IOptions<FixGatewayOptions> options,
        FixSessionStatusFactory statusFactory,
        ILogger<FixSessionChangedBroadcastService> logger)
    {
        _hubContext = hubContext;
        _fixSessionManager = fixSessionManager;
        _options = options.Value;
        _statusFactory = statusFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                var current = BuildStatus();
                if (_lastPublished is null || !Equals(_lastPublished, current))
                {
                    await _hubContext.Clients.All.SendAsync("FixSessionChanged", current, stoppingToken);
                    _lastPublished = current;
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "FixSessionChanged publish failed; continuing broadcast loop.");
            }
        }
    }

    private FixSessionStatusDto BuildStatus()
        => _statusFactory.Build(_fixSessionManager, _options);
}
