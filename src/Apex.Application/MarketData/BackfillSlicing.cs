using Apex.Domain.ValueObjects;

namespace Apex.Application.MarketData;

public readonly record struct BackfillSlice(
    Symbol Symbol,
    DateTime StartUtc,
    DateTime EndUtc,
    int Sequence);

public static class BackfillSlicePlanner
{
    public static IReadOnlyList<BackfillSlice> BuildHourlySlices(Symbol symbol, DateTime startUtc, DateTime endUtc)
    {
        if (endUtc <= startUtc)
        {
            return [];
        }

        var slices = new List<BackfillSlice>();
        var cursor = DateTime.SpecifyKind(startUtc, DateTimeKind.Utc);
        var end = DateTime.SpecifyKind(endUtc, DateTimeKind.Utc);
        var sequence = 0;
        while (cursor < end)
        {
            var next = cursor.AddHours(1);
            var sliceEnd = next < end ? next : end;
            slices.Add(new BackfillSlice(symbol, cursor, sliceEnd, sequence++));
            cursor = sliceEnd;
        }

        return slices;
    }
}
