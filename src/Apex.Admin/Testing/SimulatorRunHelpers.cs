using System.Globalization;
using System.Text;
using Apex.Application.Backtesting;
using Apex.Application.MarketData;

namespace Apex.Admin.Testing;

public static class SimulatorRunHelpers
{
    public static byte[] BuildSyntheticBinaryTicks(int count, int recordSizeBytes)
    {
        var bytes = new byte[count * recordSizeBytes];
        for (var i = 0; i < count; i++)
        {
            var offset = i * recordSizeBytes;
            var micros = 1_710_000_000_000_000L + (i * 1_000L);
            var bidPips = 110000 + i;
            var askPips = bidPips + 20;

            System.Buffers.Binary.BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(offset, 8), micros);
            Encoding.ASCII.GetBytes("EURUSD\0\0").CopyTo(bytes.AsSpan(offset + 8, 8));
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(offset + 16, 4), bidPips);
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(offset + 20, 4), askPips);
        }

        return bytes;
    }

    public static string SerializeEquityCurve(IReadOnlyList<decimal> curve)
    {
        if (curve.Count == 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder(curve.Count * 24);
        for (var i = 0; i < curve.Count; i++)
        {
            builder
                .Append(i + 1)
                .Append('|')
                .Append(curve[i].ToString(CultureInfo.InvariantCulture))
                .Append(';');
        }

        return builder.ToString();
    }
}

public sealed class SharedEquityCurveSubscriber : ITickSubscriber
{
    public decimal Equity { get; private set; } = 10000m;
    public List<decimal> Curve { get; } = [];

    public ValueTask OnTickAsync(TickData tick, CancellationToken cancellationToken)
    {
        var spread = tick.Ask - tick.Bid;
        Equity -= spread * 1000m;
        Curve.Add(decimal.Round(Equity, 5, MidpointRounding.ToZero));
        return ValueTask.CompletedTask;
    }
}
