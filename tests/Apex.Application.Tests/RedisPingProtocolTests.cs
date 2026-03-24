using Apex.Engine.Health;

namespace Apex.Application.Tests;

public sealed class RedisPingProtocolTests
{
    [Fact]
    public void BuildAuthCommand_UsesPasswordOnly_WhenUsernameMissing()
    {
        var bytes = RedisPingProtocol.BuildAuthCommand(null, "secret");
        var cmd = System.Text.Encoding.ASCII.GetString(bytes);

        Assert.Contains("$4\r\nAUTH\r\n$6\r\nsecret\r\n", cmd);
    }

    [Fact]
    public void BuildAuthCommand_UsesUsernameAndPassword_WhenProvided()
    {
        var bytes = RedisPingProtocol.BuildAuthCommand("app", "secret");
        var cmd = System.Text.Encoding.ASCII.GetString(bytes);

        Assert.Contains("$4\r\nAUTH\r\n$3\r\napp\r\n$6\r\nsecret\r\n", cmd);
    }

    [Fact]
    public void IsSimpleStringOk_ReturnsTrue_ForOkAndPong()
    {
        Assert.True(RedisPingProtocol.IsSimpleStringOk("+OK\r\n"));
        Assert.True(RedisPingProtocol.IsSimpleStringOk("+PONG\r\n"));
    }

    [Fact]
    public void IsSimpleStringOk_ReturnsFalse_ForError()
    {
        Assert.False(RedisPingProtocol.IsSimpleStringOk("-ERR invalid password\r\n"));
    }
}
