using Apex.Admin.Security;

namespace Apex.Application.Tests;

public sealed class HubAccessTokenServiceTests
{
    [Fact]
    public void TryConsume_ReturnsTrueOnlyOnce_ForFreshToken()
    {
        var service = new HubAccessTokenService();
        var token = service.IssueToken(TimeSpan.FromMinutes(1));

        var first = service.TryConsume(token);
        var second = service.TryConsume(token);

        Assert.True(first);
        Assert.False(second);
    }

    [Fact]
    public void TryConsume_ReturnsFalse_ForExpiredToken()
    {
        var service = new HubAccessTokenService();
        var token = service.IssueToken(TimeSpan.FromMilliseconds(1));
        Thread.Sleep(20);

        var consumed = service.TryConsume(token);

        Assert.False(consumed);
    }
}
