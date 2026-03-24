using System.Text.Json;
using Apex.Domain.Risk;

namespace Apex.Infrastructure.Risk;

public static class RiskStateJsonContract
{
    public static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static string SerializeSnapshot(RiskStateSnapshot snapshot)
        => JsonSerializer.Serialize(snapshot, SerializerOptions);

    public static RiskStateSnapshot? DeserializeSnapshot(string payload)
        => JsonSerializer.Deserialize<RiskStateSnapshot>(payload, SerializerOptions);

    public static string SerializeTransitionEvent(RiskStateTransitionEvent transitionEvent)
        => JsonSerializer.Serialize(transitionEvent, SerializerOptions);

    public static RiskStateTransitionEvent? DeserializeTransitionEvent(string payload)
        => JsonSerializer.Deserialize<RiskStateTransitionEvent>(payload, SerializerOptions);
}
