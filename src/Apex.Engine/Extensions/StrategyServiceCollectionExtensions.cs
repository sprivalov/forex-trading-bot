using Apex.Application.AI;
using Apex.Application.MarketData;
using Apex.Application.Orchestration;
using Apex.Application.Risk;
using Apex.Application.Strategies;
using Apex.Infrastructure.Strategies;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Apex.Engine.Extensions;

internal static class StrategyServiceCollectionExtensions
{
    public static IServiceCollection AddStrategyPipeline(this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddOptions<StrategyImplementationOptions>()
            .Bind(configuration.GetSection("Strategy"))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<IIndicatorEngine>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<StrategyImplementationOptions>>().Value;
            return new TradyIndicatorEngine(options);
        });
        services.AddSingleton<IStrategyModuleFactory>(sp =>
        {
            var indicatorEngine = sp.GetRequiredService<IIndicatorEngine>();
            var legacyModules = new IStrategyModule[]
            {
                new ScalperStrategyModule(),
                new SwingStrategyModule(),
                new TrendStrategyModule()
            };
            var tradyModules = new IStrategyModule[]
            {
                new ScalperStrategyModule(),
                new SwingStrategyModule(),
                new TradyTrendStrategyModule(indicatorEngine)
            };
            return new StrategyModuleFactory(legacyModules, tradyModules);
        });
        services.AddSingleton<StrategyOrchestrator>(sp =>
        {
            var channel = sp.GetRequiredService<System.Threading.Channels.Channel<TickData>>();
            var sink = sp.GetRequiredService<ILivePriceSink>();
            var implementationOptions = sp.GetRequiredService<IOptions<StrategyImplementationOptions>>().Value;
            var modules = sp
                .GetRequiredService<IStrategyModuleFactory>()
                .CreateModules(implementationOptions.ImplementationMode);
            var resolver = implementationOptions.ImplementationMode == StrategyImplementationMode.HybridCompare
                ? new HybridCompareSignalResolver(
                    sp.GetRequiredService<ISignalResolver>(),
                    implementationOptions.HybridTrendAuthority)
                : sp.GetRequiredService<ISignalResolver>();
            var dependencies = new StrategyOrchestrator.StrategyOrchestratorDependencies(
                modules,
                resolver,
                sp.GetRequiredService<IMarketFeatureProvider>(),
                sp.GetRequiredService<IConfidenceScorer>(),
                sp.GetRequiredService<IStrategyRiskGate>(),
                sp.GetRequiredService<IStrategyDecisionSink>(),
                ConfidenceThresholdPolicy.Default);
            return new StrategyOrchestrator(channel.Reader, sink, dependencies);
        });

        return services;
    }
}
