using Apex.Domain.Risk;

namespace Apex.Admin.Pages;

public enum RiskPageLoadState
{
    Loading,
    Failed,
    Snapshot,
    Empty
}

public static class RiskPageLoadStateResolver
{
    public static RiskPageLoadState Resolve(bool initialLoadCompleted, bool loadFailed, RiskStateSnapshot? stateSnapshot)
    {
        if (!initialLoadCompleted)
        {
            return RiskPageLoadState.Loading;
        }

        if (loadFailed)
        {
            return RiskPageLoadState.Failed;
        }

        return stateSnapshot.HasValue
            ? RiskPageLoadState.Snapshot
            : RiskPageLoadState.Empty;
    }
}
