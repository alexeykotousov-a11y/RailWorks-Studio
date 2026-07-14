using RailWorksStudio.Core.Application.AI.Models;
namespace RailWorksStudio.Core.Application.AI.Engine;
public class RecoveryDecisionEngine
{
    private readonly RecoveryConfidenceCalculator _calculator = new();
    public RecoveryDecisionResult Analyze(string assetPath)
    {
        var confidence = _calculator.Calculate(false,false,false,true);
        return new RecoveryDecisionResult
        {
            CanAutoRestore = confidence >= 90,
            Recommendation = new RecoveryRecommendation
            {
                AssetPath = assetPath,
                Confidence = confidence,
                Reason = "Initial AI analysis completed"
            }
        };
    }
}
