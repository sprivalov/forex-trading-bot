using Apex.Admin.Testing;

namespace Apex.Admin.Services;

public interface ISimulatorRunOrchestrator
{
    Task<SimulatorRunResponse> RunAsync(SimulatorRunRequest request, CancellationToken cancellationToken);
}
