using Apex.Admin.Hubs;
using Apex.Application.AI;
using Apex.Application.MarketData;
using Apex.Application.Risk;
using Apex.Admin.Security;
using Apex.Domain.Risk;
using Apex.Domain.ValueObjects;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Apex.Admin.Services;

/// <summary>
/// Periodically evaluates the confidence scorer against synthetic ticks,
/// updates risk gauges, and writes signal flags so the dashboard pages
/// show strategy-driven behaviour.
/// </summary>
internal sealed class DemoTradeSimulationService : BackgroundService
{
    private readonly IConfidenceScorer _scorer;
    private readonly IMarketFeatureProvider _featureProvider;
    private readonly IRiskStateRepository _riskRepository;
    private readonly DemoSignalState _signalState;
    private readonly AdminTelemetryService _telemetry;
    private readonly IHubContext<LivePriceHub> _hubContext;
    private readonly string _scopeKey;
    private readonly ILogger<DemoTradeSimulationService> _logger;

    private readonly Random _rng = new(99);
    private decimal _mid = 1.10000m;

    public DemoTradeSimulationService(
        IConfidenceScorer scorer,
        IMarketFeatureProvider featureProvider,
        IRiskStateRepository riskRepository,
        DemoSignalState signalState,
        AdminTelemetryService telemetry,
        IHubContext<LivePriceHub> hubContext,
        IOptions<AdminSecurityOptions> securityOptions,
        ILogger<DemoTradeSimulationService> logger)
    {
        _scorer = scorer;
        _featureProvider = featureProvider;
        _riskRepository = riskRepository;
        _signalState = signalState;
        _telemetry = telemetry;
        _hubContext = hubContext;
        _scopeKey = securityOptions.Value.DefaultScopeKey;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(3));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await EvaluateAndBroadcastAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Demo trade simulation cycle failed; continuing.");
            }
        }
    }

    private async Task EvaluateAndBroadcastAsync(CancellationToken ct)
    {
        var (bid, ask) = DemoPriceWalker.Next(ref _mid, _rng);
        var tick = new TickData(new Symbol("EURUSD"), bid, ask, DateTime.UtcNow);
        var features = await _featureProvider.GetAsync(tick, ct);
        var confidence = await _scorer.ScoreAsync(features, ct);

        var aiTriggered = confidence >= 0.65f;
        var technicalTriggered = features.Rsi is > 60m or < 40m || _rng.NextDouble() < 0.25;
        _signalState.Update(aiTriggered, technicalTriggered);

        var signedQuantity = aiTriggered ? 1_000m : (confidence <= 0.35f ? -1_000m : 0m);
        if (signedQuantity != 0m)
        {
            _telemetry.ApplySimulatedTrade(
                tick.Symbol.Value,
                (tick.Bid + tick.Ask) / 2m,
                signedQuantity,
                leverage: 30m,
                realizedPnlDelta: ((decimal)confidence - 0.5m) * 2m);
        }

        var snapshot = await _riskRepository.GetAsync(_scopeKey, ct);
        if (!snapshot.HasValue)
            return;

        var current = snapshot.Value;
        var pnlDelta = ((decimal)confidence - 0.5m) * 20m;
        var newDailyLoss = Math.Max(0m, current.DailyLoss + (pnlDelta < 0 ? Math.Abs(pnlDelta) : -Math.Abs(pnlDelta) * 0.3m));
        var newEffectiveRisk = DemoRiskMath.ComputeEffectiveRiskPct(
            baseRiskPct: 0.03m,
            dailyLoss: newDailyLoss,
            startingDailyBalance: current.StartingDailyBalance);

        var next = current with
        {
            DailyLoss = decimal.Clamp(newDailyLoss, 0m, current.StartingDailyBalance * 0.05m),
            EffectiveMaxRiskPct = newEffectiveRisk,
            Version = current.Version + 1,
            UpdatedAtUtc = DateTime.UtcNow
        };

        var reason = pnlDelta < -5m ? RiskReasonCode.DailyLossLimitReached : RiskReasonCode.Accepted;
        var evt = new RiskStateTransitionEvent(
            Guid.NewGuid().ToString("N"), _scopeKey,
            current.SystemState, next.SystemState, reason,
            RiskTransitionHashBuilder.Compute(next, reason), DateTime.UtcNow);

        var moved = await _riskRepository.TryTransitionAsync(
            _scopeKey, current.Version, new RiskStateTransitionCommand(next, evt), ct);

        if (moved)
        {
            await _hubContext.Clients.All.SendAsync(
                "RiskDashboardStateChanged",
                new RiskDashboardStateDto(next, newEffectiveRisk),
                ct);
        }
    }
}

internal static class DemoRiskMath
{
    private const decimal MinimumRiskPct = 0.005m;

    public static decimal ComputeEffectiveRiskPct(decimal baseRiskPct, decimal dailyLoss, decimal startingDailyBalance)
    {
        // Guard corrupted or unseeded demo balances to keep the loop alive.
        if (startingDailyBalance <= 0m)
        {
            return MinimumRiskPct;
        }

        return decimal.Clamp(baseRiskPct - dailyLoss / startingDailyBalance * 0.1m, MinimumRiskPct, baseRiskPct);
    }
}
