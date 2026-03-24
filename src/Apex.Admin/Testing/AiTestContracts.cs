using Apex.Infrastructure.AI;

namespace Apex.Admin.Testing;

public sealed record AiScoreRequest(
    AiScoringMode Mode,
    float MockProbability,
    decimal Volatility,
    string Session,
    decimal Rsi,
    decimal Spread,
    string? ModelPath);

public sealed record AiScoreResponse(
    AiScoringMode Mode,
    float Probability);
