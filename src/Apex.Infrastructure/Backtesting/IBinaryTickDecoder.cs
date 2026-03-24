using Apex.Application.MarketData;

namespace Apex.Infrastructure.Backtesting;

public interface IBinaryTickDecoder
{
    int RecordSizeBytes { get; }
    TickData Decode(ReadOnlySpan<byte> record, decimal pipScale);
}
