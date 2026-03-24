using Apex.Application.MarketData;
using Apex.Domain.MarketData;
using Apex.Domain.ValueObjects;
using Apex.Infrastructure.MarketData;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Apex.Application.Tests.MarketData;

public sealed class PostgresMarketDataPersistenceTests
{
    [Fact]
    public async Task EfTimeSeriesRepository_UpsertAndReadTicks_IsIdempotent()
    {
        var dbName = $"apex-md-{Guid.NewGuid():N}";
        await using var db = CreateInMemoryContext(dbName);
        await db.Database.EnsureCreatedAsync();
        var repository = new EfTimeSeriesRepository(() => CreateInMemoryContext(dbName));
        var symbol = new Symbol("EURUSD");
        var timestamp = new DateTime(2026, 3, 24, 0, 0, 0, DateTimeKind.Utc);

        await repository.UpsertTicksAsync(
            symbol,
            MarketDataSource.Primary,
            [new DomainTick(symbol, 1.1000m, 1.1002m, timestamp)],
            CancellationToken.None);
        await repository.UpsertTicksAsync(
            symbol,
            MarketDataSource.Primary,
            [new DomainTick(symbol, 1.2000m, 1.2002m, timestamp)],
            CancellationToken.None);

        var stored = await repository.ReadTicksAsync(
            symbol,
            MarketDataSource.Primary,
            timestamp.AddMinutes(-1),
            timestamp.AddMinutes(1),
            CancellationToken.None);

        Assert.Single(stored);
        Assert.Equal(1.2000m, stored[0].Bid);
    }

    [Fact]
    public async Task EfCheckpointRepository_SaveAndListWatermarks_RoundTrips()
    {
        var dbName = $"apex-md-{Guid.NewGuid():N}";
        await using var db = CreateInMemoryContext(dbName);
        await db.Database.EnsureCreatedAsync();
        var repository = new EfIngestionCheckpointRepository(() => CreateInMemoryContext(dbName));
        var symbol = new Symbol("EURUSD");
        var watermark = new DateTime(2026, 3, 24, 1, 0, 0, DateTimeKind.Utc);

        await repository.SaveWatermarkUtcAsync(
            symbol,
            MarketDataSource.Primary,
            MarketDataTimeframe.Tick,
            watermark,
            CancellationToken.None);

        var loaded = await repository.GetWatermarkUtcAsync(
            symbol,
            MarketDataSource.Primary,
            MarketDataTimeframe.Tick,
            CancellationToken.None);
        var rows = await repository.ListWatermarksAsync(CancellationToken.None);

        Assert.Equal(watermark, loaded);
        Assert.Contains(rows, x => x.Symbol.Value == symbol.Value && x.Source == MarketDataSource.Primary);
    }

    [Fact]
    public async Task EfTimeSeriesRepository_RetriesOnce_WhenUniqueViolationOccursOnSave()
    {
        var dbName = $"apex-md-{Guid.NewGuid():N}";
        var throwingInterceptor = new ThrowOnFirstSaveChangesInterceptor();
        await using var db = CreateInMemoryContext(dbName, throwingInterceptor);
        await db.Database.EnsureCreatedAsync();
        var repository = new EfTimeSeriesRepository(() => CreateInMemoryContext(dbName, throwingInterceptor));
        var symbol = new Symbol("EURUSD");
        var timestamp = new DateTime(2026, 3, 24, 0, 0, 0, DateTimeKind.Utc);

        await repository.UpsertTicksAsync(
            symbol,
            MarketDataSource.Primary,
            [new DomainTick(symbol, 1.1000m, 1.1002m, timestamp)],
            CancellationToken.None);

        var stored = await repository.ReadTicksAsync(
            symbol,
            MarketDataSource.Primary,
            timestamp.AddMinutes(-1),
            timestamp.AddMinutes(1),
            CancellationToken.None);

        Assert.Single(stored);
    }

    [Fact]
    public void AddMarketDataIngestion_PostgresMode_RequiresConnectionString()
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
                ["MarketData:Persistence:Mode"] = "Postgres"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMarketDataIngestion(config);

        using var provider = services.BuildServiceProvider();
        var ex = Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<MarketDataPersistenceOptions>());
        Assert.Contains("ConnectionString", ex.Message);
    }

    private static MarketDataDbContext CreateInMemoryContext(string dbName, SaveChangesInterceptor? interceptor = null)
    {
        var builder = new DbContextOptionsBuilder<MarketDataDbContext>()
            .UseInMemoryDatabase(dbName);
        if (interceptor is not null)
        {
            builder.AddInterceptors(interceptor);
        }

        var options = builder.Options;
        return new MarketDataDbContext(options);
    }

    private sealed class ThrowOnFirstSaveChangesInterceptor : SaveChangesInterceptor
    {
        private int _count;

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            _count++;
            if (_count == 1)
            {
                throw new DbUpdateException("unique violation");
            }

            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }
}
