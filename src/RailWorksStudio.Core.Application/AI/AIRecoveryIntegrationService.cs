using RailWorksStudio.Core.Application.AI.Engine;
using RailWorksStudio.Core.Application.AI.Models;

namespace RailWorksStudio.Core.Application.AI;

public class AIRecoveryIntegrationService
{
    private readonly RecoveryDecisionEngine _engine = new();

    public List<RecoveryDecisionResult> AnalyzeMissingAssets(IEnumerable<string> assets)
    {
        ArgumentNullException.ThrowIfNull(assets);

        var results = new List<RecoveryDecisionResult>();

        foreach (var asset in assets.Where(x => !string.IsNullOrWhiteSpace(x)))
        {
            results.Add(_engine.Analyze(asset));
        }

        return results;
    }
}
