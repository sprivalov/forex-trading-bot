using Apex.Application.MarketData;
using Apex.Domain.MarketData;
using Apex.Domain.ValueObjects;
using Apex.Infrastructure.MarketData;

namespace Apex.Application.Tests.MarketData;

public sealed class DatasetAssemblyServiceTests
{
    [Fact]
    public async Task BuildAsync_PrefersSecondaryAdjustedBars_AndReturnsDeterministicHash()
    {
        var symbol = new Symbol("AAPL");
        var repository = new InMemoryTimeSeriesRepository();
        var timestamp = new DateTime(2026, 3, 20, 0, 0, 0, DateTimeKind.Utc);
        await repository.UpsertDailyBarsAsync(symbol, MarketDataSource.Primary, [
            new DomainOhlcv(symbol, 100m, 110m, 90m, 105m, 100m, timestamp, false)
        ], CancellationToken.None);
        await repository.UpsertDailyBarsAsync(symbol, MarketDataSource.Secondary, [
            new DomainOhlcv(symbol, 99m, 109m, 89m, 104m, 110m, timestamp, true)
        ], CancellationToken.None);
        var service = new DatasetAssemblyService(repository);
        var request = new DatasetBuildRequest(
            symbol,
            timestamp,
            timestamp.AddDays(1),
            timestamp,
            timestamp.AddDays(1),
            "v1");

        var first = await service.BuildAsync(request, secondaryValidationPassed: true, CancellationToken.None);
        var second = await service.BuildAsync(request, secondaryValidationPassed: true, CancellationToken.None);

        Assert.Equal(first.Manifest.DatasetHash, second.Manifest.DatasetHash);
        Assert.Equal(104m, first.InSampleBars[0].Close);
        Assert.Equal("v1", first.Manifest.AdjustmentPolicyVersion);
        Assert.Contains("Secondary", first.Manifest.SourceProvenance, StringComparison.Ordinal);
        Assert.True(first.Manifest.SecondaryValidationPassed);
    }
}
