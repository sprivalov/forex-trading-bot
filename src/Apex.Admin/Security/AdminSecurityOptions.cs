namespace Apex.Admin.Security;

public sealed class AdminSecurityOptions
{
    public bool LocalhostOnly { get; init; } = true;

    public string ApiKey { get; init; } = string.Empty;

    public string DefaultScopeKey { get; init; } = "acct:default";

    public string KillSwitchAuditPath { get; init; } = "data/kill-switch-audit.jsonl";
}
