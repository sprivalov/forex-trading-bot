using System.Globalization;
using System.IO.Compression;
using Apex.Domain.MarketData;
using Apex.Domain.ValueObjects;

namespace Apex.Infrastructure.MarketData;

public sealed class DukascopyPayloadDecoder
{
    public IReadOnlyList<DomainTick> DecodeTicks(Symbol symbol, byte[] compressedPayload, CancellationToken cancellationToken)
    {
        if (compressedPayload.Length == 0)
        {
            return [];
        }

        using var memoryStream = new MemoryStream(compressedPayload, writable: false);
        using var gzip = new GZipStream(memoryStream, CompressionMode.Decompress, leaveOpen: false);
        using var reader = new StreamReader(gzip);
        var ticks = new List<DomainTick>();

        while (!reader.EndOfStream)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var line = reader.ReadLine();
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            var parts = line.Split(',', StringSplitOptions.TrimEntries);
            if (parts.Length != 3)
            {
                throw new InvalidDataException("Invalid Dukascopy payload row shape.");
            }

            if (!long.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var unixMs))
            {
                throw new InvalidDataException("Dukascopy payload contains invalid timestamp.");
            }

            if (!decimal.TryParse(parts[1], NumberStyles.Number, CultureInfo.InvariantCulture, out var bid) ||
                !decimal.TryParse(parts[2], NumberStyles.Number, CultureInfo.InvariantCulture, out var ask))
            {
                throw new InvalidDataException("Dukascopy payload contains invalid decimal price.");
            }

            var timestamp = DateTime.SpecifyKind(DateTimeOffset.FromUnixTimeMilliseconds(unixMs).UtcDateTime, DateTimeKind.Utc);
            ticks.Add(new DomainTick(symbol, bid, ask, timestamp));
        }

        return ticks;
    }
}
