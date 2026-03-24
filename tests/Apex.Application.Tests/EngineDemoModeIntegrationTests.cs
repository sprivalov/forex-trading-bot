using Apex.Application.Ports;
using Apex.Application.Shutdown;
using Apex.Contracts.Configuration;
using Apex.Engine.Extensions;
using Apex.Infrastructure.Fix;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Apex.Application.Tests;

public sealed class EngineDemoModeIntegrationTests
{
    [Fact]
    public void EngineDI_DemoMode_ResolvesNullGateway()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["FIX:DemoMode"] = "true",
                ["Environment"] = "Development"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddOptions<FixGatewayOptions>().Bind(config.GetSection("FIX"));
        services.AddSingleton<ITradingExecutionSink, NullTradingExecutionSink>();
        services.AddFixGatewayServices(config);

        using var provider = services.BuildServiceProvider();

        var gateway = provider.GetRequiredService<ITradingGateway>();
        var sessionManager = provider.GetRequiredService<IFixSessionManager>();

        Assert.IsType<NullTradingGateway>(gateway);
        Assert.IsType<NullFixSessionManager>(sessionManager);
    }

    [Fact]
    public void AddFixGatewayServices_Throws_WhenDemoModeTrueAndEnvironmentNotDevelopment()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["FIX:DemoMode"] = "true",
                ["Environment"] = "Production"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddOptions<FixGatewayOptions>().Bind(config.GetSection("FIX"));
        services.AddSingleton<ITradingExecutionSink, NullTradingExecutionSink>();

        var ex = Assert.Throws<InvalidOperationException>(() => services.AddFixGatewayServices(config));

        Assert.Contains("DemoMode", ex.Message);
        Assert.Contains("Development", ex.Message);
    }
}
