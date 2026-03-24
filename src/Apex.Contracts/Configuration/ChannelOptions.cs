using System.ComponentModel.DataAnnotations;

namespace Apex.Contracts.Configuration;

public sealed class ChannelOptions
{
    [Range(1, 1_000_000)]
    public int TickDataCapacity { get; init; } = 50_000;
}
