using System.Threading;
using System.Threading.Tasks;

namespace RailWorksStudio.Core.Application.PredictiveRecovery;

public interface IPredictiveRecoveryService
{
    string EngineVersion { get; }
    PredictiveRecoveryWorkspaceState GetWorkspaceState();
    Task<PredictiveRecoveryResult> PredictAsync(
        PredictiveRecoveryRequest request,
        CancellationToken cancellationToken = default);
}
