using Microsoft.AspNetCore.Components;

namespace Apex.Application.Tests.Services;

internal sealed class FakeNavigationManager : NavigationManager
{
    public FakeNavigationManager(string baseUri = "http://localhost:5000/")
    {
        Initialize(baseUri, baseUri);
    }
}
