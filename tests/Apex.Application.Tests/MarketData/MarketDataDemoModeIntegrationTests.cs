using Apex.Application.MarketData;
using Apex.Domain.ValueObjects;
using Apex.Infrastructure.MarketData;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Apex.Application.Tests.MarketData;

public sealed class MarketDataDemoModeIntegrationTests
{
    [Fact]
    public void DI_UseMock_SkipsHttpClient()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Environment"] = "Development",
                ["MarketData:Dukascopy:UseMock"] = "true",
                ["MarketData:Dukascopy:AllowUseMockWithoutHostEnv"] = "true",
                ["MarketData:Dukascopy:FixtureDirectory"] = "data/fixtures/dukascopy",
                ["MarketData:Tiingo:ApiToken"] = "test",
                ["MarketData:Tiingo:MaxRequestsPerSecond"] = "1",
                ["MarketData:Persistence:Mode"] = "InMemory"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMarketDataIngestion(config);

        using var provider = services.BuildServiceProvider();

        var client = provider.GetRequiredService<IDukascopyHistoricalClient>();

        Assert.IsType<FixtureDukascopyHistoricalClient>(client);
    }

    [Fact]
    public void DI_UseMock_ThrowsWhenHostEnvironmentNullAndNoOptIn()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Environment"] = "Development",
                ["MarketData:Dukascopy:UseMock"] = "true",
                ["MarketData:Dukascopy:FixtureDirectory"] = "data/fixtures/dukascopy"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();

        var ex = Assert.Throws<InvalidOperationException>(() => services.AddMarketDataIngestion(config));

        Assert.Contains("IHostEnvironment", ex.Message);
        Assert.Contains("AllowUseMockWithoutHostEnv", ex.Message);
    }

    [Fact]
    public void DI_UseMock_ThrowsWhenNotDevelopment()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Environment"] = "Production",
                ["MarketData:Dukascopy:UseMock"] = "true",
                ["MarketData:Dukascopy:AllowUseMockWithoutHostEnv"] = "true",
                ["MarketData:Dukascopy:FixtureDirectory"] = "data/fixtures/dukascopy"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();

        var ex = Assert.Throws<InvalidOperationException>(() => services.AddMarketDataIngestion(config));

        Assert.Contains("UseMock", ex.Message);
        Assert.Contains("Development", ex.Message);
    }

    [Fact]
    public void DI_TiingoUseMock_NoHttpClient()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Environment"] = "Development",
                ["MarketData:Dukascopy:UseMock"] = "true",
                ["MarketData:Dukascopy:AllowUseMockWithoutHostEnv"] = "true",
                ["MarketData:Dukascopy:FixtureDirectory"] = "data/fixtures/dukascopy",
                ["MarketData:Tiingo:UseMock"] = "true",
                ["MarketData:Tiingo:AllowUseMockWithoutHostEnv"] = "true",
                ["MarketData:Tiingo:FixtureDirectory"] = "data/fixtures/tiingo",
                ["MarketData:Tiingo:ApiToken"] = "",
                ["MarketData:Persistence:Mode"] = "InMemory"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMarketDataIngestion(config);

        using var provider = services.BuildServiceProvider();

        var providers = provider.GetServices<IMarketDataProvider>().ToArray();
        var secondary = providers.Single(p => p.Source == MarketDataSource.Secondary);
        Assert.IsType<FixtureTiingoDataAdapter>(secondary);
    }

    [Fact]
    public async Task DI_TiingoUseMock_NoApiTokenRequired()
    {
        var fixtureDir = Path.Combine(Path.GetTempPath(), $"tiingo-fixture-{Guid.NewGuid():N}");
        var symbolDir = Path.Combine(fixtureDir, "EURUSD");
        Directory.CreateDirectory(symbolDir);
        var json = """[{"date":"2026-01-15","open":1.105,"high":1.110,"low":1.102,"close":1.107,"volume":50000}]""";
        File.WriteAllText(Path.Combine(symbolDir, "tiingo-daily.json"), json);
        try
        {
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Environment"] = "Development",
                    ["MarketData:Dukascopy:UseMock"] = "true",
                    ["MarketData:Dukascopy:AllowUseMockWithoutHostEnv"] = "true",
                    ["MarketData:Dukascopy:FixtureDirectory"] = "data/fixtures/dukascopy",
                    ["MarketData:Tiingo:UseMock"] = "true",
                    ["MarketData:Tiingo:AllowUseMockWithoutHostEnv"] = "true",
                    ["MarketData:Tiingo:FixtureDirectory"] = fixtureDir,
                    ["MarketData:Tiingo:ApiToken"] = "",
                    ["MarketData:Persistence:Mode"] = "InMemory"
                })
                .Build();

            var services = new ServiceCollection();
            services.AddLogging();
            services.AddMarketDataIngestion(config);

            using var provider = services.BuildServiceProvider();
            var orchestrator = provider.GetRequiredService<HistoricalIngestionOrchestrator>();
            var window = new MarketDataWindow(
                new Symbol("EURUSD"),
                new DateTime(2026, 1, 15, 0, 0, 0, DateTimeKind.Utc),
                new DateTime(2026, 1, 16, 0, 0, 0, DateTimeKind.Utc));

            var metrics = await orchestrator.IngestAsync(window, CancellationToken.None);

            Assert.True(metrics.DailyRecords >= 1);
        }
        finally
        {
            Directory.Delete(fixtureDir, recursive: true);
        }
    }

    [Fact]
    public void DI_TiingoUseMock_ThrowsWhenHostEnvironmentNullAndNoOptIn()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Environment"] = "Development",
                ["MarketData:Dukascopy:UseMock"] = "true",
                ["MarketData:Dukascopy:AllowUseMockWithoutHostEnv"] = "true",
                ["MarketData:Dukascopy:FixtureDirectory"] = "data/fixtures/dukascopy",
                ["MarketData:Tiingo:UseMock"] = "true",
                ["MarketData:Tiingo:FixtureDirectory"] = "data/fixtures/tiingo"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();

        var ex = Assert.Throws<InvalidOperationException>(() => services.AddMarketDataIngestion(config));

        Assert.Contains("Tiingo", ex.Message);
        Assert.Contains("IHostEnvironment", ex.Message);
        Assert.Contains("AllowUseMockWithoutHostEnv", ex.Message);
    }

    [Fact]
    public void DI_TiingoUseMock_ThrowsWhenNotDevelopment()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Environment"] = "Production",
                ["MarketData:Dukascopy:UseMock"] = "false",
                ["MarketData:Dukascopy:BaseUrl"] = "https://datafeed.dukascopy.com",
                ["MarketData:Tiingo:UseMock"] = "true",
                ["MarketData:Tiingo:AllowUseMockWithoutHostEnv"] = "true",
                ["MarketData:Tiingo:FixtureDirectory"] = "data/fixtures/tiingo",
                ["MarketData:Tiingo:ApiToken"] = "dummy",
                ["MarketData:Persistence:Mode"] = "InMemory"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();

        var ex = Assert.Throws<InvalidOperationException>(() => services.AddMarketDataIngestion(config));

        Assert.Contains("Tiingo", ex.Message);
        Assert.Contains("UseMock", ex.Message);
        Assert.Contains("Development", ex.Message);
    }
}
