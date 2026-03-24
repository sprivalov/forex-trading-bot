using System.Buffers.Binary;
using System.Text;
using Apex.Application.MarketData;
using Apex.Domain.ValueObjects;

namespace Apex.Infrastructure.Backtesting;

public sealed class CustomBinaryTickDecoder : IBinaryTickDecoder
{
    public const int RecordSizeBytes = 28;
    int IBinaryTickDecoder.RecordSizeBytes => RecordSizeBytes;

    public TickData Decode(ReadOnlySpan<byte> record, decimal pipScale)
    {
        if (record.Length < RecordSizeBytes)
        {
            throw new ArgumentException("Record size is too small.", nameof(record));
        }

        var epochMicros = BinaryPrimitives.ReadInt64LittleEndian(record[..8]);
        var symbolText = Encoding.ASCII.GetString(record.Slice(8, 8)).TrimEnd('\0', ' ');
        var bidPips = BinaryPrimitives.ReadInt32LittleEndian(record.Slice(16, 4));
        var askPips = BinaryPrimitives.ReadInt32LittleEndian(record.Slice(20, 4));
        var timestampUtc = DateTime.UnixEpoch.AddTicks(epochMicros * 10L);

        return new TickData(
            new Symbol(symbolText),
            bidPips / pipScale,
            askPips / pipScale,
            DateTime.SpecifyKind(timestampUtc, DateTimeKind.Utc));
    }
}
