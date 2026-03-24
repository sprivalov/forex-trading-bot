using Apex.Application.AI;

namespace Apex.Application.Tests.AI;

public sealed class ConfidenceScorerPerformanceTests
{
    [Fact]
    public async Task DefaultScorer_P95InferenceUnder10Milliseconds()
    {
        var scorer = new DefaultConfidenceScorer();
        var features = new MarketFeatures(0.001m, "London", 55m, 0.0001m);
        var measurements = new long[200];

        for (var i = 0; i < measurements.Length; i++)
        {
            var started = DateTime.UtcNow;
            _ = await scorer.ScoreAsync(features, CancellationToken.None);
            measurements[i] = (long)(DateTime.UtcNow - started).TotalMilliseconds;
        }

        Array.Sort(measurements);
        var p95 = measurements[(int)(measurements.Length * 0.95)];
        Assert.True(p95 < 10, $"Expected p95 < 10ms but was {p95}ms");
    }
}
