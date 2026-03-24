using System.Globalization;
using System.IO.Compression;
using System.Text;
using Apex.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace Apex.Infrastructure.MarketData;

public sealed class FixtureDukascopyHistoricalClient : IDukascopyHistoricalClient
{
    private static readonly Uri MockRequestUri = new("https://mock.local/fixture", UriKind.Absolute);

    private const decimal SyntheticBidStart = 1.09990m;
    private const decimal SyntheticAskStart = 1.10000m;
    private const decimal SyntheticIncrement = 0.00001m;
    private const int SyntheticRowCount = 100;

    private readonly string _fixtureDirectory;
    private readonly ILogger<FixtureDukascopyHistoricalClient> _logger;

    public FixtureDukascopyHistoricalClient(string fixtureDirectory, ILogger<FixtureDukascopyHistoricalClient> logger)
    {
        _fixtureDirectory = fixtureDirectory;
        _logger = logger;
    }

    public Task<DukascopyDownloadPayload> DownloadTickPayloadAsync(
        Symbol symbol,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        ValidateSymbolForPath(symbol.Value, nameof(symbol));

        var start = DateTime.SpecifyKind(startUtc, DateTimeKind.Utc);
        var end = DateTime.SpecifyKind(endUtc, DateTimeKind.Utc);
        var path = Path.Combine(_fixtureDirectory, symbol.Value, $"{start:yyyyMMdd}-{end:yyyyMMdd}.csv");
        var fullPath = Path.GetFullPath(path);
        var fixtureRoot = Path.GetFullPath(_fixtureDirectory);
        if (!fullPath.StartsWith(fixtureRoot, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("Symbol yields path outside fixture directory.", nameof(symbol));
        }

        byte[] content;
        if (File.Exists(path))
        {
            try
            {
                var rawBytes = File.ReadAllBytes(path);
                content = CompressCsv(rawBytes);
                _logger.LogDebug("Served fixture file {Path}", path);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to read fixture file {Path}.", path);
                throw;
            }
        }
        else
        {
            content = GenerateSyntheticPayload(start);
            _logger.LogDebug(
                "Served synthetic payload for {Symbol} {Start:yyyyMMdd}-{End:yyyyMMdd}",
                symbol.Value,
                start,
                end);
        }

        return Task.FromResult(new DukascopyDownloadPayload(content, null, 1, MockRequestUri));
    }

    private static void ValidateSymbolForPath(string symbolValue, string paramName)
    {
        if (string.IsNullOrWhiteSpace(symbolValue) ||
            symbolValue.Contains("..", StringComparison.Ordinal) ||
            symbolValue.IndexOfAny(['/', '\\']) >= 0)
        {
            throw new ArgumentException("Symbol must not be empty or contain path separators or traversal.", paramName);
        }
    }

    private static byte[] CompressCsv(byte[] rawCsv)
    {
        using var stream = new MemoryStream();
        using (var gzip = new GZipStream(stream, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            gzip.Write(rawCsv, 0, rawCsv.Length);
        }

        return stream.ToArray();
    }

    private static byte[] GenerateSyntheticPayload(DateTime startUtc)
    {
        var lines = new List<string>(SyntheticRowCount);
        for (var i = 0; i < SyntheticRowCount; i++)
        {
            var ts = startUtc.AddSeconds(i);
            var unixMs = new DateTimeOffset(ts).ToUnixTimeMilliseconds();
            var bid = SyntheticBidStart + (i * SyntheticIncrement);
            var ask = SyntheticAskStart + (i * SyntheticIncrement);
            lines.Add(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2}", unixMs, bid, ask));
        }

        return CreateCompressedPayload(lines);
    }

    private static byte[] CreateCompressedPayload(IReadOnlyList<string> lines)
    {
        using var stream = new MemoryStream();
        using (var gzip = new GZipStream(stream, CompressionLevel.SmallestSize, leaveOpen: true))
        using (var writer = new StreamWriter(gzip, Encoding.UTF8))
        {
            foreach (var line in lines)
            {
                writer.WriteLine(line);
            }
        }

        return stream.ToArray();
    }
}
