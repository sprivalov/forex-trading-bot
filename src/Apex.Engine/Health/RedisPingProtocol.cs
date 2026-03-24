using System.Text;

namespace Apex.Engine.Health;

public static class RedisPingProtocol
{
    public static byte[] BuildPingCommand() => Encoding.ASCII.GetBytes("*1\r\n$4\r\nPING\r\n");

    public static byte[] BuildAuthCommand(string? username, string password)
    {
        if (string.IsNullOrWhiteSpace(username))
        {
            var payload = $"*2\r\n$4\r\nAUTH\r\n${password.Length}\r\n{password}\r\n";
            return Encoding.ASCII.GetBytes(payload);
        }

        var withUser = $"*3\r\n$4\r\nAUTH\r\n${username.Length}\r\n{username}\r\n${password.Length}\r\n{password}\r\n";
        return Encoding.ASCII.GetBytes(withUser);
    }

    public static bool IsSimpleStringOk(string response)
        => response.StartsWith("+OK", StringComparison.OrdinalIgnoreCase)
           || response.StartsWith("+PONG", StringComparison.OrdinalIgnoreCase);
}
