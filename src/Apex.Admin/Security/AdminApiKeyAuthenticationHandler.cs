using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace Apex.Admin.Security;

internal sealed class AdminApiKeyAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string HeaderName = "X-Admin-Key";
    public const string SchemeName = "AdminApiKey";
    private readonly IOptionsMonitor<AdminSecurityOptions> _securityOptions;

    public AdminApiKeyAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        IOptionsMonitor<AdminSecurityOptions> securityOptions)
        : base(options, logger, encoder)
    {
        _securityOptions = securityOptions;
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var configuredKey = _securityOptions.CurrentValue.ApiKey;
        if (string.IsNullOrWhiteSpace(configuredKey))
        {
            return Task.FromResult(AuthenticateResult.Fail("Admin API key is not configured."));
        }

        if (TryGetBearerToken(Request, out var providedHubToken))
        {
            var tokenService = Context.RequestServices.GetService<IHubAccessTokenService>();
            if (tokenService is not null && tokenService.TryConsume(providedHubToken))
            {
                return Task.FromResult(SuccessResult());
            }
        }

        if (!Request.Headers.TryGetValue(HeaderName, out var providedKey))
        {
            return Task.FromResult(AuthenticateResult.Fail("Missing admin API key."));
        }

        var providedBytes = Encoding.UTF8.GetBytes(providedKey.ToString());
        var expectedBytes = Encoding.UTF8.GetBytes(configuredKey);
        if (providedBytes.Length != expectedBytes.Length ||
            !CryptographicOperations.FixedTimeEquals(providedBytes, expectedBytes))
        {
            return Task.FromResult(AuthenticateResult.Fail("Invalid admin API key."));
        }

        return Task.FromResult(SuccessResult());
    }

    private static AuthenticateResult SuccessResult()
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.Name, "AdminService"),
            new Claim(ClaimTypes.Role, "Admin")
        };
        var identity = new ClaimsIdentity(claims, SchemeName);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, SchemeName);
        return AuthenticateResult.Success(ticket);
    }

    private static bool TryGetBearerToken(HttpRequest request, out string token)
    {
        token = string.Empty;
        if (!request.Headers.TryGetValue("Authorization", out var authHeader))
        {
            return false;
        }

        const string prefix = "Bearer ";
        var raw = authHeader.ToString();
        if (!raw.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        token = raw[prefix.Length..].Trim();
        return !string.IsNullOrWhiteSpace(token);
    }
}
