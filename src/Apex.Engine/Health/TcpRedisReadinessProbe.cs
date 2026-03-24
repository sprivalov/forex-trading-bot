using System.Net.Sockets;
using System.Net.Security;
using System.Text;
using Apex.Contracts.Configuration;
using Microsoft.Extensions.Options;

namespace Apex.Engine.Health;

public sealed class TcpRedisReadinessProbe : IRedisReadinessProbe
{
    private readonly RedisOptions _options;

    public TcpRedisReadinessProbe(IOptions<RedisOptions> options)
    {
        _options = options.Value;
    }

    public async Task<bool> IsReadyAsync(CancellationToken cancellationToken)
    {
        using var client = new TcpClient();
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(_options.ConnectTimeoutMs);
        try
        {
            await client.ConnectAsync(_options.Host, _options.Port, timeoutCts.Token);
            await using var networkStream = client.GetStream();

            if (_options.UseTls)
            {
                using var ssl = new SslStream(
                    networkStream,
                    leaveInnerStreamOpen: false,
                    (_, _, _, errors) => ValidateServerCertificate(_options.AllowInvalidServerCertificate, errors));
                await ssl.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
                {
                    TargetHost = _options.Host
                }, timeoutCts.Token);
                return await PingAsync(ssl, timeoutCts.Token);
            }

            return await PingAsync(networkStream, timeoutCts.Token);
        }
        catch
        {
            return false;
        }
    }

    private async Task<bool> PingAsync(Stream stream, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(_options.Password))
        {
            var auth = RedisPingProtocol.BuildAuthCommand(_options.Username, _options.Password);
            await stream.WriteAsync(auth, cancellationToken);
            await stream.FlushAsync(cancellationToken);
            var authResponse = await ReadLineAsync(stream, cancellationToken);
            if (!RedisPingProtocol.IsSimpleStringOk(authResponse))
            {
                return false;
            }
        }

        var ping = RedisPingProtocol.BuildPingCommand();
        await stream.WriteAsync(ping, cancellationToken);
        await stream.FlushAsync(cancellationToken);
        var pong = await ReadLineAsync(stream, cancellationToken);
        return RedisPingProtocol.IsSimpleStringOk(pong);
    }

    private static async Task<string> ReadLineAsync(Stream stream, CancellationToken cancellationToken)
    {
        using var ms = new MemoryStream();
        var buffer = new byte[1];
        while (true)
        {
            var read = await stream.ReadAsync(buffer, cancellationToken);
            if (read == 0)
            {
                break;
            }

            ms.WriteByte(buffer[0]);

            if (ms.Length >= 2)
            {
                var bytes = ms.GetBuffer();
                var len = (int)ms.Length;
                if (bytes[len - 2] == '\r' && bytes[len - 1] == '\n')
                {
                    break;
                }
            }
        }

        return Encoding.ASCII.GetString(ms.ToArray());
    }

    public static bool ValidateServerCertificate(bool allowInvalidServerCertificate, SslPolicyErrors sslPolicyErrors)
        => allowInvalidServerCertificate || sslPolicyErrors == SslPolicyErrors.None;
}
