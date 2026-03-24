namespace Apex.Admin.Pages;

public static class StrategyConfidenceTextFormatter
{
    public static string Format(float probability, float threshold)
    {
        return $"Score: {probability * 100f:F0}% | Thr: {threshold * 100f:F0}%";
    }
}
