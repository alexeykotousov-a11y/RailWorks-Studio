namespace RailWorksStudio.Core.Application;

public sealed class AIRecoveryKnowledgeDatabase
{
    private readonly List<AIRecoveryKnowledgeRecord> _records = new();

    public IReadOnlyList<AIRecoveryKnowledgeRecord> Records => _records;

    public void AddOrUpdate(AIRecoveryKnowledgeRecord record)
    {
        if (record == null)
            throw new ArgumentNullException(nameof(record));

        var existing = _records.FirstOrDefault(x =>
            string.Equals(x.MissingAssetPath, record.MissingAssetPath, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(x.ResolvedAssetPath, record.ResolvedAssetPath, StringComparison.OrdinalIgnoreCase));

        if (existing == null)
        {
            _records.Add(record);
            return;
        }

        existing.UsageCount++;
        existing.ConfidenceScore = Math.Max(existing.ConfidenceScore, record.ConfidenceScore);
        existing.WasSuccessful = existing.WasSuccessful || record.WasSuccessful;
        existing.SourceProvider = string.IsNullOrWhiteSpace(record.SourceProvider) ? existing.SourceProvider : record.SourceProvider;
        existing.RouteName = string.IsNullOrWhiteSpace(record.RouteName) ? existing.RouteName : record.RouteName;
        existing.Notes = string.IsNullOrWhiteSpace(record.Notes) ? existing.Notes : record.Notes;
        existing.LearnedAtUtc = DateTime.UtcNow;
    }

    public IEnumerable<AIRecoveryKnowledgeRecord> FindCandidates(string missingAssetPath, double minimumConfidence = 0.0)
    {
        if (string.IsNullOrWhiteSpace(missingAssetPath))
            return Enumerable.Empty<AIRecoveryKnowledgeRecord>();

        var fileName = Path.GetFileName(missingAssetPath);

        return _records
            .Where(x => x.WasSuccessful)
            .Where(x => x.ConfidenceScore >= minimumConfidence)
            .Where(x =>
                string.Equals(x.MissingAssetPath, missingAssetPath, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(Path.GetFileName(x.MissingAssetPath), fileName, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(x => x.ConfidenceScore)
            .ThenByDescending(x => x.UsageCount);
    }

    public AIRecoveryKnowledgeSummary BuildSummary()
    {
        return new AIRecoveryKnowledgeSummary
        {
            TotalRecords = _records.Count,
            SuccessfulRecords = _records.Count(x => x.WasSuccessful),
            FailedRecords = _records.Count(x => !x.WasSuccessful),
            AverageConfidence = _records.Count == 0 ? 0 : _records.Average(x => x.ConfidenceScore),
            MostUsedProvider = _records
                .Where(x => !string.IsNullOrWhiteSpace(x.SourceProvider))
                .GroupBy(x => x.SourceProvider)
                .OrderByDescending(g => g.Sum(x => x.UsageCount))
                .Select(g => g.Key)
                .FirstOrDefault() ?? string.Empty
        };
    }
}
