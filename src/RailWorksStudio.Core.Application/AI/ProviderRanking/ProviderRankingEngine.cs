namespace RailWorksStudio.Core.Application.AI.ProviderRanking;

public sealed class ProviderRankingEngine
{
    public IReadOnlyList<ProviderScore> Rank(IEnumerable<ProviderStatistics> providers)
    {
        ArgumentNullException.ThrowIfNull(providers);

        return providers
            .Where(p => !string.IsNullOrWhiteSpace(p.Provider))
            .Select(p => new ProviderScore
            {
                Provider = p.Provider,
                SuccessfulRecoveries = p.SuccessCount,
                FailedRecoveries = p.FailureCount,
                Score = Math.Round(p.SuccessRate, 2)
            })
            .OrderByDescending(x => x.Score)
            .ToList();
    }
}
