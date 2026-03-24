using System.ComponentModel.DataAnnotations;

namespace Apex.Contracts.Configuration;

public sealed class RiskStateOptions
{
    [Required]
    public string ScopeKey { get; init; } = "acct:default";
}
