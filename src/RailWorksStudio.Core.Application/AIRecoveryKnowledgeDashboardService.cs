namespace RailWorksStudio.Core.Application;

public sealed class AIRecoveryKnowledgeDashboardService
{
    private readonly AIRecoveryKnowledgeDatabaseService _knowledgeDatabaseService;

    public AIRecoveryKnowledgeDashboardService(AIRecoveryKnowledgeDatabaseService knowledgeDatabaseService)
    {
        _knowledgeDatabaseService = knowledgeDatabaseService ?? throw new ArgumentNullException(nameof(knowledgeDatabaseService));
    }

    public AIRecoveryKnowledgeDashboard BuildDashboard(int topLimit = 25)
    {
        var database = _knowledgeDatabaseService.Database;
        var records = database.Records.ToList();
        var summary = database.BuildSummary();

        return new AIRecoveryKnowledgeDashboard
        {
            TotalRecords = summary.TotalRecords,
            SuccessfulRecords = summary.SuccessfulRecords,
            FailedRecords = summary.FailedRecords,
            AverageConfidence = summary.AverageConfidence,
            SuccessRatePercent = summary.SuccessRatePercent,
            MostUsedProvider = summary.MostUsedProvider,
            TopKnownFixes = records
                .OrderByDescending(x => x.WasSuccessful)
                .ThenByDescending(x => x.ConfidenceScore)
                .ThenByDescending(x => x.UsageCount)
                .Take(Math.Max(1, topLimit))
                .Select(ToDashboardItem)
                .ToList(),
            FrequentMissingAssets = records
                .Where(x => !string.IsNullOrWhiteSpace(x.MissingAssetPath))
                .GroupBy(x => x.MissingAssetPath)
                .OrderByDescending(g => g.Sum(x => x.UsageCount))
                .Take(10)
                .Select(g => $"{g.Key} ({g.Sum(x => x.UsageCount)}x)")
                .ToList(),
            BestProviders = records
                .Where(x => x.WasSuccessful && !string.IsNullOrWhiteSpace(x.SourceProvider))
                .GroupBy(x => x.SourceProvider)
                .OrderByDescending(g => g.Average(x => x.ConfidenceScore))
                .ThenByDescending(g => g.Sum(x => x.UsageCount))
                .Take(10)
                .Select(g => $"{g.Key} — {g.Average(x => x.ConfidenceScore):0.0}% ({g.Sum(x => x.UsageCount)}x)")
                .ToList()
        };
    }

    private static AIRecoveryKnowledgeDashboardItem ToDashboardItem(AIRecoveryKnowledgeRecord record)
    {
        return new AIRecoveryKnowledgeDashboardItem
        {
            MissingAssetPath = record.MissingAssetPath,
            ResolvedAssetPath = record.ResolvedAssetPath,
            SourceProvider = record.SourceProvider,
            RouteName = record.RouteName,
            ConfidenceScore = record.ConfidenceScore,
            WasSuccessful = record.WasSuccessful,
            UsageCount = record.UsageCount,
            LearnedAtUtc = record.LearnedAtUtc
        };
    }
}
