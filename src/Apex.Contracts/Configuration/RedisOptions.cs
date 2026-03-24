using System.ComponentModel.DataAnnotations;

namespace Apex.Contracts.Configuration;

public sealed class RedisOptions
{
    [Required]
    public string Host { get; init; } = "localhost";

    [Range(1, 65535)]
    public int Port { get; init; } = 6379;

    [Range(100, 30000)]
    public int ConnectTimeoutMs { get; init; } = 1000;

    public bool UseTls { get; init; }

    public bool AllowInvalidServerCertificate { get; init; }

    public string? Username { get; init; }

    public string? Password { get; init; }
}
