using RailWorksStudio.Core.Application.AI.Models;

namespace RailWorksStudio.Core.Application.AI.Learning;

public class AISelfLearningEngine
{
    private readonly List<AIRecoveryLearningRecord> _history = new();

    public void RegisterResult(string assetPath, string strategy, bool success, double confidence)
    {
        _history.Add(new AIRecoveryLearningRecord
        {
            AssetPath = assetPath,
            SelectedStrategy = strategy,
            Success = success,
            ConfidenceBefore = confidence,
            ConfidenceAfter = success ? Math.Min(100, confidence + 5) : Math.Max(0, confidence - 5)
        });
    }

    public IReadOnlyList<AIRecoveryLearningRecord> GetHistory() => _history;

    public double CalculateLearningBonus(string assetPath)
    {
        var items = _history.Where(x => x.AssetPath == assetPath).ToList();
        if (!items.Any()) return 0;

        return items.Count(x => x.Success) * 2;
    }
}
