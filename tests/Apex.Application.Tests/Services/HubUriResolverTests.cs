using Apex.Admin.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Configuration;

namespace Apex.Application.Tests.Services;

public sealed class HubUriResolverTests
{
    [Fact]
    public void Resolve_WhenConfigSet_ReturnsLocalhostHubUri()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SignalR:InternalBaseUrl"] = "http://localhost:5057"
            })
            .Build();
        var nav = new FakeNavigationManager("http://0.0.0.0:5057/");
        var resolver = new HubUriResolver(config, nav);

        var uri = resolver.Resolve("/hubs/live-price");

        Assert.Equal(new Uri("http://localhost:5057/hubs/live-price"), uri);
    }

    [Fact]
    public void Resolve_WhenConfigAbsent_UsesNavigationManagerBase()
    {
        var config = new ConfigurationBuilder().Build();
        var nav = new FakeNavigationManager("http://localhost:5000/");
        var resolver = new HubUriResolver(config, nav);

        var uri = resolver.Resolve("/hubs/live-price");

        Assert.Equal(new Uri("http://localhost:5000/hubs/live-price"), uri);
    }

    [Fact]
    public void Resolve_WhenConfigHasTrailingSlash_TrimsIt()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SignalR:InternalBaseUrl"] = "http://localhost:5057/"
            })
            .Build();
        var nav = new FakeNavigationManager();
        var resolver = new HubUriResolver(config, nav);

        var uri = resolver.Resolve("/hubs/live-price");

        Assert.Equal(new Uri("http://localhost:5057/hubs/live-price"), uri);
    }

    [Fact]
    public void Resolve_WhenNavigationManagerBaseHasTrailingSlash_TrimsIt()
    {
        var config = new ConfigurationBuilder().Build();
        var nav = new FakeNavigationManager("http://localhost:5000/");
        var resolver = new HubUriResolver(config, nav);

        var uri = resolver.Resolve("/hubs/live-price");

        Assert.Equal(new Uri("http://localhost:5000/hubs/live-price"), uri);
    }

    [Fact]
    public void Resolve_WhenConfigEmpty_UsesNavigationManagerBase()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SignalR:InternalBaseUrl"] = ""
            })
            .Build();
        var nav = new FakeNavigationManager("http://localhost:5050/");
        var resolver = new HubUriResolver(config, nav);

        var uri = resolver.Resolve("/hubs/live-price");

        Assert.Equal(new Uri("http://localhost:5050/hubs/live-price"), uri);
    }

    [Fact]
    public void Resolve_WhenConfigIsExternalHost_FallbackToNavigationManager()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SignalR:InternalBaseUrl"] = "http://evil.com:5057"
            })
            .Build();
        var nav = new FakeNavigationManager("http://localhost:5050/");
        var resolver = new HubUriResolver(config, nav);

        var uri = resolver.Resolve("/hubs/live-price");

        Assert.Equal(new Uri("http://localhost:5050/hubs/live-price"), uri);
    }

    [Fact]
    public void Resolve_WhenConfigIsInvalidScheme_FallbackToNavigationManager()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SignalR:InternalBaseUrl"] = "ftp://localhost:5057"
            })
            .Build();
        var nav = new FakeNavigationManager("http://localhost:5050/");
        var resolver = new HubUriResolver(config, nav);

        var uri = resolver.Resolve("/hubs/live-price");

        Assert.Equal(new Uri("http://localhost:5050/hubs/live-price"), uri);
    }

    [Fact]
    public void Resolve_WhenConfigIsIPv6Loopback_ReturnsConfigUri()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SignalR:InternalBaseUrl"] = "http://[::1]:5057"
            })
            .Build();
        var nav = new FakeNavigationManager("http://localhost:5050/");
        var resolver = new HubUriResolver(config, nav);

        var uri = resolver.Resolve("/hubs/live-price");

        Assert.Equal(new Uri("http://[::1]:5057/hubs/live-price"), uri);
    }

    [Fact]
    public void Resolve_WhenHubPathStartsWithDoubleSlash_Throws()
    {
        var config = new ConfigurationBuilder().Build();
        var nav = new FakeNavigationManager("http://localhost:5050/");
        var resolver = new HubUriResolver(config, nav);

        var ex = Assert.Throws<ArgumentException>(() => resolver.Resolve("//evil.com/hubs/live-price"));
        Assert.Contains("//", ex.Message);
    }

    [Fact]
    public void Resolve_WhenHubPathDoesNotStartWithSlash_Throws()
    {
        var config = new ConfigurationBuilder().Build();
        var nav = new FakeNavigationManager("http://localhost:5050/");
        var resolver = new HubUriResolver(config, nav);

        Assert.Throws<ArgumentException>(() => resolver.Resolve("hubs/live-price"));
    }
}
