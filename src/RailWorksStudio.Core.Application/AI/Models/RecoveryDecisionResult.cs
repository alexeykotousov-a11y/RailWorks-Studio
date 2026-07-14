namespace RailWorksStudio.Core.Application.AI.Models;
public class RecoveryDecisionResult
{
    public bool CanAutoRestore { get; set; }
    public RecoveryRecommendation Recommendation { get; set; } = new();
}
