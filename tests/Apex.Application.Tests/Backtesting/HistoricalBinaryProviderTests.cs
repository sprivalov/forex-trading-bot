using System.Buffers.Binary;
using Apex.Application.Backtesting;
using Apex.Application.MarketData;
using Apex.Domain.ValueObjects;
using Apex.Infrastructure.Backtesting;

namespace Apex.Application.Tests.Backtesting;

public sealed class HistoricalBinaryProviderTests
{
    [Fact]
    public async Task ReadTicksAsync_ParsesCustomBinaryRecords()
    {
        var buffer = new byte[CustomBinaryTickDecoder.RecordSizeBytes * 2];
        WriteRecord(buffer, 0, 1_710_000_000_000_000L, "EURUSD", 110000, 110020);
        WriteRecord(buffer, CustomBinaryTickDecoder.RecordSizeBytes, 1_710_000_000_100_000L, "EURUSD", 110010, 110030);
        using var stream = new MemoryStream(buffer);

        IPriceProvider provider = new HistoricalBinaryProvider(stream, new CustomBinaryTickDecoder(), pipScale: 100000m);

        var ticks = new List<TickData>();
        await foreach (var tick in provider.ReadTicksAsync(CancellationToken.None))
        {
            ticks.Add(tick);
        }

        Assert.Equal(2, ticks.Count);
        Assert.Equal("EURUSD", ticks[0].Symbol.Value);
        Assert.Equal(1.10000m, ticks[0].Bid);
        Assert.Equal(1.10020m, ticks[0].Ask);
        Assert.Equal(DateTimeKind.Utc, ticks[0].TimestampUtc.Kind);
    }

    [Fact]
    public async Task ReadTicksAsync_Throws_WhenStreamEndsWithPartialRecord()
    {
        var buffer = new byte[CustomBinaryTickDecoder.RecordSizeBytes + 3];
        WriteRecord(buffer, 0, 1_710_000_000_000_000L, "EURUSD", 110000, 110020);
        using var stream = new MemoryStream(buffer);
        IPriceProvider provider = new HistoricalBinaryProvider(stream, new CustomBinaryTickDecoder(), pipScale: 100000m);

        var error = await Assert.ThrowsAsync<InvalidDataException>(async () =>
        {
            await foreach (var _ in provider.ReadTicksAsync(CancellationToken.None))
            {
            }
        });

        Assert.Contains("trailing", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    private static void WriteRecord(byte[] buffer, int offset, long epochMicrosUtc, string symbol, int bidPips, int askPips)
    {
        BinaryPrimitives.WriteInt64LittleEndian(buffer.AsSpan(offset, 8), epochMicrosUtc);
        var symbolBytes = System.Text.Encoding.ASCII.GetBytes(symbol.PadRight(8, '\0'));
        symbolBytes.CopyTo(buffer.AsSpan(offset + 8, 8));
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(offset + 16, 4), bidPips);
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(offset + 20, 4), askPips);
        buffer[offset + 24] = 0;
        buffer[offset + 25] = 0;
        buffer[offset + 26] = 0;
        buffer[offset + 27] = 0;
    }
}
