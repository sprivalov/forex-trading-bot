using Microsoft.Extensions.Options;

namespace Apex.Admin.Security;

public sealed class AdminSecurityOptionsValidator : IValidateOptions<AdminSecurityOptions>
{
    public ValidateOptionsResult Validate(string? name, AdminSecurityOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.ApiKey))
        {
            return ValidateOptionsResult.Fail("AdminSecurity:ApiKey is required.");
        }

        if (string.IsNullOrWhiteSpace(options.DefaultScopeKey))
        {
            return ValidateOptionsResult.Fail("AdminSecurity:DefaultScopeKey is required.");
        }

        if (string.IsNullOrWhiteSpace(options.KillSwitchAuditPath))
        {
            return ValidateOptionsResult.Fail("AdminSecurity:KillSwitchAuditPath is required.");
        }

        return ValidateOptionsResult.Success;
    }
}
