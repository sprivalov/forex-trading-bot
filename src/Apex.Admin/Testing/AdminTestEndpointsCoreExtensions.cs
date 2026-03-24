using System.Security.Cryptography;
using System.Text;
using Apex.Admin.Hubs;
using Apex.Admin.Security;
using Apex.Admin.Services;
using Apex.Application.AI;
using Apex.Application.Admin;
using Apex.Application.Risk;
using Apex.Application.Strategies;
using Apex.Domain.Risk;
using Apex.Infrastructure.AI;
using MediatR;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;

namespace Apex.Admin.Testing;

public static class AdminTestEndpointsCoreExtensions
{
    public static WebApplication MapAdminCoreTestEndpoints(this WebApplication app)
    {
        var testApi = app.MapGroup("/test").RequireAuthorization();
        testApi.AddEndpointFilter(async (context, next) =>
        {
            var options = context.HttpContext.RequestServices.GetRequiredService<IOptions<AdminSecurityOptions>>().Value;
            if (!context.HttpContext.Request.Headers.TryGetValue(AdminApiKeyAuthenticationHandler.HeaderName, out var headerValue))
            {
                return Results.Unauthorized();
            }

            var providedBytes = Encoding.UTF8.GetBytes(headerValue.ToString());
            var expectedBytes = Encoding.UTF8.GetBytes(options.ApiKey);
            if (providedBytes.Length != expectedBytes.Length ||
                !CryptographicOperations.FixedTimeEquals(providedBytes, expectedBytes))
            {
                return Results.Unauthorized();
            }

            return await next(context);
        });

        MapRiskEndpoints(testApi);
        MapSimulatorEndpoint(testApi);
        MapStrategyAndAiEndpoints(testApi, app);
        MapAdminEndpoints(testApi);
        return app;
    }

    private static void MapRiskEndpoints(RouteGroupBuilder testApi)
    {
        testApi.MapPost("/risk/evaluate", (RiskEvaluateRequest request, IRiskRuntimeState runtimeState) =>
        {
            if (!Enum.IsDefined(typeof(RiskSystemState), request.SystemState))
            {
                return Results.BadRequest("Invalid SystemState.");
            }

            var stopDistance = Math.Abs(request.EntryPrice - request.StopLoss);
            var singleTradeRiskPct = (decimal)RiskGaugeHelper.GetSingleTradeRiskPercent(request.Equity, stopDistance, request.Volume);
            runtimeState.SetLatestSingleTradeRiskPct(singleTradeRiskPct);
            var decision = RiskValidator.Evaluate(
                new ProposedTrade(request.EntryPrice, request.StopLoss, request.Volume),
                new AccountRiskSnapshot(request.Equity, request.CumulativeDailyLoss, request.StartingDailyBalance, request.MonthlyProfit, request.StartingMonthlyBalance, request.SystemState));
            return Results.Ok(new RiskEvaluateResponse(decision.IsAccepted, decision.NextState, decision.EffectiveMaxRiskPct, decision.ReasonCode));
        });

        testApi.MapPost("/risk/state", async (RiskSnapshotUpsertRequest request, IConfiguration configuration, IOptions<AdminSecurityOptions> securityOptions, CancellationToken cancellationToken) =>
        {
            if (!Enum.IsDefined(typeof(RiskSystemState), request.SystemState))
            {
                return Results.BadRequest("Invalid SystemState.");
            }

            if (request.LockReason.HasValue && !Enum.IsDefined(typeof(RiskReasonCode), request.LockReason.Value))
            {
                return Results.BadRequest("Invalid LockReason.");
            }

            var key = securityOptions.Value.DefaultScopeKey;
            var repository = AdminRiskRepositoryFactory.Create(configuration);
            var current = await repository.GetAsync(key, cancellationToken);
            var now = DateTime.UtcNow;
            var next = new RiskStateSnapshot(key, request.SystemState, request.DailyLoss, request.StartingDailyBalance, request.MonthlyProfit, request.StartingMonthlyBalance, request.EffectiveMaxRiskPct, (current?.Version ?? 0) + 1, now, request.LockReason);
            var reason = request.LockReason ?? RiskReasonCode.Accepted;
            var command = new RiskStateTransitionCommand(next, new RiskStateTransitionEvent(Guid.NewGuid().ToString("N"), key, current?.SystemState ?? RiskSystemState.Active, next.SystemState, reason, RiskTransitionHashBuilder.Compute(next, reason), now));
            var transitioned = await repository.TryTransitionAsync(key, current?.Version ?? 0, command, cancellationToken);
            return transitioned ? Results.Ok(next) : Results.Conflict();
        });

        testApi.MapGet("/risk/state", async (IConfiguration configuration, IOptions<AdminSecurityOptions> securityOptions, CancellationToken cancellationToken) =>
        {
            var key = securityOptions.Value.DefaultScopeKey;
            var repository = AdminRiskRepositoryFactory.Create(configuration);
            var state = await repository.GetAsync(key, cancellationToken);
            return state is null ? Results.NotFound() : Results.Ok(state);
        });

        testApi.MapPost("/risk/recover", async (RiskStateRecoveryService recoveryService, IRiskStateRepository repository, IHubContext<LivePriceHub> hubContext, IOptions<AdminSecurityOptions> securityOptions, IRiskRuntimeState runtimeState, CancellationToken cancellationToken) =>
        {
            var key = securityOptions.Value.DefaultScopeKey;
            await recoveryService.RecoverAsync(key, cancellationToken);
            var snapshot = await repository.GetAsync(key, cancellationToken);
            if (snapshot.HasValue)
            {
                await hubContext.Clients.All.SendAsync("RiskStateChanged", snapshot.Value, cancellationToken);
                await hubContext.Clients.All.SendAsync("RiskDashboardStateChanged", new RiskDashboardStateDto(snapshot.Value, runtimeState.LatestSingleTradeRiskPct ?? 0m), cancellationToken);
            }

            return Results.Ok(new
            {
                StartupRecoveryStatus = runtimeState.StartupRecoveryStatus,
                runtimeState.CurrentSnapshot.SystemState,
                runtimeState.IsTradingLocked,
                runtimeState.CurrentSnapshot.ScopeKey
            });
        });
    }

