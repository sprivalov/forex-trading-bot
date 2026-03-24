using System.Buffers;
using System.IO.Pipelines;
using Apex.Application.Backtesting;
using Apex.Application.MarketData;

namespace Apex.Infrastructure.Backtesting;

public sealed class HistoricalBinaryProvider : IPriceProvider
{
    private readonly Stream _source;
    private readonly IBinaryTickDecoder _decoder;
    private readonly decimal _pipScale;

    public HistoricalBinaryProvider(Stream source, IBinaryTickDecoder decoder, decimal pipScale)
    {
        _source = source;
        _decoder = decoder;
        _pipScale = pipScale;
    }

    public async IAsyncEnumerable<TickData> ReadTicksAsync(
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var reader = PipeReader.Create(_source, new StreamPipeReaderOptions(leaveOpen: true));

        while (true)
        {
            var readResult = await reader.ReadAsync(cancellationToken).ConfigureAwait(false);
            var buffer = readResult.Buffer;

            while (buffer.Length >= _decoder.RecordSizeBytes)
            {
                var record = buffer.Slice(0, _decoder.RecordSizeBytes);
                Span<byte> local = stackalloc byte[_decoder.RecordSizeBytes];
                record.CopyTo(local, _decoder.RecordSizeBytes);
                yield return _decoder.Decode(local, _pipScale);
                buffer = buffer.Slice(_decoder.RecordSizeBytes);
            }

            reader.AdvanceTo(buffer.Start, buffer.End);
            if (readResult.IsCompleted)
            {
                if (!buffer.IsEmpty)
                {
                    throw new InvalidDataException(
                        $"Historical binary stream has trailing {buffer.Length} byte(s), expected full {_decoder.RecordSizeBytes}-byte records.");
                }

                break;
            }
        }

        await reader.CompleteAsync().ConfigureAwait(false);
    }
}

file static class SequenceCopyExtensions
{
    public static void CopyTo(this ReadOnlySequence<byte> source, Span<byte> destination, int expectedSize)
    {
        if (destination.Length < expectedSize)
        {
            throw new ArgumentException("Destination span is too small.", nameof(destination));
        }

        var offset = 0;
        foreach (var segment in source)
        {
            segment.Span.CopyTo(destination[offset..]);
            offset += segment.Length;
        }
    }
}
