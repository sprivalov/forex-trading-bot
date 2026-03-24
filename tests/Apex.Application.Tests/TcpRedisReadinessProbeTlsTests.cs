using System.Net.Security;
using Apex.Engine.Health;

namespace Apex.Application.Tests;

public sealed class TcpRedisReadinessProbeTlsTests
{
    [Theory]
    [InlineData(false, SslPolicyErrors.None, true)]
    [InlineData(false, SslPolicyErrors.RemoteCertificateNameMismatch, false)]
    [InlineData(true, SslPolicyErrors.RemoteCertificateNameMismatch, true)]
    public void ValidateServerCertificate_RespectsStrictMode(
        bool allowInvalidServerCertificate,
        SslPolicyErrors errors,
        bool expected)
    {
        var actual = TcpRedisReadinessProbe.ValidateServerCertificate(allowInvalidServerCertificate, errors);

        Assert.Equal(expected, actual);
    }
}
