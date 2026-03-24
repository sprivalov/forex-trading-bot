using Apex.Application.Ports;
using Apex.Application.Shutdown;
using Apex.Contracts.Configuration;
using Apex.Engine.Configuration;
using Apex.Engine.Infrastructure;
using Apex.Infrastructure.Fix;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Apex.Engine.Extensions;

public static class FixGatewayServiceCollectionExtensions
{
    public static IServiceCollection AddFixGatewayServices(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment? hostEnvironment = null)
    {
        var demoMode = configuration.GetValue<bool>("FIX:DemoMode", false);

        if (demoMode)
        {
            var envName = hostEnvironment?.EnvironmentName ?? configuration.GetValue<string>("Environment", "Production");
            if (!string.Equals(envName, "Development", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "FIX:DemoMode is only allowed when Environment is Development. " +
                    "Do not enable DemoMode in production or staging.");
            }

            services.AddSingleton<ITradingGateway, NullTradingGateway>();
            services.AddSingleton<IFixSessionManager, NullFixSessionManager>();
        }
        else
        {
            services.AddSingleton<ITradingGateway, PepperstoneFixAdapter>();
            services.AddSingleton<IFixSessionManager, FixSessionManager>();
            services.AddSingleton<IValidateOptions<FixGatewayOptions>, FixGatewayOptionsValidator>();
            services.AddSingleton<IFixTradeSessionClient>(sp =>
            {
                var fixOptions = sp.GetRequiredService<IOptions<FixGatewayOptions>>().Value;
                var passwordEnvVar = fixOptions.PasswordSecretEnvVar;
                return new QuickFixTradeSessionHost(
                    fixOptions.TradeConfigPath,
                    fixOptions.MaxReconnectAttempts,
                    fixOptions.InitialReconnectBackoffMs,
                    sp.GetRequiredService<ITradingExecutionSink>(),
                    sp.GetRequiredService<ILogger<QuickFixTradeSessionHost>>(),
                    () => Environment.GetEnvironmentVariable(passwordEnvVar));
            });
        }

        return services;
    }
}
