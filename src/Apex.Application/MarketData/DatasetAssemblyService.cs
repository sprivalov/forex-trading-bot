using System.Security.Cryptography;
using System.Text;
using Apex.Domain.MarketData;
using Apex.Domain.ValueObjects;

namespace Apex.Application.MarketData;

public readonly record struct DatasetBuildRequest(
    Symbol Symbol,
    DateTime InSampleStartUtc,
    DateTime InSampleEndUtc,
    DateTime OutOfSampleStartUtc,
    DateTime OutOfSampleEndUtc,
    string AdjustmentPolicyVersion);

public readonly record struct OosManifest(
    Symbol Symbol,
    string AdjustmentPolicyVersion,
    string SourceProvenance,
    bool SecondaryValidationPassed,
    string DatasetHash);

public readonly record struct DatasetBuildResult(
    IReadOnlyList<DomainOhlcv> InSampleBars,
    IReadOnlyList<DomainOhlcv> OutOfSampleBars,
    OosManifest Manifest);

public sealed class DatasetAssemblyService
{
    private readonly ITimeSeriesRepository _repository;

    public DatasetAssemblyService(ITimeSeriesRepository repository)
    {
        _repository = repository;
    }

    public async Task<DatasetBuildResult> BuildAsync(
        DatasetBuildRequest request,
        bool secondaryValidationPassed,
        CancellationToken cancellationToken)
    {
        var secondaryInSample = await _repository.ReadDailyBarsAsync(
            request.Symbol,
            MarketDataSource.Secondary,
            request.InSampleStartUtc,
            request.InSampleEndUtc,
            cancellationToken).ConfigureAwait(false);
        var primaryInSample = await _repository.ReadDailyBarsAsync(
            request.Symbol,
            MarketDataSource.Primary,
            request.InSampleStartUtc,
            request.InSampleEndUtc,
            cancellationToken).ConfigureAwait(false);
        var secondaryOutOfSample = await _repository.ReadDailyBarsAsync(
            request.Symbol,
            MarketDataSource.Secondary,
            request.OutOfSampleStartUtc,
            request.OutOfSampleEndUtc,
            cancellationToken).ConfigureAwait(false);
        var primaryOutOfSample = await _repository.ReadDailyBarsAsync(
            request.Symbol,
            MarketDataSource.Primary,
            request.OutOfSampleStartUtc,
            request.OutOfSampleEndUtc,
            cancellationToken).ConfigureAwait(false);

        var inSample = BuildAdjustedPreferredSeries(secondaryInSample, primaryInSample);
        var outOfSample = BuildAdjustedPreferredSeries(secondaryOutOfSample, primaryOutOfSample);
        var sourceProvenance = "PrimaryTick+SecondaryAdjustedDaily";
        var hash = ComputeDeterministicHash(inSample, outOfSample, request.AdjustmentPolicyVersion, sourceProvenance);

        return new DatasetBuildResult(
            inSample,
            outOfSample,
            new OosManifest(
                request.Symbol,
                request.AdjustmentPolicyVersion,
                sourceProvenance,
                secondaryValidationPassed,
                hash));
    }

    private static IReadOnlyList<DomainOhlcv> BuildAdjustedPreferredSeries(
        IReadOnlyList<DomainOhlcv> secondaryBars,
        IReadOnlyList<DomainOhlcv> primaryBars)
    {
        var byDate = new Dictionary<DateOnly, DomainOhlcv>();
        foreach (var bar in primaryBars)
        {
            byDate[DateOnly.FromDateTime(DateTime.SpecifyKind(bar.TimestampUtc, DateTimeKind.Utc))] = bar;
        }

        foreach (var bar in secondaryBars)
        {
            if (!bar.IsAdjusted)
            {
                continue;
            }

            byDate[DateOnly.FromDateTime(DateTime.SpecifyKind(bar.TimestampUtc, DateTimeKind.Utc))] = bar;
        }

        return byDate
            .OrderBy(kv => kv.Key)
            .Select(kv => kv.Value)
            .ToArray();
    }

    private static string ComputeDeterministicHash(
        IReadOnlyList<DomainOhlcv> inSample,
        IReadOnlyList<DomainOhlcv> outOfSample,
        string policyVersion,
        string sourceProvenance)
    {
        var builder = new StringBuilder(4096);
        builder.Append(policyVersion).Append('|').Append(sourceProvenance).Append('|');
        AppendBars(builder, inSample);
        builder.Append('|');
        AppendBars(builder, outOfSample);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString())));
    }

    private static void AppendBars(StringBuilder builder, IReadOnlyList<DomainOhlcv> bars)
    {
        foreach (var bar in bars)
        {
            builder.Append(bar.Symbol.Value).Append('|')
                .Append(bar.Open).Append('|')
                .Append(bar.High).Append('|')
                .Append(bar.Low).Append('|')
                .Append(bar.Close).Append('|')
                .Append(bar.Volume).Append('|')
                .Append(bar.TimestampUtc.ToUniversalTime().Ticks).Append('|')
                .Append(bar.IsAdjusted).Append(';');
        }
    }
}
