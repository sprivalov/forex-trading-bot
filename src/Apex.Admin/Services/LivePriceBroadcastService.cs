using System.Threading.Channels;
using Apex.Application.MarketData;
using Apex.Admin.Hubs;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace Apex.Admin.Services;

internal sealed class LivePriceBroadcastService : BackgroundService
{
    private const string DashboardChartSymbol = "EURUSD";
    private readonly ChannelReader<TickData> _reader;
    private readonly IHubContext<LivePriceHub> _hubContext;
    private readonly AdminTelemetryService _telemetry;
    private readonly DemoSignalState? _signalState;
    private readonly ILogger<LivePriceBroadcastService> _logger;
    private readonly Random _rng = new(42);
    private readonly Dictionary<string, decimal> _previousCloseBySymbol = new(StringComparer.OrdinalIgnoreCase);

    public LivePriceBroadcastService(
        Channel<TickData> channel,
        IHubContext<LivePriceHub> hubContext,
        AdminTelemetryService telemetry,
        ILogger<LivePriceBroadcastService> logger,
        DemoSignalState? signalState = null)
    {
        _reader = channel.Reader;
        _hubContext = hubContext;
        _telemetry = telemetry;
        _logger = logger;
        _signalState = signalState;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var tick in _reader.ReadAllAsync(stoppingToken))
        {
            await SendWithRetryAsync(tick, stoppingToken);
        }
    }

    private async Task SendWithRetryAsync(TickData tick, CancellationToken cancellationToken)
    {
        const int maxAttempts = 3;
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                var symbol = tick.Symbol.Value;
                _telemetry.ApplyMark(symbol, tick.Bid, tick.Ask);
                if (!_previousCloseBySymbol.TryGetValue(symbol, out var previousClose))
                {
                    // Seed from first observed bid to avoid cross-symbol scale jumps.
                    previousClose = tick.Bid;
                }

                var (open, high, low, close, pnlDelta, aiTriggered, technicalTriggered) =
                    BroadcastOhlcHelper.Next(previousClose, tick, _rng);

                if (_signalState is not null)
                {
                    var (sigAi, sigTech) = _signalState.Get();
                    aiTriggered = sigAi;
                    technicalTriggered = sigTech;
                }

                var shouldBroadcastTelemetry = string.Equals(symbol, DashboardChartSymbol, StringComparison.OrdinalIgnoreCase);
                if (shouldBroadcastTelemetry)
                {
                    await _telemetry.ExecuteBroadcastFlowAsync(
                        pnlDelta, open, high, low, close, aiTriggered, technicalTriggered, tick.TimestampUtc,
                        async (telemetryUpdate, ct) =>
                        {
                            await _hubContext.Clients.All.SendAsync("LivePriceUpdated", new
                            {
                                symbol,
                                bid = tick.Bid,
                                ask = tick.Ask,
                                timestampUtc = tick.TimestampUtc
                            }, ct);
                            await _hubContext.Clients.All.SendAsync("TradeTelemetryUpdated", telemetryUpdate, ct);
                        },
                        cancellationToken);
                }
                else
                {
                    await _hubContext.Clients.All.SendAsync("LivePriceUpdated", new
                    {
                        symbol,
                        bid = tick.Bid,
                        ask = tick.Ask,
                        timestampUtc = tick.TimestampUtc
                    }, cancellationToken);
                }

                _previousCloseBySymbol[symbol] = close;
                return;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex) when (attempt < maxAttempts && IsTransient(ex))
            {
                var delayMs = 100 * attempt;
                _logger.LogWarning(ex, "Live price broadcast transient failure attempt {Attempt}. Retrying in {DelayMs}ms.", attempt, delayMs);
                await Task.Delay(delayMs, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Live price broadcast failed after {Attempt} retries; tick dropped, continuing.", maxAttempts);
                return;
            }
        }
    }

    private static bool IsTransient(Exception ex)
        => ex is HubException || ex is TimeoutException || ex is TaskCanceledException;
}
