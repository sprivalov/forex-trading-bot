using Apex.Engine.Health;
using Apex.Contracts.Configuration;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace Apex.Application.Tests;

public sealed class DependencyReadinessHealthCheckTests
{
    [Fact]
    public async Task CheckHealthAsync_ReturnsUnhealthy_WhenFixConfigIsMissing()
    {
        var sut = new DependencyReadinessHealthCheck(
            Options.Create(new FixGatewayOptions { TradeConfigPath = "/path/that/does/not/exist/fix.cfg" }),
            new FakeRedisProbe(true));

        var result = await sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
    }

    [Fact]
    public async Task CheckHealthAsync_ReturnsUnhealthy_WhenRedisProbeFails()
    {
        var fixConfig = Path.GetTempFileName();
        try
        {
            var sut = new DependencyReadinessHealthCheck(
                Options.Create(new FixGatewayOptions { TradeConfigPath = fixConfig }),
                new FakeRedisProbe(false));

            var result = await sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

            Assert.Equal(HealthStatus.Unhealthy, result.Status);
        }
        finally
        {
            File.Delete(fixConfig);
        }
    }

    [Fact]
    public async Task CheckHealthAsync_ReturnsHealthy_WhenDependenciesAreReady()
    {
        var fixConfig = Path.GetTempFileName();
        try
        {
            var sut = new DependencyReadinessHealthCheck(
                Options.Create(new FixGatewayOptions { TradeConfigPath = fixConfig }),
                new FakeRedisProbe(true));

            var result = await sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

            Assert.Equal(HealthStatus.Healthy, result.Status);
        }
        finally
        {
            File.Delete(fixConfig);
        }
    }

    [Fact]
    public async Task CheckHealthAsync_ReturnsUnhealthy_WhenMarketDataSessionEnabledAndConfigMissing()
    {
        var fixConfig = Path.GetTempFileName();
        try
        {
            var sut = new DependencyReadinessHealthCheck(
                Options.Create(new FixGatewayOptions
                {
                    TradeConfigPath = fixConfig,
                    EnableMarketDataSession = true,
                    MarketDataConfigPath = "/missing/md.cfg"
                }),
                new FakeRedisProbe(true));

            var result = await sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

            Assert.Equal(HealthStatus.Unhealthy, result.Status);
        }
        finally
        {
            File.Delete(fixConfig);
        }
    }

    [Fact]
    public async Task CheckHealthAsync_ReturnsHealthy_WhenDemoModeTrueAndFixConfigMissing()
    {
        var sut = new DependencyReadinessHealthCheck(
            Options.Create(new FixGatewayOptions
            {
                DemoMode = true,
                TradeConfigPath = string.Empty
            }),
            new FakeRedisProbe(true));

        var result = await sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        Assert.Equal(HealthStatus.Healthy, result.Status);
    }

    private sealed class FakeRedisProbe(bool ready) : IRedisReadinessProbe
    {
        public Task<bool> IsReadyAsync(CancellationToken cancellationToken) => Task.FromResult(ready);
    }
}
