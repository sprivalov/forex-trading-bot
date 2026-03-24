using Apex.Admin.Security;

namespace Apex.Application.Tests;

public sealed class AdminSecurityOptionsValidatorTests
{
    [Fact]
    public void Validate_ReturnsFail_WhenApiKeyMissing()
    {
        var validator = new AdminSecurityOptionsValidator();
        var options = new AdminSecurityOptions { ApiKey = "" };

        var result = validator.Validate(string.Empty, options);

        Assert.True(result.Failed);
    }

    [Fact]
    public void Validate_ReturnsSuccess_WhenApiKeyPresent()
    {
        var validator = new AdminSecurityOptionsValidator();
        var options = new AdminSecurityOptions
        {
            ApiKey = "from-secret-manager",
            DefaultScopeKey = "acct:paper"
        };

        var result = validator.Validate(string.Empty, options);

        Assert.True(result.Succeeded);
    }

    [Fact]
    public void Validate_ReturnsFail_WhenDefaultScopeKeyMissing()
    {
        var validator = new AdminSecurityOptionsValidator();
        var options = new AdminSecurityOptions
        {
            ApiKey = "from-secret-manager",
            DefaultScopeKey = string.Empty
        };

        var result = validator.Validate(string.Empty, options);

        Assert.True(result.Failed);
    }
}
