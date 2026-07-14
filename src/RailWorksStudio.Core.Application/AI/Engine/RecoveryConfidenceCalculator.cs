namespace RailWorksStudio.Core.Application.AI.Engine;
public class RecoveryConfidenceCalculator
{
    public double Calculate(bool sourceFound, bool dependencyMatch, bool historySuccess, bool conflictRisk)
    {
        double score = 0;
        if (sourceFound) score += 30;
        if (dependencyMatch) score += 25;
        if (historySuccess) score += 25;
        if (!conflictRisk) score += 20;
        return score;
    }
}
