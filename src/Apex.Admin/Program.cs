using System.Diagnostics;
using System.Diagnostics.Metrics;
using Apex.Admin.Extensions;
using Apex.Admin.Hubs;
using Apex.Admin.Middleware;
using Apex.Admin.Security;
using Apex.Admin.Testing;
using Apex.Application.AI;
using Apex.Infrastructure.AI;
using Microsoft.Extensions.Options;
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton(new ActivitySource("Apex.Admin"));
builder.Services.AddSingleton(new Meter("Apex.Admin"));
builder.Services.AddAdminServices(builder.Configuration, builder.Environment);

var app = builder.Build();
var aiModeOptions = app.Services.GetRequiredService<IOptions<MlNetConfidenceScorerOptions>>().Value;
AiModeSecurityGuard.EnsureAllowed(app.Environment, aiModeOptions);

app.UseStaticFiles();
app.UseRouting();
app.UseMiddleware<LocalhostOnlyMiddleware>();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health");
app.MapHub<LivePriceHub>("/hubs/live-price").RequireAuthorization();
if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("E2E:EnableTestEndpoints"))
{
    app.MapAdminCoreTestEndpoints();
    app.MapAdminDataSeedTestEndpoints();
}

app.MapBlazorHub();
app.MapFallbackToPage("/_Host");
app.Run();
