using System.Collections.Generic;

namespace RailWorksStudio.Core.Application.AI.Models;

public class AIRecoveryAnalysisResult
{
    public int TotalAssets { get; set; }
    public int AnalyzedAssets { get; set; }
    public double AverageConfidence { get; set; }
    public List<RecoveryDecisionResult> Recommendations { get; set; } = new();
}
