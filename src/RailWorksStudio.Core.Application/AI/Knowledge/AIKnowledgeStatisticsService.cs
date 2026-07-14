namespace RailWorksStudio.Core.Application.AI.Knowledge;

public class AIKnowledgeStatisticsService
{
    private readonly RecoveryKnowledgeBase _knowledgeBase;

    public AIKnowledgeStatisticsService(RecoveryKnowledgeBase knowledgeBase)
    {
        _knowledgeBase = knowledgeBase;
    }

    public int TotalEntries => _knowledgeBase.Entries.Count;

    public int SuccessfulRecoveries =>
        _knowledgeBase.Entries.Sum(x => x.SuccessCount);

    public double AverageConfidence =>
        _knowledgeBase.Entries.Count == 0
            ? 0
            : _knowledgeBase.Entries.Average(x => x.Confidence);
}
