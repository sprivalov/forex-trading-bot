using System.Net;
using Apex.Admin.Security;
using Microsoft.Extensions.Options;

namespace Apex.Admin.Middleware;

internal sealed class LocalhostOnlyMiddleware
{
    private readonly RequestDelegate _next;

    public LocalhostOnlyMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, IOptions<AdminSecurityOptions> options)
    {
        if (!options.Value.LocalhostOnly)
        {
            await _next(context);
            return;
        }

        var remoteIp = context.Connection.RemoteIpAddress;
        if (remoteIp is not null && IPAddress.IsLoopback(remoteIp))
        {
            await _next(context);
            return;
        }

        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        await context.Response.WriteAsync("Admin endpoints are restricted to localhost.");
    }
}
