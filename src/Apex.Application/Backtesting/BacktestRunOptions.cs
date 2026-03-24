namespace Apex.Application.Backtesting;

public readonly record struct BacktestRunOptions(bool CaptureArtifacts)
{
    public static BacktestRunOptions Default => new(CaptureArtifacts: true);
    public static BacktestRunOptions Headless => new(CaptureArtifacts: false);
}
