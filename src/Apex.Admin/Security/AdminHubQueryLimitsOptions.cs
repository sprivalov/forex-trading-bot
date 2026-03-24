namespace Apex.Admin.Security;

public sealed class AdminHubQueryLimitsOptions
{
    public const string SectionName = "AdminHubQueryLimits";

    public int DailyBarsLimitDefault { get; set; } = 20;
    public int KillSwitchAuditCountDefault { get; set; } = 25;
    public int RiskTransitionHistoryCountDefault { get; set; } = 50;
}
