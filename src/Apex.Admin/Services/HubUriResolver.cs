using System.Net;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Configuration;

namespace Apex.Admin.Services;

public sealed class HubUriResolver
{
    private static readonly HashSet<string> AllowedSchemes = ["http", "https"];
    private static readonly HashSet<string> AllowedHosts = ["localhost", "127.0.0.1"];

    private readonly IConfiguration _configuration;
    private readonly NavigationManager _navigation;

    public HubUriResolver(IConfiguration configuration, NavigationManager navigation)
    {
        _configuration = configuration;
        _navigation = navigation;
    }

    public Uri Resolve(string hubPath)
    {
        if (string.IsNullOrWhiteSpace(hubPath) || !hubPath.StartsWith("/") || hubPath.StartsWith("//"))
        {
            throw new ArgumentException("Hub path must start with '/' and not with '//'.", nameof(hubPath));
        }

        var internalBase = _configuration["SignalR:InternalBaseUrl"];
        string baseUri;
        if (string.IsNullOrWhiteSpace(internalBase))
        {
            baseUri = _navigation.ToAbsoluteUri("/").ToString().TrimEnd('/');
        }
        else
        {
            var trimmed = internalBase.TrimEnd('/');
            if (!IsAllowedBaseUri(trimmed))
            {
                baseUri = _navigation.ToAbsoluteUri("/").ToString().TrimEnd('/');
            }
            else
            {
                baseUri = trimmed;
            }
        }

        return new Uri($"{baseUri}{hubPath}", UriKind.Absolute);
    }

    private static bool IsAllowedBaseUri(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || !uri.IsAbsoluteUri)
        {
            return false;
        }

        if (!AllowedSchemes.Contains(uri.Scheme, StringComparer.OrdinalIgnoreCase))
        {
            return false;
        }

        var host = uri.Host;
        if (AllowedHosts.Contains(host, StringComparer.OrdinalIgnoreCase))
        {
            return true;
        }

        if (IPAddress.TryParse(host, out var ip))
        {
            return IPAddress.IsLoopback(ip);
        }

        return false;
    }
}
