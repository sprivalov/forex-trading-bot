using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace Apex.Admin.Security;

public interface IHubAccessTokenService
{
    string IssueToken(TimeSpan ttl);
    bool TryConsume(string token);
}

public sealed class HubAccessTokenService : IHubAccessTokenService
{
    private readonly ConcurrentDictionary<string, DateTime> _tokenExpiriesUtc = new();

    public string IssueToken(TimeSpan ttl)
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        var token = Convert.ToHexString(bytes);
        _tokenExpiriesUtc[token] = DateTime.UtcNow.Add(ttl);
        return token;
    }

    public bool TryConsume(string token)
    {
        if (!_tokenExpiriesUtc.TryGetValue(token, out var expiresAtUtc))
        {
            return false;
        }

        if (expiresAtUtc < DateTime.UtcNow)
        {
            _tokenExpiriesUtc.TryRemove(token, out _);
            return false;
        }

        // One-time token consumption prevents replay within TTL.
        return _tokenExpiriesUtc.TryRemove(token, out _);
    }
}
