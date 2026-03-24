using Apex.Contracts.Configuration;
using Apex.Engine.Configuration;
using Microsoft.Extensions.Options;

namespace Apex.Application.Tests;

public sealed class FixGatewayOptionsValidatorTests
{
    static FixGatewayOptionsValidatorTests()
    {
        Environment.SetEnvironmentVariable("FIX_SENDER_COMP_ID", "sender");
        Environment.SetEnvironmentVariable("FIX_TARGET_COMP_ID", "target");
        Environment.SetEnvironmentVariable("FIX_PASSWORD", "secret");
    }

    [Fact]
    public void Validate_ReturnsFail_WhenConfigPathIsMissing()
    {
        var validator = new FixGatewayOptionsValidator();
        var options = new FixGatewayOptions { TradeConfigPath = string.Empty };

        var result = validator.Validate(string.Empty, options);

        Assert.True(result.Failed);
    }

    [Fact]
    public void Validate_ReturnsSuccess_WhenConfigPathIsPresent()
    {
        var fixConfig = CreateTempFixConfig("SSLEnable=Y");
        var validator = new FixGatewayOptionsValidator();
        var options = new FixGatewayOptions { TradeConfigPath = fixConfig, ReconnectIntervalSeconds = 2 };

        var result = validator.Validate(string.Empty, options);

        Assert.True(result.Succeeded);
        File.Delete(fixConfig);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void Validate_ReturnsFail_WhenReconnectIntervalOutOfRange(int reconnectSeconds)
    {
        var validator = new FixGatewayOptionsValidator();
        var options = new FixGatewayOptions
        {
            TradeConfigPath = CreateTempFixConfig("SSLEnable=Y"),
            ReconnectIntervalSeconds = reconnectSeconds
        };

        var result = validator.Validate(string.Empty, options);

        Assert.True(result.Failed);
        File.Delete(options.TradeConfigPath);
    }

    [Fact]
    public void Validate_ReturnsFail_WhenTlsIsRequiredButConfigHasNoSslEnable()
    {
        var validator = new FixGatewayOptionsValidator();
        var fixConfig = CreateTempFixConfig("SSLEnable=N");
        var options = new FixGatewayOptions { TradeConfigPath = fixConfig, RequireTlsTransport = true };

        var result = validator.Validate(string.Empty, options);

        Assert.True(result.Failed);
        File.Delete(fixConfig);
    }

    [Fact]
    public void Validate_ReturnsFail_WhenResetOnLogonEnabledInProductionMode()
    {
        var validator = new FixGatewayOptionsValidator();
        var fixConfig = CreateTempFixConfig("SSLEnable=Y\nResetOnLogon=Y");
        var options = new FixGatewayOptions { TradeConfigPath = fixConfig, ProductionMode = true };

        var result = validator.Validate(string.Empty, options);

        Assert.True(result.Failed);
        File.Delete(fixConfig);
    }

    [Fact]
    public void Validate_ReturnsSuccess_WhenDemoModeTrue()
    {
        var validator = new FixGatewayOptionsValidator();
        var options = new FixGatewayOptions
        {
            DemoMode = true,
            TradeConfigPath = string.Empty
        };

        var result = validator.Validate(string.Empty, options);

        Assert.True(result.Succeeded);
    }

    [Fact]
    public void Validate_ReturnsFail_WhenDemoModeFalseAndTradeConfigPathEmpty()
    {
        var validator = new FixGatewayOptionsValidator();
        var options = new FixGatewayOptions { DemoMode = false, TradeConfigPath = string.Empty };

        var result = validator.Validate(string.Empty, options);

        Assert.True(result.Failed);
    }

    private static string CreateTempFixConfig(string extraLines)
    {
        var path = Path.GetTempFileName();
        File.WriteAllText(path,
            $$"""
            [DEFAULT]
            ConnectionType=initiator
            StartTime=00:00:00
            EndTime=00:00:00
            HeartBtInt=30
            SocketConnectHost=127.0.0.1
            SocketConnectPort=5201
            FileStorePath=store
            FileLogPath=log
            {{extraLines}}

            [SESSION]
            BeginString=FIX.4.4
            SenderCompID=SENDER
            TargetCompID=TARGET
            """);
        return path;
    }
}
