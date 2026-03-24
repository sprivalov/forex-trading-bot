using System.Threading.Channels;
using Apex.Admin.Security;
using Apex.Admin.Services;
using Apex.Admin.Testing;
using Apex.Application.AI;
using Apex.Application.Admin;
using Apex.Application.Backtesting;
using Apex.Application.MarketData;
using Apex.Application.Orchestration;
using Apex.Application.Risk;
using Apex.Application.Shutdown;
using Apex.Application.Strategies;
using Apex.Contracts.Configuration;
using Apex.Domain.ValueObjects;
using Apex.Infrastructure.AI;
using Apex.Infrastructure.Fix;
using Apex.Infrastructure.MarketData;
using Apex.Infrastructure.Risk;
using MediatR;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using MudBlazor.Services;

namespace Apex.Admin.Extensions;

public static class AdminServiceCollectionExtensions
{
    public static IServiceCollection AddAdminServices(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        services.AddRazorPages();
        services.AddServerSideBlazor();
        services.AddHttpClient();
        services.AddMudServices();
        services.AddSignalR();

        services
            .AddOptions<AdminSecurityOptions>()
            .Bind(configuration.GetSection("AdminSecurity"))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<AdminSecurityOptions>, AdminSecurityOptionsValidator>();
        services.AddSingleton<IHubAccessTokenService, HubAccessTokenService>();
        services
            .AddOptions<AdminHubQueryLimitsOptions>()
            .Bind(configuration.GetSection(AdminHubQueryLimitsOptions.SectionName))
            .Validate(static o =>
                o.DailyBarsLimitDefault > 0 &&
                o.KillSwitchAuditCountDefault > 0 &&
                o.RiskTransitionHistoryCountDefault > 0,
                "Admin hub query limit defaults must be positive.")
            .ValidateOnStart();

        services
            .AddOptions<MlNetConfidenceScorerOptions>()
            .Bind(configuration.GetSection("AI"))
            .ValidateOnStart();
        services
            .AddOptions<FixGatewayOptions>()
            .Bind(configuration.GetSection("FIX"));
        services
            .AddOptions<Apex.Contracts.Configuration.ChannelOptions>()
            .Bind(configuration.GetSection("Channel"))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton<IValidateOptions<MlNetConfidenceScorerOptions>, MlNetConfidenceScorerOptionsValidator>();
        services.AddSingleton<ConfidenceScorerFactory>();
        services.AddSingleton<Apex.Application.AI.IConfidenceScorer>(sp => sp.GetRequiredService<ConfidenceScorerFactory>().Create());
        services
            .AddAuthentication(AdminApiKeyAuthenticationHandler.SchemeName)
            .AddScheme<AuthenticationSchemeOptions, AdminApiKeyAuthenticationHandler>(
                AdminApiKeyAuthenticationHandler.SchemeName,
                _ => { });
        services.AddAuthorization();
        services.AddHealthChecks()
            .AddCheck<KillSwitchAuditReconciliationHealthCheck>("kill-switch-audit-reconciliation");

        services.AddSingleton(sp =>
        {
            var channelOptions = sp.GetRequiredService<IOptions<Apex.Contracts.Configuration.ChannelOptions>>().Value;
            return Channel.CreateBounded<TickData>(new BoundedChannelOptions(channelOptions.TickDataCapacity)
            {
                SingleReader = true,
                SingleWriter = false,
                FullMode = BoundedChannelFullMode.DropOldest
            });
        });
        services.AddSingleton<ILivePriceSink, LivePriceChannelSink>();
        services.AddSingleton<IRiskStateRepository>(_ => CreateRiskRepository(configuration));
        services.AddSingleton<IRiskRuntimeState, InMemoryRiskRuntimeState>();
        services.AddSingleton<IFixIdentityProvider, FixIdentityProvider>();
        services.AddSingleton<DemoFixHealthState>();
        services.AddSingleton<DemoSignalState>();
        services.AddSingleton<IMarketFeatureProvider, DefaultMarketFeatureProvider>();
        services.AddSingleton<FixSessionStatusFactory>(sp =>
            new FixSessionStatusFactory(
                sp.GetRequiredService<IFixIdentityProvider>(),
                sp.GetRequiredService<IOptions<FixGatewayOptions>>().Value.DemoMode
                    ? sp.GetRequiredService<DemoFixHealthState>()
                    : null));
        services.AddSingleton<IDemoSeedCheckpointStore, FileDemoSeedCheckpointStore>();
        services.AddSingleton<IFixSessionManager>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<FixGatewayOptions>>().Value;
            if (options.DemoMode)
            {
                return new NullFixSessionManager();
            }

            return new ReadOnlyFixSessionManager();
        });

        services.AddSingleton<RiskStateRecoveryService>();
        services.AddSingleton<AdminTelemetryService>();
        services.AddSingleton<IKillSwitchAuditReconciliationMonitor, KillSwitchAuditReconciliationMonitor>();
        services.AddSingleton<IStrategyHubFacade, StrategyHubFacade>();
        services.AddSingleton<IMarketDataHubFacade, MarketDataHubFacade>();
        services.AddSingleton<IFixHubFacade, FixHubFacade>();
        services.AddSingleton<SimulatorRunHistoryStore>();
        services.AddSingleton<ISimulatorHubFacade, SimulatorHubFacade>();
        services.AddSingleton<IRiskHubFacade, RiskHubFacade>();
        services.AddSingleton<IKillSwitchAuditRepository, FileKillSwitchAuditRepository>();
        services.AddSingleton<ICancelAllAndShutdownExecutor, CancelAllAndShutdownExecutor>();
        services.AddScoped<HubUriResolver>();
        services.AddSingleton<IStrategyEvaluationService, StrategyEvaluationService>();
        services.AddSingleton<ISimulatorRunOrchestrator, SimulatorRunOrchestrator>();
        services.AddSingleton<DemoSeedCoordinator>();
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssemblyContaining<CancelAllAndShutdownCommand>());
        services.AddMarketDataIngestion(configuration, environment);
        services.AddHostedService<LivePriceBroadcastService>();
        services.AddHostedService<MockTickProducerService>();
        services.AddHostedService<FixSessionChangedBroadcastService>();
        if (configuration.GetValue<bool>("FIX:DemoMode", false))
        {
            services.AddHostedService<DemoFixHeartbeatService>();
            services.AddHostedService<DemoTradeSimulationService>();
        }

        return services;
    }

    private static RedisRiskStateRepository CreateRiskRepository(IConfiguration configuration)
    {
        var options = configuration.GetSection("Redis").Get<RedisOptions>() ?? new RedisOptions();
        return new RedisRiskStateRepository(new RedisRiskStateRepositoryOptions(
            options.Host,
            options.Port,
            options.ConnectTimeoutMs,
            options.UseTls,
            options.AllowInvalidServerCertificate,
            options.Username,
            options.Password));
    }
}