    private static void MapSimulatorEndpoint(RouteGroupBuilder testApi)
        => testApi.MapPost("/simulator/run", async (SimulatorRunRequest request, ISimulatorRunOrchestrator simulatorRunOrchestrator, CancellationToken cancellationToken) =>
        {
            var result = await simulatorRunOrchestrator.RunAsync(request, cancellationToken);
            return Results.Ok(result);
        });

    private static void MapStrategyAndAiEndpoints(RouteGroupBuilder testApi, WebApplication app)
    {
        testApi.MapPost("/strategy/evaluate", async (StrategyEvaluateRequest request, IStrategyEvaluationService evaluationService, CancellationToken cancellationToken) =>
        {
            var scorerMode = app.Configuration.GetValue<string>("AI:Mode") ?? AiScoringMode.Mock.ToString();
            var result = await evaluationService.EvaluateAsync(new StrategyEvaluationRequest(request.Bid, request.Ask, request.Ema20, request.Ema50, request.Ema200, request.BollingerUpper, request.BollingerLower, request.Support, request.Resistance, request.FibonacciLevel, request.Volatility, request.Session, request.Rsi, request.RiskLocked, scorerMode, request.ForcedProbability), cancellationToken);
            var moduleSignals = result.ModuleSignals.Select(signal => new StrategyModuleSignalResponse(signal.Module, signal.Priority, signal.Direction, signal.SourceLabel)).ToList();
            return Results.Ok(new StrategyEvaluateResponse(result.ResolvedDirection, result.Source, result.Probability, result.PassedConfidence, result.PassedRisk, result.FinalStatus, result.ScorerMode, moduleSignals));
        });

        testApi.MapPost("/ai/score", async (AiScoreRequest request, CancellationToken cancellationToken) =>
        {
            var options = Options.Create(new MlNetConfidenceScorerOptions { Mode = request.Mode, MockProbability = request.MockProbability, ModelPath = request.ModelPath ?? string.Empty });
            var validator = new MlNetConfidenceScorerOptionsValidator();
            var validation = validator.Validate(null, options.Value);
            if (!validation.Succeeded)
            {
                return Results.BadRequest("Invalid AI scoring configuration.");
            }

            var scorer = new ConfidenceScorerFactory(options, new Microsoft.Extensions.Logging.Abstractions.NullLogger<ConfidenceScorerFactory>()).Create();
            var probability = await scorer.ScoreAsync(new MarketFeatures(request.Volatility, request.Session, request.Rsi, request.Spread), cancellationToken);
            return Results.Ok(new AiScoreResponse(request.Mode, probability));
        });
    }

    private static void MapAdminEndpoints(RouteGroupBuilder testApi)
    {
        testApi.MapPost("/admin/kill-switch", async (KillSwitchRequest request, HttpContext httpContext, ISender sender, IOptions<AdminSecurityOptions> securityOptions, CancellationToken cancellationToken) =>
        {
            var options = securityOptions.Value;
            var actor = httpContext.User?.Identity?.Name;
            var result = await sender.Send(new CancelAllAndShutdownCommand(options.DefaultScopeKey, string.IsNullOrWhiteSpace(actor) ? "admin" : actor, string.IsNullOrWhiteSpace(request.Reason) ? "emergency_lock" : request.Reason, string.IsNullOrWhiteSpace(request.CorrelationId) ? Guid.NewGuid().ToString("N") : request.CorrelationId, DateTime.UtcNow), cancellationToken);
            return Results.Ok(result);
        });
    }
}
