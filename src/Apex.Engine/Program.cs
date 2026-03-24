using System.Threading.Channels;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using Apex.Application.AI;
using Apex.Application.MarketData;
using Apex.Application.Orchestration;
using Apex.Application.Ports;
using Apex.Application.Risk;
using Apex.Application.Strategies;
using Apex.Application.Shutdown;
using Apex.Contracts.Configuration;
using Apex.Engine.Configuration;
using Apex.Engine.Extensions;
using Apex.Engine.Health;
using Apex.Engine.Infrastructure;
using Apex.Engine.Services;
using Apex.Infrastructure.AI;
using Apex.Infrastructure.Fix;
using Apex.Infrastructure.MarketData;
using Apex.Infrastructure.Risk;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

var builder = Host.CreateApplicationBuilder(args);

// Stage 0 DI order: logging, state, engine.
builder.Services.AddLogging();
builder.Services.AddSingleton(new ActivitySource("Apex.Engine"));
builder.Services.AddSingleton(new Meter("Apex.Engine"));
builder.Services
    .AddOptions<Apex.Contracts.Configuration.ChannelOptions>()
    .Bind(builder.Configuration.GetSection("Channel"))
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddSingleton(sp =>
{
    var channelOptions = sp.GetRequiredService<IOptions<Apex.Contracts.Configuration.ChannelOptions>>().Value;
    return Channel.CreateBounded<TickData>(new BoundedChannelOptions(channelOptions.TickDataCapacity)
{
    SingleReader = true,
    SingleWriter = false,
    FullMode = BoundedChannelFullMode.DropOldest
});
});
builder.Services.AddSingleton<ITradingExecutionSink, NullTradingExecutionSink>();
builder.Services.AddSingleton<ILivePriceSink, NullLivePriceSink>();
builder.Services.AddSingleton<IRiskRuntimeState, InMemoryRiskRuntimeState>();
builder.Services.AddSingleton<IStrategyRiskGate, SentinelRiskGate>();
builder.Services.AddSingleton<ISignalResolver, PriorityChainSignalResolver>();
builder.Services.AddSingleton<IStrategyDecisionSink, NullStrategyDecisionSink>();
builder.Services.AddSingleton<Apex.Application.AI.IMarketFeatureProvider, Apex.Application.AI.DefaultMarketFeatureProvider>();
builder.Services
    .AddOptions<MlNetConfidenceScorerOptions>()
    .Bind(builder.Configuration.GetSection("AI"))
    .ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<MlNetConfidenceScorerOptions>, MlNetConfidenceScorerOptionsValidator>();
builder.Services.AddSingleton<ConfidenceScorerFactory>();
builder.Services.AddSingleton<Apex.Application.AI.IConfidenceScorer>(sp => sp.GetRequiredService<ConfidenceScorerFactory>().Create());
builder.Services.AddSingleton<IIngestionChannelController, ChannelIngestionController>();
builder.Services.AddSingleton<IRiskStateFlusher, RiskStateFlusher>();
builder.Services.AddMarketDataIngestion(builder.Configuration, builder.Environment);
builder.Services.AddSingleton<ShutdownCoordinator>();
builder.Services
    .AddOptions<FixGatewayOptions>()
    .Bind(builder.Configuration.GetSection("FIX"))
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services
    .AddOptions<RedisOptions>()
    .Bind(builder.Configuration.GetSection("Redis"))
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services
    .AddOptions<RiskStateOptions>()
    .Bind(builder.Configuration.GetSection("RiskState"))
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddFixGatewayServices(builder.Configuration, builder.Environment);
builder.Services.AddSingleton<IRedisReadinessProbe, TcpRedisReadinessProbe>();
builder.Services.AddSingleton<IRiskStateRepository>(sp =>
{
    var redisOptions = sp.GetRequiredService<IOptions<RedisOptions>>().Value;
    var options = new RedisRiskStateRepositoryOptions(
        redisOptions.Host,
        redisOptions.Port,
        redisOptions.ConnectTimeoutMs,
        redisOptions.UseTls,
        redisOptions.AllowInvalidServerCertificate,
        redisOptions.Username,
        redisOptions.Password);
    return new RedisRiskStateRepository(options);
});
builder.Services.AddSingleton<RiskStateRecoveryService>();
builder.Services.AddStrategyPipeline(builder.Configuration);
builder.Services.AddHostedService<TradingEngineService>();
builder.Services.AddHealthChecks().AddCheck<DependencyReadinessHealthCheck>("startup-dependencies");

var app = builder.Build();

// Startup gate: do not start engine when hard dependencies are unhealthy.
await StartupHealthGate.EnsureHealthyAsync(app, app.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping);
await app.RunAsync();

internal sealed class NullLivePriceSink : ILivePriceSink
{
    public ValueTask PublishAsync(TickData tickData, CancellationToken cancellationToken) => ValueTask.CompletedTask;
}
