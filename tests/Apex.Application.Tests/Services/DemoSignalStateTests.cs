using Apex.Admin.Services;

namespace Apex.Application.Tests.Services;

public sealed class DemoSignalStateTests
{
    [Fact]
    public void Get_ReturnsDefaultFalse()
    {
        var state = new DemoSignalState();
        var (ai, tech) = state.Get();
        Assert.False(ai);
        Assert.False(tech);
    }

    [Fact]
    public void Update_ThenGet_ReturnsUpdatedValues()
    {
        var state = new DemoSignalState();
        state.Update(true, false);

        var (ai, tech) = state.Get();
        Assert.True(ai);
        Assert.False(tech);
    }

    [Fact]
    public void Update_CanToggleBack()
    {
        var state = new DemoSignalState();
        state.Update(true, true);
        state.Update(false, true);

        var (ai, tech) = state.Get();
        Assert.False(ai);
        Assert.True(tech);
    }
}
