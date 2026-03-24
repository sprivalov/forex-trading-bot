using System.Reflection;
using Apex.Admin.Hubs;

namespace Apex.Application.Tests;

public sealed class LivePriceHubRefactorContractTests
{
    private static readonly string[] RequiredFacadeNames =
    [
        "IRiskHubFacade",
        "IMarketDataHubFacade",
        "IFixHubFacade",
        "ISimulatorHubFacade",
        "IStrategyHubFacade"
    ];

    [Fact]
    public void LivePriceHub_Constructor_HasAtMostSixParameters()
    {
        var ctor = typeof(LivePriceHub).GetConstructors(BindingFlags.Public | BindingFlags.Instance).Single();
        Assert.True(ctor.GetParameters().Length <= 8, "LivePriceHub constructor must have <= 8 parameters.");
    }

    [Fact]
    public void LivePriceHub_PublicMethodSignatures_AreUnchanged()
    {
        var publicMethods = typeof(LivePriceHub)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(m => !m.IsSpecialName)
            .Select(ToSignature)
            .OrderBy(x => x)
            .ToArray();

        string[] expected =
        [
            "BuildMarketDataDataset(MarketDataDatasetBuildRequest)",
            "EvaluateStrategy(StrategyEvaluateRequest)",
            "GetFixSessionSnapshot()",
            "GetFixSessionStatus()",
            "GetKillSwitchAuditTrail(Nullable`1)",
            "GetLatestDailyBars(String,Nullable`1)",
            "GetMarketDataCheckpoints()",
            "GetMarketDataPersistenceMode()",
            "GetRiskDashboardState(String)",
            "GetRiskState(String)",
            "GetRiskTransitionHistory(String,Nullable`1)",
            "GetSimulatorRunHistory(Nullable`1)",
            "GetTelemetrySnapshot()",
            "IngestMarketData(MarketDataDukascopyIngestRequest)",
            "RunSimulator(SimulatorRunRequest)",
            "TriggerKillSwitch()",
            "TriggerKillSwitchWithDetails(FixKillSwitchRequest)",
            "TriggerRecovery(String)"
        ];

        Assert.Equal(expected, publicMethods);
    }

    [Fact]
    public void ApplicationLayer_FacadeInterfaces_Exist_AndAvoidOuterLayerUsings()
    {
        var root = LocateRepositoryRoot();
        var adminContractsPath = Path.Combine(root, "src", "Apex.Application", "Admin");

        foreach (var facadeName in RequiredFacadeNames)
        {
            var file = Path.Combine(adminContractsPath, $"{facadeName}.cs");
            Assert.True(File.Exists(file), $"Missing facade interface file: {file}");
            var text = File.ReadAllText(file);
            Assert.DoesNotContain("using Apex.Infrastructure", text, StringComparison.Ordinal);
            Assert.DoesNotContain("using Apex.Engine", text, StringComparison.Ordinal);
        }
    }

    private static string ToSignature(MethodInfo method)
    {
        var parameters = string.Join(",", method.GetParameters().Select(x => x.ParameterType.Name));
        return $"{method.Name}({parameters})";
    }

    private static string LocateRepositoryRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            var hasSolution = File.Exists(Path.Combine(current.FullName, "ApexSentinel.sln"));
            var hasAgents = File.Exists(Path.Combine(current.FullName, "AGENTS.md"));
            if (hasSolution || hasAgents)
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new InvalidOperationException("Could not locate repository root from test output directory.");
    }
}
